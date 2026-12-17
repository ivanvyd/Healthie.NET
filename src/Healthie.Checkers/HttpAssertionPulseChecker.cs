using Healthie.Abstractions;
using Healthie.Abstractions.Enums;
using Healthie.Abstractions.Models;
using Healthie.Abstractions.Scheduling;
using Healthie.Abstractions.StateProviding;
using System.Buffers;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Healthie.Checkers;

/// <summary>
/// An opt-in GET with named numeric assertions. Register with
/// <see cref="HttpAssertionsExtensions.AddHealthieHttpAssertions"/>.
/// </summary>
public sealed class HttpAssertionPulseChecker : PulseChecker
{
    /// <summary>Dedicated named client, independent of existing status-only checks.</summary>
    public const string HttpClientName = "Healthie.HttpAssertions";

    private readonly IHttpClientFactory _clients;
    private readonly IHttpAssertionEvaluator _evaluator;
    private readonly HttpAssertions _rules;
    private readonly Uri _url;
    private readonly string _ruleId;

    internal HttpAssertionPulseChecker(
        IStateProvider stateProvider,
        IHttpClientFactory clients,
        IHttpAssertionEvaluator evaluator,
        string name,
        Uri url,
        PulseSchedule schedule,
        HttpAssertions rules,
        uint unhealthyThreshold)
        : base(stateProvider, schedule, unhealthyThreshold)
    {
        Name = name;
        _url = url;
        _clients = clients;
        _evaluator = evaluator;
        _rules = rules;

        // HasSameRules also compares the ordered assertions and limits. Include changes not
        // visible in those labels, without persisting an endpoint or JSON property name.
        var identity = FormattableString.Invariant(
            $"http-v1\n{url.AbsoluteUri}\n{rules.Metric?.PropertyName}\n{rules.MaximumBodyBytes}\n{evaluator.GetType().FullName}\n{rules.Revision}");
        _ruleId = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));
    }

    /// <inheritdoc />
    public override string Name { get; }

    /// <inheritdoc />
    public override async Task<PulseCheckerResult> CheckAsync(CancellationToken cancellationToken = default)
    {
        var observation = await ObserveAsync(cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var evidence = new PulseEvidence(_ruleId, _evaluator.Evaluate(_rules, observation));
            var failed = evidence.Assertions.FirstOrDefault(a => a.Passed != true);
            if (failed is null)
            {
                return new PulseCheckerResult(PulseCheckerHealth.Healthy, "All HTTP assertions passed.")
                {
                    Evidence = evidence,
                };
            }

            return new PulseCheckerResult(PulseCheckerHealth.Unhealthy,
                $"{failed.Name}: expected {failed.Expected}; observed {failed.Observed}.")
            {
                Evidence = evidence,
            };
        }
        catch (Exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // Never propagate text from a custom evaluator into the state, log or alert.
            return new PulseCheckerResult(PulseCheckerHealth.Unhealthy, "HTTP assertions could not be evaluated.");
        }
    }

    private async Task<HttpObservation> ObserveAsync(CancellationToken cancellationToken)
    {
        var observation = default(HttpObservation);
        try
        {
            using var client = _clients.CreateClient(HttpClientName);
            using var request = new HttpRequestMessage(HttpMethod.Get, _url);
            // ResponseHeadersRead ends HttpClient's timeout at the headers. Keep the same
            // deadline over any optional body read, even when the endpoint stops sending.
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(client.Timeout == Timeout.InfiniteTimeSpan
                ? TimeSpan.FromSeconds(100)
                : client.Timeout);
            var started = Stopwatch.GetTimestamp();
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token)
                .ConfigureAwait(false);
            var milliseconds = Stopwatch.GetElapsedTime(started).Ticks / (decimal)TimeSpan.TicksPerMillisecond;
            observation = new HttpObservation((int)response.StatusCode, milliseconds, null);
            if (response.StatusCode == _rules.ExpectedStatus && _rules.Metric is { } metric)
            {
                var value = await ReadMetricAsync(response.Content, metric.PropertyName, _rules.MaximumBodyBytes,
                    deadline.Token).ConfigureAwait(false);
                observation = observation with { Metric = value };
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // Preserve measurements already made. A timeout, invalid body, or transport failure
            // leaves the missing observations unavailable, not zero. Never echo exception details.
        }

        return observation;
    }

    private static async Task<decimal?> ReadMetricAsync(
        HttpContent content, string property, int limit, CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength > limit)
        {
            return null;
        }

        var bytes = ArrayPool<byte>.Shared.Rent(limit);
        try
        {
            // Non-expandable stream: chunked responses cannot force an unbounded allocation.
            // Limit the writable segment, not just the pool request (which may return a larger array).
            using var buffer = new MemoryStream(bytes, 0, limit, writable: true, publiclyVisible: false);
            buffer.SetLength(0);
            await content.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
            return ReadMetric(bytes.AsSpan(0, (int)buffer.Length), property);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(bytes, clearArray: true);
        }
    }

    private static decimal? ReadMetric(ReadOnlySpan<byte> bytes, string property)
    {
        var reader = new Utf8JsonReader(bytes, new JsonReaderOptions { MaxDepth = 16 });
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
        {
            return null;
        }

        decimal? value = null;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var selected = reader.ValueTextEquals(property);
            if (!reader.Read())
            {
                return null;
            }

            if (!selected)
            {
                reader.Skip();
                continue;
            }

            // Reject duplicates and avoid rounding an over-precise value down to a passing one.
            if (value is not null || reader.TokenType != JsonTokenType.Number ||
                reader.ValueSpan.IndexOfAny((byte)'E', (byte)'e') >= 0 ||
                reader.ValueSpan.Length > 28 + (reader.ValueSpan.Contains((byte)'.') ? 1 : 0)
                    + (reader.ValueSpan[0] == '-' ? 1 : 0) ||
                !reader.TryGetDecimal(out var number))
            {
                return null;
            }

            value = number;
        }

        return reader.TokenType == JsonTokenType.EndObject && !reader.Read() ? value : null;
    }
}
