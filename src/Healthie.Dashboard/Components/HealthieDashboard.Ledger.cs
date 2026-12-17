using Healthie.Abstractions.Insights;
using Healthie.Abstractions.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace Healthie.Dashboard.Components;

public sealed partial class HealthieDashboard
{
    private static readonly (BoardView View, string Title, MarkupString Icon)[] Pages =
    [
        (BoardView.Overview, "Overview", HealthieIcons.LayoutGrid),
        (BoardView.Checkers, "Checks", HealthieIcons.Rows),
        (BoardView.History, "Run history", HealthieIcons.RotateCcw),
        (BoardView.Alerts, "Notifications", HealthieIcons.Bell),
        (BoardView.Configuration, "Configuration", HealthieIcons.Settings),
    ];

    private static readonly string[] StateNames = ["Healthy", "Suspicious", "Unhealthy", "Paused", "Pending"];

    private readonly string _railId = $"hpm-menu-{Guid.NewGuid():N}";
    private bool _drawerOpen;
    private bool _activateDrawer;
    private bool _focusPage;
    private bool _focusDetail;
    private ElementReference _drawer;
    private ElementReference _drawerOpener;
    private ElementReference _pageTitle;
    private ElementReference _detail;

    private string? _stateFilter;
    private string _outcome = string.Empty;
    private PulseCheckerHistoryEntry? _run;
    private AlertInsight? _selectedAlert;
    private bool _alertsError;
    private int _alertQuery;

    private List<CheckerGroup> _groups = [];
    private List<CheckerGroup> _visibleGroups = [];
    private List<string> _tags = [];
    private int _healthy;
    private int _suspicious;
    private int _unhealthy;
    private int _inactive;
    private string PulseRate { get; set; } = "—";

    private bool IsInventory => _view is BoardView.Checkers or BoardView.Overview;

    private string PageTitleText => _view switch
    {
        BoardView.Checkers => "Health checks",
        BoardView.Metrics => "Metrics",
        _ => Pages.First(item => item.View == _view).Title,
    };

    private string PageNote => _view switch
    {
        BoardView.Overview => Options.DashboardTitle,
        BoardView.Checkers => $"{_filtered.Count} of {_states.Count} checks · {_navSection ?? "All groups"}",
        BoardView.History => $"{(_selected is null ? "No check selected" : DisplayNameOf(_selected))} · All times UTC",
        BoardView.Alerts => "Alert delivery is independent of check health.",
        BoardView.Configuration => $"{Options.DashboardTitle} · Host configuration",
        _ => "Process counters",
    };

    private (string Name, bool Available)[] Integrations =>
    [
        ("Uptime", _uptimeInsights is not null),
        ("Notifications", _alertInsights is not null),
        ("Leader election", _leadershipInsights is not null),
        ("Metrics", _metricsInsights is not null),
        ("Diagnosis", _diagnosisInsights is not null),
    ];

    private static string StateLabel(PulseCheckerState state) =>
        state.IsActive ? state.LastResult?.Health.ToString() ?? "Pending" : "Paused";

    private void OnStateFilterChanged(ChangeEventArgs args)
    {
        _stateFilter = args.Value?.ToString();
        Refresh();
    }

    private void OnGroupFilterChanged(ChangeEventArgs args)
    {
        _navSection = args.Value?.ToString() is { Length: > 0 } group ? group : null;
        Refresh();
    }

    private async Task InspectAsync(string name)
    {
        _view = BoardView.Checkers;
        _focusDetail = true;
        await SelectAsync(name);
    }

    private async Task ChangeHistoryAsync(ChangeEventArgs args)
    {
        if (args.Value is string name && _states.ContainsKey(name))
        {
            await SelectAsync(name);
        }
    }

    // Keep inspecting the same immutable reading while new runs arrive. If it falls
    // out of retention, do not quietly replace its evidence with that of another run.
    private PulseCheckerHistoryEntry? CurrentRun =>
        _run is null
            ? _selectedState?.History.LastOrDefault(MatchesOutcome)
            : _selectedState?.History.FirstOrDefault(item => item == _run && MatchesOutcome(item));

    private bool MatchesOutcome(PulseCheckerHistoryEntry item) =>
        _outcome.Length == 0 || item.Health.ToString() == _outcome;

    private void ClearRun() => _run = null;

    private void InspectRun(PulseCheckerHistoryEntry run)
    {
        _run = run;
        _focusDetail = true;
    }

    private AlertInsight? CurrentAlert =>
        _selectedAlert is not null && VisibleAlerts.Contains(_selectedAlert)
            ? _selectedAlert : VisibleAlerts.FirstOrDefault();

    private void InspectAlert(AlertInsight alert)
    {
        _selectedAlert = alert;
        _focusDetail = true;
    }

    private string DeliveryLabel(AlertInsight alert) =>
        alert.Delivered ? "Delivered" : _alertInsights?.Sinks.Count == 0 ? "Not sent" : "Not fully delivered";

    private void ReturnToList() => _focusPage = true;

    private void OpenDrawer() => _activateDrawer = _drawerOpen = true;

    private async Task CloseDrawerAsync()
    {
        if (_drawerOpen && _dialogModule is not null)
        {
            await _dialogModule.InvokeVoidAsync("deactivateDialog", _drawer);
        }

        _activateDrawer = _drawerOpen = false;
    }

    private Task OnDrawerKeyDown(KeyboardEventArgs args) =>
        args.Key == "Escape" ? CloseDrawerAsync() : Task.CompletedTask;

    private async Task ShowLogFromMenuAsync()
    {
        await CloseDrawerAsync();
        await ToggleLogAsync();
    }
}
