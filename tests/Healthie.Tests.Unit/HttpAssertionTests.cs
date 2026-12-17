using Healthie.Abstractions;
using Healthie.Abstractions.Enums;
using Healthie.Abstractions.Models;
using Healthie.Abstractions.Scheduling;
using Healthie.Abstractions.StateProviding;
using Healthie.Checkers;
using Healthie.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace Healthie.Tests.Unit;

public class HttpAssertionTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly PulseSchedule Schedule = PulseSchedule.Every(TimeSpan.FromMinutes(1));
    private static readonly Uri Endpoint = new("https://example.test/not-for-state");
    private static readonly HttpAssertions Rules = new()
    {
        MaximumResponseTime = TimeSpan.FromMilliseconds(400),
        Metric = new JsonMetric("Data freshness", "replicationLagSeconds", 30, "s"),
    };

    private sealed class Handler(Func<HttpResponseMessage> reply) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(reply());
    }

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json"),
        ReasonPhrase = "not-for-state",
    };

    private static ServiceProvider Services(
        Func<HttpResponseMessage> reply,
        HttpAssertions? rules = null,
        IStateProvider? store = null,
        uint threshold = 0,
        IHttpAssertionEvaluator? evaluator = null)
    {
        var services = new ServiceCollection();
        if (evaluator is not null)
        {
            services.AddSingleton(evaluator);
        }

        services.AddSingleton<IStateProvider>(store ?? new InMemoryStateProvider());
        services.AddHealthieHttpAssertions("reporting", Endpoint, Schedule, rules ?? Rules, threshold);
        services.AddHttpClient(HttpAssertionPulseChecker.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => new Handler(reply));
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task Http200CanFailAndRetainOnlyNamedReadingsAcrossThresholds()
    {
        var store = new InMemoryStateProvider();
        var body = """{"replicationLagSeconds":12,"password":"not-for-state","card":1234567}""";
        await using var services = Services(() => Json(body), store: store, threshold: 1);
        var checker = services.GetRequiredService<IPulseChecker>();
        await checker.TriggerAsync(Ct);
        var first = await checker.GetStateAsync(Ct);
        Assert.True(first.LastResult!.IsHealthy);

        body = """{"replicationLagSeconds":94,"password":"not-for-state"}""";
        await checker.TriggerAsync(Ct);
        await checker.TriggerAsync(Ct);
        var state = await store.GetStateAsync<PulseCheckerState>(checker.Name, Ct);
        Assert.NotNull(state);
        Assert.Equal(PulseCheckerHealth.Suspicious, state.History[1].Health);
        Assert.Equal(PulseCheckerHealth.Unhealthy, state.LastResult!.Health);
        var evidence = Assert.IsType<PulseEvidence>(state.LastResult.Evidence);
        Assert.Equal(evidence.Assertions[2], state.History[1].Evidence!.Assertions[2]);
        Assert.Equal(evidence, state.History[2].Evidence);
        Assert.Equal(3, evidence.Assertions.Count);
        Assert.Equal("200", evidence.Assertions[0].Observed);
        Assert.True(evidence.Assertions[0].Passed);
        Assert.True(evidence.Assertions[1].Passed);
        Assert.Equal("< 400 ms", evidence.Assertions[1].Expected);
        Assert.Equal("Data freshness", evidence.Assertions[2].Name);
        Assert.False(evidence.Assertions[2].Passed);
        Assert.Equal("≤ 30 s", evidence.Assertions[2].Expected);
        Assert.Equal("94 s", evidence.Assertions[2].Observed);
        var previous = evidence.FindLastPass(state.History, state.LastExecutionDateTime!.Value);
        Assert.Equal("12 s", previous!.Evidence!.Assertions[2].Observed);
        Assert.Equal(first.LastExecutionDateTime, previous.ExecutedAt);
        var json = JsonSerializer.Serialize(state);
        Assert.DoesNotContain("not-for-state", json);
        Assert.DoesNotContain("replicationLagSeconds", json);
        Assert.DoesNotContain("password", json);
        Assert.DoesNotContain("1234567", json);
        Assert.Equal(state, JsonSerializer.Deserialize<PulseCheckerState>(json));
        var cosmosJson = Newtonsoft.Json.JsonConvert.SerializeObject(state);
        Assert.Equal(state, Newtonsoft.Json.JsonConvert.DeserializeObject<PulseCheckerState>(cosmosJson));
    }

    [Fact]
    public void EachRuleUsesItsDeclaredBoundary()
    {
        var assertions = new HttpAssertionEvaluator().Evaluate(Rules, new HttpObservation(201, 400, 30));
        Assert.False(assertions[0].Passed);
        Assert.False(assertions[1].Passed);
        Assert.True(assertions[2].Passed);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("not-for-state")]
    [InlineData("""{"replicationLagSeconds":"12"}""")]
    [InlineData("""{"replicationLagSeconds":null}""")]
    [InlineData("""{"replicationLagSeconds":true}""")]
    [InlineData("""{"nested":{"replicationLagSeconds":12}}""")]
    [InlineData("""{"replicationLagSeconds":94,"replicationLagSeconds":1}""")]
    [InlineData("""{"replicationLagSeconds":12}{}""")]
    [InlineData("""{"replicationLagSeconds":30.00000000000000000000000000000001}""")]
    [InlineData("""{"replicationLagSeconds":1e-999}""")]
    public async Task InvalidMissingOrAmbiguousReadingsCannotPass(string body)
    {
        await using var services = Services(() => Json(body));
        var result = await services.GetRequiredService<IPulseChecker>().CheckAsync(Ct);
        Assert.False(result.IsHealthy);
        Assert.Null(result.Evidence!.Assertions[2].Passed);
        Assert.Equal("Unavailable", result.Evidence.Assertions[2].Observed);
        Assert.DoesNotContain("not-for-state", JsonSerializer.Serialize(result));
    }

    private sealed class UnknownLengthContent(string body) : HttpContent
    {
        public bool WasRead { get; private set; }

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            WasRead = true;
            await stream.WriteAsync(Encoding.UTF8.GetBytes(body), Ct);
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task ChunkedContentCannotExceedTheConfiguredByteLimit(int extra, bool passes)
    {
        const string body = """{"replicationLagSeconds":12}""";
        var content = new UnknownLengthContent(body + new string(' ', extra));
        await using var services = Services(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = content },
            Rules with { MaximumBodyBytes = body.Length });
        var result = await services.GetRequiredService<IPulseChecker>().CheckAsync(Ct);
        Assert.True(content.WasRead);
        Assert.Equal(passes, result.IsHealthy);
        Assert.True(result.Evidence!.Assertions[0].Passed);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, true)]
    [InlineData(HttpStatusCode.OK, false)]
    public async Task OnlyReadBodyForTheExpectedStatusWithMetricEnabled(HttpStatusCode status, bool useMetric)
    {
        var content = new UnknownLengthContent("not-for-state");
        await using var services = Services(() => new HttpResponseMessage(status) { Content = content },
            useMetric ? Rules : new HttpAssertions());
        var result = await services.GetRequiredService<IPulseChecker>().CheckAsync(Ct);
        Assert.False(content.WasRead);
        Assert.Equal(status == HttpStatusCode.OK, result.IsHealthy);
        Assert.Equal(useMetric ? 3 : 1, result.Evidence!.Assertions.Count);
    }

    [Fact]
    public async Task TransportErrorsAreOpaqueAndNeverInventStatusOrLatency()
    {
        await using var services = Services(() => throw new HttpRequestException("not-for-state"));
        var result = await services.GetRequiredService<IPulseChecker>().CheckAsync(Ct);
        Assert.False(result.IsHealthy);
        Assert.DoesNotContain("not-for-state", JsonSerializer.Serialize(result));
        Assert.All(result.Evidence!.Assertions, a => Assert.Null(a.Passed));
    }

    [Fact]
    public async Task CallerCancellationIsNeverStored()
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        await using var services = Services(() =>
        {
            source.Cancel();
            throw new OperationCanceledException(source.Token);
        });
        var checker = services.GetRequiredService<IPulseChecker>();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => checker.TriggerAsync(source.Token));
        Assert.Null((await checker.GetStateAsync(Ct)).LastResult);
    }

    [Fact]
    public void ComparableHistoryRequiresAllPassingOrderedRulesBeforeThisExecution()
    {
        var at = DateTime.UtcNow;
        var fast = new PulseAssertion("Response time", PulseComparison.LessThan, 400, "ms", 10);
        var slow = new PulseAssertion("Response time", PulseComparison.LessThan, 400, "ms", 500);
        var status = new PulseAssertion("HTTP status", PulseComparison.Equal, 200, "", 200);
        var current = new PulseEvidence("v2", [status, slow]);
        var previous = new PulseEvidence("v2", [status, fast]);
        PulseCheckerHistoryEntry Pass(int minutes, PulseEvidence? evidence) =>
            new(PulseCheckerHealth.Healthy, null, at.AddMinutes(minutes)) { Evidence = evidence };

        PulseCheckerHistoryEntry[] history =
        [
            Pass(-1, new PulseEvidence("v1", [status, fast])),
            Pass(-1, new PulseEvidence("v2", [fast, status])),
            Pass(-1, new PulseEvidence("v2", [status])),
            Pass(-1, new PulseEvidence("v2", [status, new PulseAssertion("Response time", PulseComparison.LessThan, 500, "ms", 1)])),
            Pass(-1, null),
            Pass(-1, current),
            Pass(0, previous),
            Pass(1, previous),
        ];

        Assert.Null(current.FindLastPass(history, at));
        Assert.True(current.HasSameRules(previous));
        var expected = Pass(-2, previous);
        Assert.Same(expected, current.FindLastPass([.. history, expected, Pass(-5, previous)], at));
    }

    [Fact]
    public async Task ChangedSourceOrRuleRevisionCannotSupplyBaseline()
    {
        var store = new InMemoryStateProvider();
        await using var original = Services(() => Json("""{"replicationLagSeconds":12}"""), store: store);
        await original.GetRequiredService<IPulseChecker>().TriggerAsync(Ct);
        foreach (var rules in new[] { Rules with { Revision = 1 },
            Rules with { Metric = new JsonMetric("Data freshness", "otherLag", 30, "s") } })
        {
            await using var services = Services(() => Json("""{"replicationLagSeconds":94,"otherLag":95}"""),
                rules, store);
            var checker = services.GetRequiredService<IPulseChecker>();
            await checker.TriggerAsync(Ct);
            var state = await checker.GetStateAsync(Ct);
            Assert.Null(state.LastResult!.Evidence!.FindLastPass(state.History, state.LastExecutionDateTime!.Value));
        }
    }

    private sealed class CustomEvaluator : IHttpAssertionEvaluator
    {
        public IReadOnlyList<PulseAssertion> Evaluate(HttpAssertions rules, HttpObservation observation) =>
            [new PulseAssertion("Queue depth", PulseComparison.AtMost, 20, "", observation.Metric)];
    }

    [Fact]
    public async Task ReplacedEvaluatorAndDisabledHistoryStillPreserveCurrentEvidence()
    {
        var store = new InMemoryStateProvider();
        await store.SetStateAsync("reporting", new PulseCheckerState { IsHistoryEnabled = false }, Ct);
        await using var services = Services(() => Json("""{"replicationLagSeconds":25}"""), store: store,
            evaluator: new CustomEvaluator());
        var checker = services.GetRequiredService<IPulseChecker>();
        await checker.TriggerAsync(Ct);
        var state = await checker.GetStateAsync(Ct);
        Assert.False(state.LastResult!.IsHealthy);
        Assert.Empty(state.History);
        Assert.Equal("Queue depth", Assert.Single(state.LastResult.Evidence!.Assertions).Name);
    }

    [Fact]
    public async Task StoppingDoesNotCreateAnExecutionOrAHealthyReading()
    {
        await using var services = Services(() => Json("{}"));
        var checker = services.GetRequiredService<IPulseChecker>();
        await checker.StopAsync(Ct);
        var initial = await checker.GetStateAsync(Ct);
        Assert.False(initial.IsActive);
        Assert.Null(initial.LastResult);
        Assert.Empty(initial.History);

        await checker.StartAsync(Ct);
        await checker.TriggerAsync(Ct);
        await checker.StopAsync(Ct);
        var stopped = await checker.GetStateAsync(Ct);
        Assert.False(stopped.IsActive);
        Assert.False(stopped.LastResult!.IsHealthy);
        Assert.Null(Assert.Single(stopped.History).Evidence!.Assertions[2].Passed);
    }

    private sealed class ThrowingEvaluator : IHttpAssertionEvaluator
    {
        public IReadOnlyList<PulseAssertion> Evaluate(HttpAssertions rules, HttpObservation observation) =>
            throw new InvalidOperationException("not-for-state");
    }

    [Fact]
    public async Task EvaluatorExceptionsNeverReachStoredMessages()
    {
        await using var services = Services(() => Json("{}"), evaluator: new ThrowingEvaluator());
        var checker = services.GetRequiredService<IPulseChecker>();
        await checker.TriggerAsync(Ct);
        var state = await checker.GetStateAsync(Ct);
        Assert.False(state.LastResult!.IsHealthy);
        Assert.Null(state.LastResult.Evidence);
        Assert.DoesNotContain("not-for-state", JsonSerializer.Serialize(state));
    }

    [Fact]
    public void LegacyResultsKeepTheirWireShapeAndConstructors()
    {
        var result = new PulseCheckerResult(PulseCheckerHealth.Healthy, "ok");
        var entry = new PulseCheckerHistoryEntry(result.Health, result.Message, DateTime.UtcNow);
        Assert.DoesNotContain("Evidence", JsonSerializer.Serialize(result));
        Assert.DoesNotContain("Evidence", JsonSerializer.Serialize(entry));
        Assert.Null(JsonSerializer.Deserialize<PulseCheckerResult>("""{"Health":0}""")!.Evidence);
        Assert.Null(JsonSerializer.Deserialize<PulseCheckerHistoryEntry>("""{"Health":0}""")!.Evidence);
    }

    [Theory]
    [InlineData("https://name:credential@example.test")]
    [InlineData("https://example.test?token=credential")]
    [InlineData("https://example.test#credential")]
    [InlineData("file:///local")]
    public void RejectsSensitiveOrNonHttpUrisAtRegistration(string endpoint)
    {
        Assert.Throws<ArgumentException>(() =>
            new ServiceCollection().AddHealthieHttpAssertions("test", new Uri(endpoint), Schedule, Rules));
    }

    [Fact]
    public void EnforcesBoundsAtRegistrationAndOnCustomEvidence()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ServiceCollection().AddHealthieHttpAssertions(
            "test", Endpoint, Schedule, Rules with { MaximumBodyBytes = 65537 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ServiceCollection().AddHealthieHttpAssertions(
            "test", Endpoint, Schedule, Rules with { MaximumResponseTime = TimeSpan.Zero }));
        var item = new PulseAssertion("Load", PulseComparison.AtMost, 30, "%", 25);
        Assert.Throws<ArgumentException>(() => new PulseEvidence("v1", Enumerable.Repeat(item, 9).ToArray()));
    }

    [Fact]
    public async Task RealHttpClientMeasuresJsonFromLoopback()
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(15));
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var url = new Uri($"http://{listener.LocalEndpoint}/reporting");
        var services = new ServiceCollection();
        services.AddSingleton<IStateProvider, InMemoryStateProvider>();
        services.AddHealthieHttpAssertions("reporting", url, Schedule, Rules with { MaximumResponseTime = null });
        await using var provider = services.BuildServiceProvider();
        var checker = provider.GetRequiredService<IPulseChecker>();
        var fetch = checker.TriggerAsync(deadline.Token);
        using var connection = await listener.AcceptTcpClientAsync(deadline.Token);
        await using var stream = connection.GetStream();
        using var reader = new StreamReader(stream);
        Assert.Equal("GET /reporting HTTP/1.1", await reader.ReadLineAsync(deadline.Token));
        while (!string.IsNullOrEmpty(await reader.ReadLineAsync(deadline.Token)))
        {
        }

        const string body = """{"replicationLagSeconds":94}""";
        var response = $"HTTP/1.1 200 OK\r\nContent-Length: {body.Length}\r\nContent-Type: application/json\r\n\r\n{body}";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(response), deadline.Token);
        await fetch;
        var state = await checker.GetStateAsync(Ct);
        Assert.False(state.LastResult!.IsHealthy);
        Assert.Equal("94 s", state.LastResult.Evidence!.Assertions[1].Observed);
    }
}
