![Healthie.NET - Trust your uptime](https://raw.githubusercontent.com/ivanvyd/Healthie.NET/main/healthie.net.banner.png)

# Healthie.NET.Dashboard

[![NuGet](https://img.shields.io/nuget/v/Healthie.NET.Dashboard.svg)](https://www.nuget.org/packages/Healthie.NET.Dashboard)

Zero-dependency Blazor Server dashboard for monitoring Healthie.NET pulse checkers in real time. Delivered as a Razor Class Library with pure HTML/CSS -- no third-party UI frameworks required.

**▶ [Live demo — board.healthie-dotnet.dev](https://board.healthie-dotnet.dev)** — this dashboard, read-only, watching the real status pages of Anthropic, OpenAI, Cursor, GitHub, Cloudflare, and more. Full documentation at **[healthie-dotnet.dev](https://healthie-dotnet.dev)**.

![The Healthie.NET dashboard](https://raw.githubusercontent.com/ivanvyd/Healthie.NET/main/docs/assets/shot-dark.png)

## Installation

```shell
dotnet add package Healthie.NET.Dashboard
```

## Setup

**1. Register services in `Program.cs`:**

```csharp
using Healthie.Dashboard;

builder.Services.AddHealthieUI(options =>
{
    options.DashboardTitle = "System Health";
    options.EnableDarkModeToggle = true;
});
```

**2. Add static file middleware** (if not already present):

```csharp
app.UseStaticFiles();
```

**3a. Standalone endpoint** (non-Blazor apps) -- enable the server runtime, then map the dashboard:

```csharp
// Before builder.Build():
builder.Services.AddRazorComponents().AddInteractiveServerComponents();

// After builder.Build():
app.UseStaticFiles();
// app.MapStaticAssets(); // Also call on .NET 10+ to serve the Blazor runtime.
app.UseAntiforgery(); // After any authentication and authorization middleware
app.MapHealthieUI().RequireAuthorization("AdminPolicy"); // /healthie/dashboard
```

For .NET 10+, call `app.MapStaticAssets()`. In a standalone web project without its
own Razor files, also set `<RequiresAspNetWebAssets>true</RequiresAspNetWebAssets>` in the
project file to include the Blazor runtime script. Map the dashboard directly on the app,
not a route group. For an application mounted under a URL prefix, call
`app.UsePathBase("/prefix")` and then `app.UseRouting()` explicitly, before authentication,
authorization, and antiforgery. This lets routing match the dashboard and its live endpoints
after the prefix has been removed.

`RequireAuthorization` covers the page and its live connection. You can omit it for
a deliberately public board; set `AllowMutations = false` unless every viewer is an operator.
Do not also map another Blazor server hub in this host. In a Blazor app, embed the
component in an authorized page instead.

**3b. Embedded component** (Blazor apps) -- render directly in a Razor page:

```razor
@page "/healthie/dashboard"
@using Healthie.Dashboard.Components

<HealthieDashboard />
```

> For interactive components, the host `Routes` must have `@rendermode="InteractiveServer"` in `App.razor`.

## Features

- Event-driven real-time updates via `IPulseChecker.StateChanged` (no polling)
- Per-checker management: start, stop, trigger, reset, retime by interval or cron expression, change threshold
- Bulk actions: Start All, Stop All, Trigger All
- A read-only mode that reports everything and changes nothing — see below
- Panels for what you register — uptime, alerts, metrics, leadership, AI — see below
- Groups and tags, both editable here and seeded from code — see below
- Five views in a collapsible sidebar, with a keyboard-accessible drawer on narrow screens
- **Overview** shows fleet counts, the grouped inventory and recent changes in this session.
- **Checks** combines search, state, group and tag filters. Select a row for its latest result, evidence and available actions.
- **Run history** shows retained runs for one checker. Select an entry to inspect the result as recorded, not the current state.
- **Notifications** distinguishes delivery to alert sinks from checker health. Without alerting, it explains how to register it.
- **Configuration** summarizes host options, registered integrations and the three aggregate ECG states. It does not edit host configuration.
- Pin a checker to the top of the list
- Rows or cards, sectioned by group when it opens or flat on request, with per-group tallies
- Live event log, with a full-size view behind the expand icon
- Legend and about behind the `?` in the header
- Dark/light theme toggle
- Search and filter by name
- Mobile responsive (375px+)
- CSS-only animations that respect reduced motion. A small local JavaScript module manages keyboard focus.
- Every time shown is UTC

### Reading evidence

Checkers may attach a `PulseEvidence` to a result. For example, a check can report HTTP 200
and a replication lag of 94 seconds against a 30-second limit. The receipt shows each assertion's
expected and observed values separately. An unavailable measurement is not a zero or a pass.

The comparison uses the last earlier healthy run where every assertion passed **under the same
rules**. When no such run is retained, the dashboard says so. The history graph plots recorded
readings in order, not at evenly spaced clock intervals. Missing readings and rule changes break
the line. Checkers that don't attach evidence keep their normal status and message.

## Read-only mode

By default the dashboard can change what it shows: run a check, pause one, reset it, retime it,
retag it. That is what it is for, and it is also more than you want to hand to everyone who can
reach the URL.

```csharp
builder.Services.AddHealthieUI(options => options.AllowMutations = false);
```

That leaves a board that only reports. Every state, sparkline, group, tag, and event stays exactly
where it was; the controls that would change any of it are not rendered. Nothing is lost to the
reader, because the values behind the editors are on the board already — the schedule is the row's
rate, or its cron expression where it runs on one; the threshold is the denominator in `FAILS`; and
the group and tags are the chips under each name. The side menu, searching, filtering, grouping,
switching to cards, opening the event log, and the theme toggle all still work: they change your
view, not the checker.

**This is not authorization.** It is one setting for the whole application, applied to every viewer
alike, so it cannot hand the controls to an admin and withhold them from everyone else. It answers
*what can this board do*, never *who is looking* — for that, gate the endpoint, which composes with
it:

```csharp
// Nobody unauthenticated gets in, and nobody at all gets the buttons.
builder.Services.AddHealthieUI(options => options.AllowMutations = false);
app.MapHealthieUI().RequireAuthorization();
```

## Panels for what you register

The dashboard discovers optional capabilities through their registered interfaces. Configuration
lists which integrations the host supplies. No optional package is needed to open the dashboard.

Uptime, leader election and metrics live in the core package, so those three need no extra install —
just the call. Alerting and AI are separate packages, because each carries a dependency of its own.

| Register | What appears |
|---|---|
| `AddHealthieUptime()` | `24H` on the selected checker — uptime measured over real time — and `WORST`, the longest unbroken outage inside that window |
| `Healthie.NET.Alerting` | **Notifications**: paged alert history, aggregate delivery results and the settings a running dispatcher honours — see below |
| `AddHealthieMetrics()` | A **METRICS** view: checks run, the share that reported healthy, transitions, overlapped triggers, and mean and slowest check duration |
| `AddHealthieLeaderElection()` | A `LEADER` or `FOLLOWER` badge, hover-naming the replica — on a follower every checker sits still, which is otherwise indistinguishable from a broken board |
| `Healthie.NET.AI` | An `EXPLAIN` button on a failing checker, which asks your `IChatClient` why it has been failing |

### Notifications

Three things, in the order you need them.

**Where alerts go.** Every registered `IAlertSink`, listed from startup rather than from its first
delivery, with its delivered and failed counts and the last attempt’s status. With none configured it says so
outright — alerts raised and sent nowhere reads identically to alerts being delivered, and those are
opposite situations. Per-channel totals refer to the running process, not one specific alert.

**What has fired.** The history, newest first, a page at a time, with a filter for the ones that did
not reach every sink. It is written through your application's own `IStateProvider`, so on CosmosDB,
PostgreSQL, SQL Server, SQLite or Redis it **survives a redeploy**; on the in-memory provider it does
not. The header names the provider it went to and the cap it is kept at, so neither is a guess.

**What alerting is doing.** Minimum severity, deduplication window, delivery timeout and whether
recoveries alert, all editable and applied from the next alert. Only those four: the dispatcher reads
them on every alert, whereas its queue capacity and history length are fixed when it is built, and a
control that quietly did nothing would be worse than no control. `SEND TEST ALERT` puts one through
the real sinks — the only way to find out a webhook URL is wrong is to use it.

Settings and the test button are gated by `AllowMutations`; everything else in the view is a read and
stays under read-only mode.

### The metrics view

`AddHealthieMetrics()` attaches a `MeterListener` to the `Healthie.NET` meter, which is where this
library already emits `healthie.check.duration`, `.results`, `.transitions` and `.overlaps`. It reads
what is being published rather than instrumenting anything again, so it runs **alongside** an
OpenTelemetry exporter on the same meter, not instead of one.

It is a live count and not a time series: nothing survives a restart, and an exporter is still the
way to keep history. Opt-in for that reason — a listener costs a callback on every measurement, and
an application with an APM in front of it has somewhere better to look.

`OVERLAPS` is the figure worth watching. A checker whose check takes longer than its own interval
returns immediately, looks healthy, and is quietly running at a fraction of the rate it was asked to;
this is the only place it shows.

`24H` sits beside the board's own `UPTIME`, which is the share of the runs still in the rolling
history — a hundred results, so at a one-second interval, the last hundred seconds. They answer
different questions and disagree for good reasons, which is why both are shown.

All of it reads and none of it writes, so it all stays under `AllowMutations = false`. The exception
is `EXPLAIN`: still a read, but it spends money on your account, so it is gated with the controls
that change things.

## Groups and tags

The two look similar and answer different questions.

A checker belongs to **one group at most**. Groups are what the sectioned view splits on, so
every checker appears exactly once and a section's tallies add up to what is under it.

A checker carries **any number of tags**. Tags describe it and filter the list, and are free to
cut across groups — a `tier-1` tag can sit on checkers in three different groups.

Declare the defaults in code:

```csharp
public class RedisCachePulseChecker(IStateProvider stateProvider) : PulseChecker(stateProvider)
{
    public override string DisplayName => "Redis Cache";

    public override string DefaultGroup => "Data Stores";

    public override IReadOnlyList<string> DefaultTags => ["tier-1", "cache"];

    public override Task<PulseCheckerResult> CheckAsync(CancellationToken cancellationToken = default)
        => /* ... */;
}
```

Both can then be changed from the dashboard's side panel, and the change is stored through the
`IStateProvider` like an interval or a threshold — so it outlives a restart. The defaults only
seed a checker with no stored state; they never overwrite a change made here.

Tags are trimmed, de-duplicated case-insensitively, and ordered, so `" Tier-1 "` and `"tier-1"`
are one tag. A blank group means no group, and those checkers gather under `UNGROUPED`.

## Configuration Options

| Option | Type | Default | Description |
|---|---|---|---|
| `DashboardTitle` | `string` | `"System Health"` | Title displayed at the top of the dashboard. |
| `EnableDarkModeToggle` | `bool` | `true` | Whether the dark/light mode toggle is visible. |
| `AllowMutations` | `bool` | `true` | Whether the controls that change a checker are rendered. `false` leaves a board that only reports. |

## See Also

[Back to main README](../../README.md)
