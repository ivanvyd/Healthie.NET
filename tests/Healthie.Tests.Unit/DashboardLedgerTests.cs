using Bunit;
using Healthie.Abstractions.Enums;
using Healthie.Abstractions.Insights;
using Healthie.Abstractions.Models;
using Healthie.Dashboard;
using Healthie.Dashboard.Components;
using Healthie.Dashboard.Services;
using Microsoft.AspNetCore.Components.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Healthie.Tests.Unit;

public sealed class DashboardLedgerTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly BoardService _service = new();

    public DashboardLedgerTests()
    {
        _context.Services.AddSingleton<IHealthieDashboardService>(_service);
        _context.Services.AddSingleton(new HealthieUIOptions { AllowMutations = false });
        _context.Services.AddSingleton<HealthieThemeState>();
        _context.Services.AddSingleton<DashboardStateHandoff>();
        _context.Services.AddLogging();
        _context.Services.AddSingleton<ComponentStatePersistenceManager>();
        _context.Services.AddSingleton(sp => sp.GetRequiredService<ComponentStatePersistenceManager>().State);
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.JSInterop.SetupModule("./_content/Healthie.NET.Dashboard/healthie.js").Mode = JSRuntimeMode.Loose;
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public void Receipt_ShowsOnlyTheMatchingEarlierPass_AndDoesNotInferCause()
    {
        var board = _context.Render<HealthieDashboard>();
        var receipt = board.Find(".hpm-receipt");
        Assert.Contains("Last comparable pass", receipt.TextContent);
        Assert.Contains("12 s", receipt.TextContent);
        Assert.DoesNotContain("17 s", receipt.TextContent);
        Assert.DoesNotContain("secret-rule", receipt.TextContent);
        Assert.Contains("94 s", receipt.TextContent);
        Assert.Contains("200", receipt.TextContent);
        Assert.Contains("Failed", receipt.TextContent);
        Assert.Empty(board.FindAll(".hpm-receipt script"));
        Assert.Equal("Unhealthy", board.Find(".hpm-overall").TextContent);
        Assert.Empty(board.FindAll(".hpm-row-actions, .hpm-sel-actions, .hpm-fields, .hpm-explain"));

        board.Find("button[aria-label='Run history']").Click();
        Assert.Equal(3, board.FindAll(".hpm-record").Count);
        board.FindAll(".hpm-record")[2].Click();
        Assert.Contains("12 s", board.Find(".hpm-receipt").TextContent);
        Assert.DoesNotContain("94 s", board.Find(".hpm-receipt").TextContent);
        Assert.Contains("No earlier pass", board.Find(".hpm-receipt").TextContent);

        board.Find("select[aria-label='Run outcome']").Change("Unhealthy");
        Assert.Single(board.FindAll(".hpm-record"));
        Assert.Contains("94 s", board.Find(".hpm-receipt").TextContent);
        Assert.Equal(1, _service.Loads);
    }

    [Fact]
    public void Overview_CarriesThePulseAndSelectionThroughEveryView()
    {
        var board = _context.Render<HealthieDashboard>();
        var id = board.Find(".hpm-header pattern").Id;
        board.Find(".hpm-nav-toggle").Click();
        Assert.Equal("false", board.Find(".hpm-nav-toggle").GetAttribute("aria-expanded"));
        board.Find(".hpm-nav-toggle").Click();
        Assert.Equal("true", board.Find(".hpm-nav-toggle").GetAttribute("aria-expanded"));
        foreach (var page in new[] { "Checks", "Run history", "Notifications", "Configuration", "Overview" })
        {
            board.Find($"button[aria-label='{page}']").Click();
            Assert.Equal(page, board.Find(".hpm-nav-item[aria-current=page]").GetAttribute("aria-label"));
            Assert.Equal(id, board.Find(".hpm-header pattern").Id);
            Assert.Equal("Unhealthy", board.Find(".hpm-header .hpm-overall").TextContent);
            Assert.Empty(board.FindAll(".hpm-view-actions, .hpm-fields, .hpm-sel-actions"));
            if (page == "Notifications") Assert.Contains("Alerting is not installed", board.Markup);
            if (page == "Configuration")
            {
                var ids = board.FindAll("pattern").Select(node => node.Id).ToList();
                Assert.Equal(4, ids.Distinct().Count());
                Assert.Equal(3, board.FindAll(".hpm-preview").Count);
            }
        }
        Assert.Equal(1, _service.Loads);
    }

    [Fact]
    public void StateFilter_DoesNotChangeTheOverallPulse()
    {
        var board = _context.Render<HealthieDashboard>();
        board.Find("select[aria-label='Filter by state']").Change("Pending");
        Assert.Single(board.FindAll(".hpm-row"));
        Assert.Contains("Pending", board.Find(".hpm-row").TextContent);
        Assert.Equal("Unhealthy", board.Find(".hpm-header .hpm-overall").TextContent);
        board.Find("select[aria-label='Filter by state']").Change("");
        Assert.Equal(2, board.FindAll(".hpm-row").Count);
    }

    [Fact]
    public void Notifications_KeepsDeliveryIndependentAndReadOnly()
    {
        _context.Services.AddSingleton<IAlertInsights>(new AlertStore());
        var board = _context.Render<HealthieDashboard>();
        board.Find("button[aria-label='Notifications']").Click();
        Assert.Contains("Not sent", board.Find(".hpm-record").TextContent);
        Assert.Contains("Healthy", board.Find(".hpm-record").TextContent);
        Assert.Contains("NO SINK CONFIGURED", board.Find(".hpm-sinks").TextContent);
        Assert.Equal("Unhealthy", board.Find(".hpm-header .hpm-overall").TextContent);
        Assert.Empty(board.FindAll(".hpm-view-actions, .hpm-fields"));
    }

    private sealed class AlertStore : IAlertInsights
    {
        public int DroppedCount => 0;
        public IReadOnlyList<AlertSinkStatus> Sinks => [];
        public Task<AlertPage> GetAlertsAsync(int skip, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult(new AlertPage(
                [new("report", "Reporting", PulseCheckerHealth.Unhealthy, PulseCheckerHealth.Healthy,
                    "Recovered", DateTime.UtcNow, false)], 1, "Memory", 10));
    }

    private sealed class BoardService : StubDashboardService
    {
        public int Loads { get; private set; }

        public override Task SubscribeToStateChangesAsync(
            Func<string, PulseCheckerState, Task> onStateChanged, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public override Task UnsubscribeFromStateChangesAsync(
            Func<string, PulseCheckerState, Task> onStateChanged, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public override Task<Dictionary<string, string>> GetDisplayNamesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new Dictionary<string, string> { ["report"] = "Reporting" });

        private static PulseEvidence Measured(int seconds, int limit = 30) => new("secret-rule", [
            new("HTTP", PulseComparison.Equal, 200, "", 200),
            new("Lag <script>", PulseComparison.AtMost, limit, "s", seconds),
        ]);

        public override Task<Dictionary<string, PulseCheckerState>> GetAllStatesAsync(CancellationToken cancellationToken = default)
        {
            Loads++;
            var at = DateTime.UtcNow;
            return Task.FromResult(new Dictionary<string, PulseCheckerState>
            {
                ["report"] = new()
                {
                    LastExecutionDateTime = at,
                    LastResult = new(PulseCheckerHealth.Unhealthy) { Evidence = Measured(94) },
                    History =
                    [
                        new(PulseCheckerHealth.Healthy, "Pass", at.AddMinutes(-2)) { Evidence = Measured(12) },
                        new(PulseCheckerHealth.Healthy, "Other rule", at.AddMinutes(-1)) { Evidence = Measured(17, 60) },
                        new(PulseCheckerHealth.Unhealthy, "Failure", at) { Evidence = Measured(94) },
                    ],
                },
                ["waiting"] = new(),
            });
        }
    }
}
