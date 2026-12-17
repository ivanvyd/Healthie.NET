# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [5.0.0] - 2026-12-17

### Added

- Evidence Ledger puts Overview, Checks, Run history, Notifications and Configuration in a compact
  workspace. Collapse or expand the desktop sidebar, or use the keyboard-accessible mobile menu.
  The aggregate ECG retains its waveform, adds an explicit state label and respects reduced motion.
- Opt in to named HTTP assertions with `AddHealthieHttpAssertions` to verify status, time to
  response headers and one allowlisted numeric JSON field. Check receipts show expected versus
  observed, and compare a retained run with the last earlier pass under the same rules. Missing
  or incomparable observations do not appear as passes or chart points. Raw response bodies
  are not retained. Existing checkers still work, and custom checkers can supply `PulseEvidence`.

### Fixed

- Keep scheduled checks, lease election and uptime recording running through local timeouts.
  Bound alert delivery waits and isolate stuck sinks. Alerts with no sink no longer show as delivered.
- Render the standalone dashboard as an actual Blazor page. Its authorization applies to the
  page and live connection, not just the initial request.
- Ship the Cosmos SDK's required Newtonsoft.Json dependency. Update the affected JSON, SQL Server
  and Aspire dependencies and build with the patched .NET 10.0.405 SDK.

### Upgrading from 4.x

- .NET 8 and .NET 10 remain supported. Review custom CSS or automation that depended on old
  dashboard markup. `AllowMutations = false` hides controls; use authorization to restrict data access.
- Standalone hosts register interactive server components and use antiforgery middleware. Map
  `MapHealthieUI()` directly on the app, not a route group. For a path prefix, call `UsePathBase`
  then `UseRouting`, before authentication, authorization and antiforgery. On .NET 10, map
  static assets and set `RequiresAspNetWebAssets` to `true` if the host has no Razor files.
  Existing Blazor hosts should embed `HealthieDashboard` instead of mapping another hub.


## [4.1.4] - 2026-09-30

### Fixed

- Timer-scheduled checks now continue after an individual scheduling caller cancels, while host
  shutdown still stops them; an older overlapping result can no longer overwrite newer checker state.
- Bulk dashboard state reads and AI diagnoses now avoid redundant state-provider calls.
- Workflow dispatch inputs are passed to shell steps as environment variables, preventing command
  injection through a supplied version or branch name.
- Dashboard status text has stronger contrast, and checker details expose their meaning to assistive
  technology.

## [4.1.3] - 2026-09-29

### Fixed

- Compatible runtime and test dependencies now track their current releases, including the latest
  Quartz 3 line for the existing `net8.0` and `net10.0` provider. Dependabot now leaves the
  incompatible Quartz 4 migration for a future Healthie.NET major release.
- The test projects now run on xUnit 4 through Microsoft Testing Platform, so .NET 10 executes the
  unit and browser suites instead of rejecting their legacy VSTest target.
- The Aspire sample now uses the matching 13.5.4 AppHost SDK and its recommended CLI bundle, and the
  redundant direct SSH.NET test pin was removed after Testcontainers adopted the patched release.
- The Scorecard upload action is pinned to the current immutable CodeQL Action 4.38.2 commit.

## [4.1.2] - 2026-09-12

### Fixed

- The dashboard event-log and about dialogs now move focus inside, keep keyboard focus contained,
  close with Escape, and restore focus to the control that opened them.
- Dashboard checker rows now expose selection as a real button alongside their action buttons,
  removing nested interactive controls while preserving whole-row pointer selection.
- A dashboard state-provider failure now shows a recoverable unavailable state with a retry action
  instead of looking like an empty installation with no registered checkers.
- The Blazor sample now keeps the dashboard stylesheet in its static host head, preventing an
  unstyled flash while the interactive head reconnects on a slow network.
- HTTP checker display names and result messages now omit URI user information, query strings, and
  fragments, server-controlled reason phrases, and transport exception details, preventing embedded
  credentials and tokens from reaching stored history, alerts, logs, or the dashboard while requests
  still use the complete configured URI.
- Alert-history persistence now loads durable history before its first post-restart write and
  coalesces changes raised during a slow state-provider write into one latest-state follow-up. This
  preserves earlier alerts without duplicating the new one and avoids an unbounded queue of tasks
  and redundant full-history writes during alert bursts.
- The Web API sample maps its unauthenticated management API and mutation-enabled MCP endpoint only
  in Development, so deploying the sample with a production environment no longer exposes those
  local demonstration surfaces. Liveness and readiness probes remain available.
- History clearing and startup trimming now use optimistic concurrency, so they no longer overwrite
  a check result or setting changed by another replica between the read and write.
- Leader election now serializes schedule changes with leadership transitions and reconciles every
  registered checker's persisted active state and schedule through a bulk read on lease renewal. A
  pause or cadence change made through another replica now reaches the leader, a fresh leader
  removes inactive durable jobs left by the previous process, and reconciliation runs with bounded
  concurrency while an independent lease heartbeat prevents slow scheduler calls from expiring an
  otherwise healthy leader. Partial and cancelled transitions remain tracked until cleanup succeeds,
  and shutdown does not release the lease over work it could not stop.
- CosmosDB multi-state reads now use `ReadManyItemsAsync`, avoiding one sequential network round
  trip per checker during dashboard loads and leader renewal.
- The in-memory lease provider now returns exactly one winner when replicas contend concurrently.
- Coravel, Hangfire, Temporal, and the leader-election decorator now validate schedules before they
  are persisted. Cronos expressions requiring an absent jitter seed are reported as validation
  failures instead of escaping as server errors. The built-in timer also rejects periods outside
  `PeriodicTimer`'s supported range before replacing a working schedule.
- Temporal now preserves Healthie.NET's six-field, leading-seconds cron meaning by translating it
  to Temporal's seven-field seconds form. It rejects Cronos-only relative-day and descending-range
  expressions whose Temporal meaning differs, and fixed periods outside Temporal's supported range,
  before an existing schedule is removed.
- Uptime recording now starts a new observation segment on the first fresh result after a process
  restart, even when its health matches persisted state. Time while no process was observing the
  checker remains unknown, and a transition that finds the bounded queue full is retried by the next
  fresh result.

## [4.1.1] - 2026-08-14

### Fixed

- **The dashboard cropped its own rows on anything narrower than a laptop.** The row and its column
  header share one track definition, and two rules overrode it: a read-only board drops the controls
  column, and a narrow viewport folds the row down to three. Written as separate rule sets they
  fought on specificity, and `.hpm-list--readonly .hpm-row` outranks a `.hpm-row` inside a media
  query -- so on a read-only board the fold never applied at any width. Every row was drawn with
  five tracks demanding 556px inside a 342px phone: 214px of columns clipped off the right, the name
  squeezed to its 160px minimum to make room for columns that were not visible anyway, and no
  scrollbar to reach them, because the overflow was clipped rather than scrolled. The definition is
  now a single custom property on the list, which is the one element both variants already sit on,
  so the fold cannot be outranked.
- **The last column was clipped on an ordinary 1280 laptop, read-only or not.** The detail panel
  moved below the list at 1100px, but a full row needs a 706px column and the list only reaches that
  at 1402px of viewport -- so between those two the three columns fitted the window while the middle
  one no longer fitted a row. That threshold is now 1400px, calibrated on the editable board, which
  is the wider of the two and the default.
- **Group and tag chips were sliced down the middle on a phone.** They sit on the row's sub-line,
  which truncates with `text-overflow: ellipsis` -- and that ellipsizes text, not an inline-flex
  pill, so a chip was cut mid-shape instead. The folded row has vertical room the wide one does not,
  so the line now wraps there, exactly as it already does on a card.
- **Cards lost their rate, sparkline and last-checked time on a phone.** The three cells were hidden
  for every layout below 820px, but only the row layout was short of width; a card stacks them into
  areas down its own length, where they fit. They are now hidden for the row layout alone.

### Changed

- **The packages point at [healthie-dotnet.dev](https://healthie-dotnet.dev).** `PackageProjectUrl`
  is the landing site rather than the repository, because NuGet renders it as the package's "Project
  website" and a reader who clicks it wants documentation and the live board, not a source tree.
  `RepositoryUrl` still points at GitHub, so Source Link and NuGet's own source link are unaffected.
  Every package README now links the documentation site alongside the live demo, which moved to
  [board.healthie-dotnet.dev](https://board.healthie-dotnet.dev).
- **Releases carry build provenance.** The release workflow attests which workflow, at which commit,
  produced each package, so `gh attestation verify <package>.nupkg --repo ivanvyd/Healthie.NET`
  proves a download came from this repository. The SBOM already said what went into a package; this
  says who built it, which is the half a tampered build would otherwise be free to restate.
- The repository README leads with a screenshot rather than a 10MB animation, and `Healthie.NET.Redis`
  gained the header every other package README already had.

## [4.1.0] - 2026-07-30

Twenty packages was too many, and two of them had no business being separate. This release fixes
that without breaking anything: **an application on 4.0.0 upgrades by changing nothing.**

### Added

- **`Healthie.NET`**, the package to install first. It carries no code of its own, only a dependency
  on `Healthie.NET.DependencyInjection`, so it is one install and one dependency rather than a
  bundle -- no provider, scheduler or UI framework arrives with it. The name people guess did not
  exist before, and the actual entry point was called `DependencyInjection`, which reads like
  plumbing rather than the way in.
- **Uptime reporting and leader election are in the core package.** `AddHealthieUptime()` and
  `AddHealthieLeaderElection()` need nothing else installed. Both stay opt-in: nothing runs until
  you call them.

### Deprecated

- **`Healthie.NET.Uptime`** and **`Healthie.NET.LeaderElection`**. Neither carried a third-party
  dependency, so keeping them separate cost two installs and saved nothing -- the provider packages
  exist to keep Npgsql or Temporalio off machines that do not use them, and these two were not
  providers.

  **Nothing breaks.** Both packages are still published, now as assemblies of type forwards, so an
  application that references either keeps compiling *and* keeps running untouched. That is what
  makes this a minor release: moving a type between assemblies is a binary break the compiler cannot
  see, because source keeps building and only the runtime finds out. Remove the reference whenever it
  suits you; neither package will gain features.

### Fixed

- **The sample Dockerfiles took their .NET base images by mutable tag.** A tag is a different image
  next week, so the build that passed review is not the build that ships. Both are pinned by digest,
  which Dependabot updates the way it updates a package version. Closes four OpenSSF Scorecard
  *Pinned-Dependencies* findings.

### Security

- **An Azure CosmosDB key committed in May 2025 was confirmed dead and the alert closed.** It had
  already been removed from the working tree; the account it belonged to no longer exists in the
  owning tenant, verified by enumerating every Cosmos account across that tenant's subscriptions, so
  the key authenticates to nothing. It remains in history at `ee0c78e`, inert.
- **Stray screenshots can no longer be committed.** Root-level PNGs are ignored, scoped to the root
  so the images the docs and samples genuinely ship are untouched.

## [4.0.0] - 2026-07-30

Twelve new packages, the schedule model several of them needed, and optimistic concurrency on the
state contract.

**Source-compatible: an application that upgrades without touching its code still compiles and still
behaves as it did.** Nothing public was removed or renamed, and every new interface member is a
defaulted one, so a provider or scheduler written against 3.x keeps working. Two things to know
before upgrading:

- **One binary break.** `HealthieTools`, the MCP read-only tool class, gained a defaulted
  `HealthieMcpOptions?` parameter on its constructor so it could read the page-size option it had
  been ignoring. Calling code still compiles unchanged; an assembly compiled against 3.1.4 and not
  rebuilt does not. Recompiling is enough, and that break is why this is a major rather than a minor.
- **The relational providers alter an existing table on startup** to add the version column
  optimistic concurrency needs. See *Optimistic concurrency* below.

### Added

- **Optimistic concurrency on `IStateProvider`.** A state write can now be made conditional on the
  state not having changed since it was read, closing the lost update that has been documented on
  `CosmosDbStateProvider` since the beginning: a setting changed from the dashboard could be
  overwritten by a check that had read the state first. `GetStateEntryAsync` returns the state with
  the version it was read at, and `TrySetStateAsync` writes only if that version is still current,
  reporting a refused write rather than throwing -- under contention a conflict is expected, not
  exceptional. `UpdateStateAsync` is the read-modify-write retry loop over the pair, and every
  setting on `PulseChecker` goes through it -- as does a check storing its own result, which reads
  and writes the whole state and so used to put every other field back to what it was when the
  check started. Within one process a semaphore hid that; across two replicas sharing one store
  nothing did, and that is the direction the dashboard actually loses to.

  This was expected to need a major release and did not. The new members are defaulted interface
  methods: a provider written against the old two-method interface still compiles, still works, and
  reports `SupportsOptimisticConcurrency == false` rather than pretending. CosmosDB uses ETags,
  the relational providers a version column added to existing tables on startup, and the in-memory
  provider a compare-and-swap.
- **`HealthChanged` on `PulseCheckerStateChangedEventArgs`**, with `PreviousHealth` and
  `CurrentHealth` beside it. `StateChanged` fires on every check -- a stored result always moves the
  execution time -- which was listed as a known issue and is not one: the dashboard redraws from
  exactly those events. What was missing was a way to ask the narrower question, so every handler
  that only cared about a component going down reached into `OldState`/`NewState.LastResult?.Health`
  and worked it out again. The alerting and uptime packages were doing that identically; both now
  read `PreviousHealth` and `CurrentHealth` from the event instead of digging for them.
- **Slack, Microsoft Teams and PagerDuty alert sinks**, in `Healthie.NET.Alerting` beside the
  webhook. Each of those three rejects arbitrary JSON and wants its own shape, so the generic
  webhook never actually reached them without something in between to reshape it -- which its own
  remarks admitted, in the phrase "Teams through a Power Automate flow". They need no dependency the
  package did not already have, so they are sinks rather than a package each. Teams targets the
  Workflows URL and an Adaptive Card, because the Office 365 connectors and the `MessageCard`
  payload they took are retired. PagerDuty resolves the incident it opened rather than raising a
  second one: `Alert.DeduplicationKey` and `Alert.IsRecovery` already existed for exactly that.
- **`Healthie.NET.Redis`.** State is written on every tick of every checker, and Redis is the store
  that does not mind: a relational provider does a round trip to a disk-backed engine for each of
  those writes, and this does one to memory. One hash per checker holding the state, the type it was
  written as, and a version, so the compare and the write are a single Lua script -- Redis runs one
  to completion without interleaving anything else, which is the guarantee a read-then-write cannot
  give. Durability is whatever the Redis is configured for, and the package README says so rather
  than implying more.
- **A startup warning when a surface that can change a checker is reachable without
  authenticating.** `AddHealthieController` still does not require authorization unless asked, and
  the dashboard's `AllowMutations` still defaults to `true` -- both are deliberate and changing
  either would break every application that maps them. What was missing was anyone being told: an
  application that maps one and stops there lets whoever can reach it stop a checker or clear a
  failing streak, which hides an incident rather than reporting one. Logged once, at `Warning`, on
  application start.

  Asked of the endpoints rather than of the flags that built them, so an application that applied
  authorization its own way -- `RequireAuthorization()`, an endpoint group, its own attribute -- is
  not warned at. A warning that fires on correctly secured applications gets filtered out, and then
  it is not there for the one that needs it.
- **Schedules.** `PulseSchedule` says either "every this long" or "on this cron expression", and
  sits alongside `PulseInterval` rather than replacing it. The enum stopped at five minutes, which
  is short of what a certificate-expiry or disk-space check wants. Cron is standard Unix syntax and
  is evaluated in UTC by every scheduler.
- **`Healthie.NET.Postgres`, `Healthie.NET.SqlServer`, `Healthie.NET.Sqlite`** and the
  `Healthie.NET.Relational` engine behind them, which works against any database with an ADO.NET
  driver. PostgreSQL also covers Databricks Lakebase, which is managed PostgreSQL.
- **`Healthie.NET.Hangfire`.** Schedules live in Hangfire's storage, so they survive a restart and
  each occurrence runs on exactly one replica.
- **`Healthie.NET.Coravel`**, for applications already running Coravel. Coravel has no API for
  removing a scheduled job, so Healthie owns the due times and Coravel supplies the tick; the
  package README says so, and says to use the built-in timer if Coravel is not already there.
- **`Healthie.NET.Temporal`.** Schedules live in the Temporal cluster. It needs a cluster and the
  SDK carries a native core, both of which the README weighs against Hangfire and the built-in timer.
- **`Healthie.NET.Checkers`.** HTTP endpoints, TCP ports, TLS certificate expiry, DNS resolution and
  disk space, with no checker code to write. Certificate expiry and disk space report *suspicious*
  before they report unhealthy, because both are gradual and the warning is the useful signal.
- **`Healthie.NET.Alerting`.** Health changes become alerts, delivered to a webhook or your own
  `IAlertSink`, with transition-only firing, recovery notifications and flap suppression. A sink that
  throws, hangs or backs up cannot delay a check, hold its semaphore, or mark anything unhealthy.
- **`Healthie.NET.Uptime`.** Records health transitions rather than checks, so uptime is exact over
  any window and small enough to keep for a year -- the rolling history holds a hundred results,
  which for a one-second checker is a hundred seconds. Time the application was not running is
  reported as unknown rather than counted as either up or down.
- **`Healthie.NET.LeaderElection`.** Runs the checks on one replica at a time. Without it, three
  replicas ask a database three times whether it is healthy and race to write the same state.
- **Metrics and traces.** A `Meter` and an `ActivitySource` named `Healthie.NET`, discovered by
  OpenTelemetry by name with no package to install: check duration, results by health, health
  transitions, and triggers skipped because the previous check had not finished. That last one is
  the only place a checker outlasting its own interval shows up.
- **Bulk state reads.** `IStateProvider.GetStatesAsync` reads every checker in one call, which is
  what a dashboard load and a list request do. Defaulted to the old one-read-per-name behaviour, so
  existing providers are unaffected.
- **State removal.** `IStateProvider.DeleteStateAsync` cleans up after a checker that was renamed or
  removed. Defaulted to refuse rather than to silently do nothing.

- **The dashboard shows what the feature packages know.** Installing one used to change what the
  application did and nothing about the one screen an operator looks at, so uptime, alerts and
  leadership were only visible to whatever the host wired up itself. Each now has a small read-only
  contract in `Healthie.NET.Abstractions` that its package implements, and the board renders the
  panel when the container can resolve it: uptime over the last day and the longest outage in it
  beside the run-based percentage, a drawer of recent alerts saying which reached their sinks and
  which did not, a badge saying whether this replica is the one running the checks, and a button
  that asks the model why a checker has been failing. An application that installs none of them gets
  the board exactly as it was.

  Read-only throughout, so all of it shows under `HealthieUIOptions.AllowMutations = false` -- the
  one exception is asking the model, which is still a read but spends money on the host's account,
  and is gated with the controls that change things.
- **The alert history is persisted and paged.** It is written through the application's own
  `IStateProvider`, so a deployment on CosmosDB, PostgreSQL, SQL Server, SQLite or Redis keeps its
  alerts across a redeploy and one left on the in-memory provider does not. There is no second
  storage contract to configure and no provider had to learn about alerts. `IAlertInsights` reads a
  page at a time and reports the total, because the question asked most often is asked just after a
  restart, about what happened before it -- which is exactly what a last-twenty list throws away.
  Bounded at `HistoryLength`, and the view says how many are kept, of what cap, in which provider.
- **The dashboard shows where alerts are delivered**, with each sink's delivered and failed counts
  and its last error. An application that installed alerting and never configured a sink raises
  alerts that reach nobody, and a healthy-looking list of them was indistinguishable from one that
  was notifying people; sinks are now listed from startup rather than from their first delivery, and
  one that recovers stops being reported as failing.
- **Alerting is configurable from the dashboard**: minimum severity, deduplication window, delivery
  timeout, and whether recoveries alert. Those four and no others, because they are the ones the
  dispatcher reads on every alert -- its queue capacity and history length are fixed when it is
  built, so they are shown as facts rather than offered as controls that would quietly do nothing.
  There is also a test alert, which goes through the real sinks: the only way to find out that a
  webhook URL is wrong is to use it.
- **`AddHealthieMetrics()`** collects the library's own instruments in-process behind
  `IMetricsInsights`, and the dashboard grows a metrics view: checks run, the share that reported
  healthy, transitions, mean and slowest check duration, and results by health. A `MeterListener` on
  the `Healthie.NET` meter, so it reads what is already being emitted and runs alongside an
  OpenTelemetry exporter rather than instead of one. Opt-in, because a listener costs a callback on
  every measurement and an application with an APM has somewhere better to look.

  Overlapped triggers get their own figure. A checker whose check outlasts its own interval looks
  healthy and is quietly running at a fraction of the rate it was asked to, and this is the only
  place that shows.
- **A side menu on the dashboard**, listing an overview, a section per group with its tally and worst
  state, and the alerts, metrics, event-log and about views. Picking a group narrows the list and picking it
  again is the way back; it combines with the search box and the tag filter rather than clearing
  them, and the groups it lists come from the store rather than from the rows currently surviving
  those filters -- a menu that dropped a group because a search had narrowed it away would take away
  the means of getting back to it.

  A rail rather than an overlay drawer, and collapsing to its icons rather than disappearing. This
  package ships no JavaScript of its own, and an off-canvas drawer needs a focus trap to be honest
  about keyboard use. Below 820px it becomes a scrolling strip above the list.
- **The dashboard opens sectioned by group** rather than as one flat list. A group is a partition, so
  the sectioned view answers what is wrong and where at a glance; a flat list of forty checkers asks
  the reader to do that grouping themselves. Checkers with no group collect under one heading, so the
  default hides nothing. The `GROUP` button still switches to the flat list.
- **A cron expression can be set from the dashboard**, beside the interval picker, and through
  `PUT /healthie/{checkerName}/schedule` on the REST API. The scheduler judges the expression before
  anything is stored -- `IPulseScheduler.TryValidateSchedule`, defaulted to accept so an existing
  scheduler is unaffected -- because Cronos, Quartz and Temporal do not agree on cron dialects and
  the only answer worth having is from the implementation that will run it. A refusal carries that
  implementation's own reason and leaves the stored schedule alone; storing first and failing on the
  reschedule would leave a checker that no longer runs and a store that says it should.

  `IPulseChecker.SetScheduleAsync` and `IPulsesScheduler.SetScheduleAsync` are the API behind it. A
  schedule an interval can express exactly is stored as that interval, so only a genuinely custom
  period or a cron expression occupies `PulseCheckerState.Schedule`.

### Fixed

- **The dashboard ignored `PulseSchedule` everywhere it showed a cadence.** It read
  `PulseCheckerState.Interval` for the rate column, for the aggregate checks-per-minute, and for the
  interval picker -- and that field is documented as ignored once `Schedule` is set. So a checker on
  a cron expression advertised a rate it was not running at, was summed into the aggregate at that
  rate, and offered a picker whose every change stored a field nothing reads. The board now reads
  `EffectiveSchedule`, shows a cron expression as one, counts cron checkers separately rather than
  inventing a rate for them, and disables the picker while an expression is in force.
- **`SetIntervalAsync` did nothing to a checker that had a schedule.** The schedule overrides the
  interval, so choosing one left the checker at its old cadence with nothing to say so. It now clears
  the schedule, which is what choosing an interval means.
- **The dashboard's own page did not encode its title.** `MapHealthieUI` builds that one page as a
  string rather than through Razor, which encodes every interpolation for you, so a
  `HealthieUIOptions.DashboardTitle` built from anything the host did not write itself could close
  the title element and open a script one.
- **A dashboard component left its handler behind when it was disposed.** The service is scoped to a
  circuit, so it was assumed the circuit ending released everything; that holds only while the
  dashboard is mounted once per circuit, and a host that routes to it inside its own layout builds a
  new one every time the user navigates back. `IHealthieDashboardService.UnsubscribeFromStateChangesAsync`
  is the missing half, and the component calls it.
- **Two callers scheduling one checker at once could leave a timer nobody could stop.** Installing a
  schedule was "cancel the old one, then start the new one", and only the last one stored was
  reachable; the other kept triggering, could not be unscheduled, and held a linked
  `CancellationTokenSource` that was never disposed.
- **`HealthieMcpOptions.MaxHistoryPageSize` was documented and never read.** `get_check_history`
  clamped to a hard-coded 200 instead, so a host that lowered the option got no such thing.
- **The relational table-name guard admitted a name with a trailing newline.** In .NET `$` matches
  immediately before one, so a table name ending in one passed a check whose own error message says
  it does not. Nothing could be smuggled through it -- a lone trailing newline is whitespace to
  every engine here -- but the guard now ends at `\z` and means what it says.
- **The release workflow granted `contents: write` to every job in it.** Only the one job that
  creates the GitHub release needs it, and the top level now grants nothing but read, so a job added
  later starts with no write access rather than inheriting it.
- **A checker name from a REST route reached the log with its control characters intact.** The
  not-found branch logs a name precisely when it matches nothing, percent-encoded CR and LF arrive
  decoded, and a log sink writing plain text writes them as line breaks.

- A cron schedule whose next occurrence was more than about fifty days out **stopped the checker
  permanently and silently**. `Task.Delay` refuses a longer wait and throws, and that throw is not a
  cancellation, so the scheduler's loop ended with nothing logged. An annual certificate check
  reached it. Long waits are now taken in bounded steps.
- Quartz and the built-in scheduler read the same cron expression in **different timezones** --
  Quartz defaults to the machine's local zone, the built-in scheduler evaluates in UTC. Both are
  pinned to UTC now, matching what the dashboard renders.
- Quartz quietly accepted out-of-range cron fields: `99 99 * * *` produced a trigger firing every
  minute, for ever. Ranges are checked before Quartz sees them.
- Cron expressions were compared as typed, so `0 0 * * MON-FRI` and `0  0  *  *  mon-fri` looked
  like a change to the checker. They are normalized, as tags already were.

### Security

- CodeQL, OpenSSF Scorecard and dependency review run on every pull request, releases carry a
  CycloneDX SBOM, every GitHub Action is pinned to a commit SHA, and every workflow drops to
  deny-by-default permissions.
- Four high-severity advisories resolved: `SQLitePCLRaw.lib.e_sqlite3` (GHSA-2m69-gcr7-jv3q),
  `Newtonsoft.Json` reached through Hangfire (GHSA-5crp-9r3c-p9vr), and `System.Text.Json` in the
  console sample (CVE-2024-30105 and CVE-2024-43485). The solution reports no vulnerable packages.

## [3.1.4] - 2026-07-19

### Changed

- Each shipped package's README now links the live demo -- `healthie.compiletheory.com`, a read-only
  hosted instance of the dashboard -- so the link appears on the package's listing on nuget.org.

## [3.1.3] - 2026-07-18

### Changed

- The dashboard now scrolls within its own board rather than the page, so its scrollbar is themed to
  match the board -- a thin, rounded bar in the board's own line colour, on both the dark and light
  themes -- instead of the platform's wide light-grey default running down the side of a dark tool.
  The board owns a full-viewport (`100dvh`) scroll region, and a scroll that reaches its end no
  longer drags the page behind an embedded board.

## [3.1.2] - 2026-07-18

### Fixed

- The prerendered dashboard no longer risks dropping its own circuit on a board with much state.
  3.1.1 carried the states from prerender to the interactive render by persisting them into the
  page, which put the whole board -- every checker and all its history -- on the SignalR circuit.
  That payload grows with each checker, and past SignalR's default 32&#160;KB message limit the hub
  rejects it and the circuit never starts: the board freezes on the prerendered snapshot, styled but
  not live. The states now stay on the server between the two renders (Blazor Server holds them there
  already) and only a short-lived token travels to the browser and back, so the wire cost is constant
  whatever the size of the board. A token that no longer resolves falls back to a fresh read. No
  SignalR limit needs raising, so no extra memory or denial-of-service exposure comes with it.

## [3.1.1] - 2026-07-18

### Fixed

- The dashboard no longer flickers on load when it is prerendered. Hosted the usual
  way -- `<HealthieDashboard />` on an interactive-server page, which prerenders by
  default -- the server rendered the full board, then the circuit connected a moment
  later and the component started again from an empty state, read every checker afresh,
  and briefly replaced the board already on screen. In that gap a status icon, which the
  dashboard stylesheet sizes against its surroundings, painted for a frame before those
  rules applied and filled the board as one large ring. The states the prerender reads
  are now carried across to the interactive render through `PersistentComponentState`,
  so the first interactive render matches the prerendered one: nothing is replaced, no
  frame shows an unsized icon, and the redundant second read of every checker is gone.

## [3.1.0] - 2026-07-18

### Added

- `HealthieUIOptions.AllowMutations`, which decides whether the dashboard renders the
  controls that change a checker. It defaults to `true`, so an existing dashboard is
  unchanged. Setting it to `false` leaves a board that only reports: every state,
  sparkline, group, tag, and event stays, and nothing that would run, pause, reset,
  retime, or retag a checker is rendered -- which is what makes the dashboard safe to
  show to an audience wider than the people trusted to stop a production check. Nothing
  is lost to the reader, because the values behind the editors are already on the board:
  the interval is the row's rate, the threshold is the denominator in `FAILS`, and the
  group and tags are the chips under each name.

  It is one setting for the whole application and it is not authorization -- it decides
  what the board can do, never who is looking. It composes with `RequireAuthorization`
  on the endpoint, which decides the latter.

  This closes a gap against the project's own read-only-by-default principle, which
  `Healthie.NET.Mcp` already honoured through `HealthieMcpOptions.AllowMutations`.
  `Healthie.NET.Api` still exposes its six mutating endpoints ungated, and is left for
  its own change.

### Changed

- Package tags now lead with the terms people search for -- `watchdog`, `uptime`,
  `healthchecks`, `observability` -- rather than `pulse`, which is this library's own
  vocabulary. They are declared once in `Directory.Build.props` and appended to per
  project, which is also how `healthchecks` came to be missing from six of the eight:
  the list was written out by hand each time and drifted.

### Fixed

- The release workflow no longer pushes symbol packages twice. `dotnet nuget push`
  already uploads each `.snupkg` next to its `.nupkg`, so the separate step only
  re-sent what had just been sent, and survived the resulting eight `Conflict ...
  already exists` errors by carrying `continue-on-error`.

## [3.0.0] - 2026-07-15

### Added

- Groups and tags on a checker, each answering a different question. A checker belongs
  to at most one **group** (`PulseChecker.DefaultGroup`, `IPulseChecker.SetGroupAsync`),
  which is what the dashboard's grouped view sections by -- one group each is what makes
  that view a partition, where every checker appears exactly once and a group's tallies
  add up. It may carry any number of **tags** (`PulseChecker.DefaultTags`,
  `IPulseChecker.SetTagsAsync`), which describe it and filter the list, and are free to
  cut across groups. Both are declared in code as defaults and can be changed from the
  dashboard afterwards; both are stored in `PulseCheckerState`, so an edit outlives a
  restart and the defaults only ever seed a checker that has no stored state yet.
- Pinning a checker (`PulseChecker.SetPinnedAsync`), which sorts it above the rest.
  A pin is stored rather than held per-viewer: the checks worth watching are the same
  for everyone.
- The dashboard can lay the checkers out as rows or as cards, and can section them by
  group, with each section collapsible and reporting its own healthy/suspicious/failing
  tallies.
- A legend and about panel on the dashboard, behind the `?` in the header, explaining
  what the colours, the pulse strip, and the controls mean, and linking to the
  repository, the author, and the license. Every control also explains itself on hover.

- **`Healthie.NET.Mcp`**: a Model Context Protocol server, so an AI agent can read
  and act on service health. `AddHealthieMcp()` + `MapHealthieMcp()` serve it at
  `/healthie/mcp` over Streamable HTTP. Read-only by default; set
  `AllowMutations` to also expose `run_check` and `reset_checker`, and require
  authorization on the endpoint when you do. Tools: `get_health_states`,
  `get_unhealthy_checkers`, `get_checker`, `get_check_history` (paged).
- **`Healthie.NET.AI`**: optional diagnostics that explain what a checker's recent
  history shows. Provider-agnostic through `Microsoft.Extensions.AI`'s
  `IChatClient`, so the host chooses Anthropic, OpenAI, Azure OpenAI, or a local
  model, and this package depends on none of them. Includes a failure-rate anomaly
  comparison that is arithmetic rather than a model call.
- Probe endpoints for orchestrators: `MapHealthieLiveness()` reports that the
  process is up, and `MapHealthieReadiness()` reports 503 while an active checker
  is unhealthy. Liveness deliberately ignores checker state, so a failing
  dependency does not get a working process restarted.
- An Aspire host (`samples/Healthie.AppHost`) that starts the CosmosDB emulator and
  both samples together, and a `docker-compose.yml` with Dockerfiles for anyone
  without the Aspire tooling. Both are development-time only; nothing in `src/`
  depends on either.

- Monitoring of `IHealthCheck` implementations as pulse checkers.
  `AddHealthieForHealthChecks()` adopts every health check already registered with
  `AddHealthChecks()`, and `AddHealthieHealthCheck<T>(name)` adds a single one, so
  health checks written for `Microsoft.Extensions.Diagnostics.HealthChecks` gain
  scheduling, a failure threshold, history, and the dashboard without being
  rewritten. `Degraded` maps to `Suspicious`; note that with the default threshold
  of `0` a degraded check is reported as unhealthy on its first failure, so give it
  a threshold of at least `1` to preserve degraded semantics.
- Support for .NET 10. The shipped libraries now target `net8.0` and `net10.0`, and
  the test suite runs against both. .NET 9 is deliberately skipped: it leaves
  support on the same day as .NET 8.
- `PulseChecker.Name` is now `virtual`, so a checker that wraps something else can
  carry an identity of its own instead of its type name.

- `InMemoryStateProvider`, registered by default. `AddHealthie()` now works
  out of the box without configuring an external state provider such as
  `AddHealthieCosmosDb()`.
- Unit test project (`tests/Healthie.Tests.Unit`, xUnit v3), covering state
  provider semantics and dependency injection registration.
- Central package management via `Directory.Packages.props`.
- `IDisposable` on `PulseChecker` and `TimerPulseScheduler`, alongside the
  existing `IAsyncDisposable`.
- `CosmosDbStateProviderInitializer`, registered by `AddHealthieCosmosDb`, which
  creates the state container on startup if it is missing and fails with a clear
  error when an existing container uses a partition key path other than `/id`.
  This makes the previously unused `IStateProviderInitializer` hosted service do
  something.
- An `AddHealthieCosmosDb(client, databaseId, containerId, throughput)` overload,
  so callers no longer have to build the `Container` themselves. The existing
  `AddHealthieCosmosDb(container)` overload is unchanged.
- CosmosDB documents record the name of the state type they hold, and reading one
  as a different type now throws instead of returning a mismatched state. The type
  was already being written but never checked. The comparison ignores assembly
  version, so state stays readable across releases; documents written before this,
  and those written by releases up to 2.3.0 (which recorded the assembly-qualified
  name), are still readable.
- Interval validation on the API. Hosts that set
  `ApiBehaviorOptions.SuppressModelStateInvalidFilter` do their own model
  validation, so an undefined interval reached the endpoint and failed with a
  500; it is now rejected with a 400. Under the default configuration ASP.NET
  Core already rejected it during model binding.

### Changed

- Every time the dashboard shows is now UTC, and says so. It renders on the server, so
  the local time it used to print was the server's, shown to a viewer who may be nowhere
  near it -- a clock that was right only for the host. UTC reads the same for everyone.
- The dashboard is redesigned as a pulse monitor: an aggregate EKG trace, one row
  per checker with a per-run pulse strip, a side panel for the selected checker,
  and a live event log of state transitions. It stays a zero-dependency Blazor
  component library with no web fonts, so it runs air-gapped. Dark mode is now the
  default.
- `HealthieOptions.MaxHistoryLength` accepts up to 100 entries, up from 10, so the
  dashboard's pulse strip can show a longer window. The default is still 10, and
  out-of-range values are still clamped.
- Each package's NuGet listing now shows that package's own README. Every package
  packed the repository README, so all eight advertised the whole framework and
  linked to files that only exist in the repo. `Healthie.NET.Mcp` and
  `Healthie.NET.AI` have gained a README of their own.

- The samples run without any external dependency. The console sample uses the
  in-memory provider; the Web API and Blazor samples use CosmosDB only when
  `ConnectionStrings:CosmosDb` is configured and fall back to in-memory
  otherwise. Previously all three constructed a `CosmosClient` with an empty
  connection string and threw on startup.
- The API resolves a checker by name and returns 404 when it is absent, rather
  than catching an exception and matching on its message text.

### Removed

- `Newtonsoft.Json` is no longer a dependency of `Healthie.NET.Abstractions`,
  which now depends only on `Microsoft.Extensions.Hosting.Abstractions`. It was
  referenced solely to annotate two enums for the CosmosDB serializer. State
  written by earlier releases still reads back.
- The `System.Text.Json` reference in `Healthie.NET.CosmosDb`, which the framework
  supplies on every supported target.

### Fixed

- The dashboard raised `StateHasChanged` from whichever thread ran the check, which
  Blazor rejects, so every state change threw and was swallowed by the subscriber's error
  handling -- roughly one logged exception and stack trace per check, forever, in the
  host's own logs. The renders were only appearing because the once-a-second clock tick
  redrew the component and picked up the change on its way past, which meant the
  dashboard was quietly polling rather than being event-driven as documented. The work is
  now marshalled onto the renderer's dispatcher.
- The aggregate pulse trace jumped once per cycle at every window width but one. Its tile
  was measured in SVG user units while the scroll that loops it moved a fixed number of
  CSS pixels, and the two only agreed when the window happened to be exactly 1760px wide.
  The same mismatch squashed the trace horizontally on a narrow window.
- Icons sat a few pixels below the boxes they were given, because an `<svg>` is an inline
  element and was aligning to the text baseline.
- The page served by `MapHealthieUI()` left the browser's default body margin in place,
  which drew a pale frame around the dashboard.
- The dashboard fetched each checker's history separately even though a checker's
  state already carries it, costing one extra provider round-trip per checker on
  load and another on every state change. Against a remote provider this dominated
  load time; with 14 checkers on Azure CosmosDB the dashboard took ~3.5s to render
  and now takes ~0.4s.

- A check that failed because this library could not reach its own state store was
  recorded as a failed health check, reporting a healthy component as down. Only
  the monitored component's own failures are recorded now; a state store failure
  surfaces as an error. Cancelling a check no longer records a failure either.
- `AddHealthie()` threw at resolve time when no `IStateProvider` had been
  registered.
- Scheduler and state-provider registration is now order-independent
  (`TryAdd`), so `AddHealthieQuartz()` / `AddHealthieCosmosDb()` win over the
  built-in defaults regardless of call order relative to `AddHealthie()`.
- Scanning the same assembly twice during registration produced duplicate
  checkers, which surfaced as a duplicate-key failure on the states endpoint.
- Assembly scanning aborted host startup on `ReflectionTypeLoadException`;
  checkers that did load are now registered instead of failing startup
  outright.
- Disposing a service provider synchronously threw
  `InvalidOperationException`, because pulse checkers and the timer scheduler
  were only asynchronously disposable. Their disposal is synchronous work, so
  both now implement `IDisposable` as well.
- `StateChanged` compared states by reference for their history list, so it
  fired on every write to a persisted provider and could miss real history
  changes. `PulseCheckerState` now compares by value.
- The state passed as `OldState` on `StateChanged` shared its history list with
  the new state, so it already contained the entry the current run had just
  appended.
- `StartAsync` returned `true` when the checker was already active and `false`
  when it started it, the opposite of `StopAsync` and of the documented
  contract. Both now return `true` only when they changed the state.
- `GetHistoryAsync` returned the stored history list itself, letting callers
  mutate persisted state.
- The dashboard's dark mode toggle could not be enabled: `EnableDarkModeToggle`
  was read-only and always `false`, so the documented
  `options.EnableDarkModeToggle = true` did not compile.
- A state lock that timed out was released anyway, corrupting the semaphore for
  later callers. Timing out now throws instead.
- Project packaging was selected by testing whether a project's path contained
  `src`, which also matched samples and tests when the repository was cloned
  under a path containing that substring.

## [2.3.0] - 2026-02-24

The first release tagged in this repository, published to NuGet as the
`Healthie.NET.*` package set. It carries the async-only architecture, the
Blazor dashboard, and the CosmosDB and Quartz.NET providers.

### Added

- Centralized build configuration (`Directory.Build.props`) covering shared
  package metadata, SourceLink, and symbol packages.
- Automated CI and tag-driven NuGet publishing via GitHub Actions.

### Changed

- Dashboard UI improvements and additional sample pulse checkers.

[Unreleased]: https://github.com/ivanvyd/Healthie.NET/compare/v4.1.2...HEAD
[4.1.2]: https://github.com/ivanvyd/Healthie.NET/compare/v4.1.1...v4.1.2
[4.1.1]: https://github.com/ivanvyd/Healthie.NET/compare/v4.1.0...v4.1.1
[4.1.0]: https://github.com/ivanvyd/Healthie.NET/compare/v4.0.0...v4.1.0
[4.0.0]: https://github.com/ivanvyd/Healthie.NET/compare/v3.1.4...v4.0.0
[3.0.0]: https://github.com/ivanvyd/Healthie.NET/compare/v2.3.0...v3.0.0
[2.3.0]: https://github.com/ivanvyd/Healthie.NET/releases/tag/v2.3.0
