![Healthie.NET - Trust your uptime](https://raw.githubusercontent.com/ivanvyd/Healthie.NET/main/healthie.net.banner.png)

# Healthie.NET.Checkers

[![NuGet](https://img.shields.io/nuget/v/Healthie.NET.Checkers.svg)](https://www.nuget.org/packages/Healthie.NET.Checkers)

**▶ [Live demo — board.healthie-dotnet.dev](https://board.healthie-dotnet.dev)** — a read-only Healthie.NET dashboard watching real status pages (Anthropic, OpenAI, GitHub, Cloudflare, and more), built from these packages. Full documentation at **[healthie-dotnet.dev](https://healthie-dotnet.dev)**.

Ready-made pulse checkers for the things nearly every application ends up watching, so there is no checker code to write.

## Installation

```shell
dotnet add package Healthie.NET.Checkers
```

## Usage

```csharp
using Healthie.Abstractions.Scheduling;
using Healthie.Checkers;

builder.Services
    .AddHealthie(typeof(Program).Assembly)
    .AddHealthieHttpChecker("payments-api", new Uri("https://payments.internal/health"),
        PulseSchedule.Every(TimeSpan.FromSeconds(30)))
    .AddHealthieTcpChecker("postgres", "db.internal", 5432,
        PulseSchedule.Every(TimeSpan.FromMinutes(1)))
    .AddHealthieCertificateChecker("public-tls", "example.com",
        PulseSchedule.Cron("0 3 * * *"), warnWithin: TimeSpan.FromDays(30))
    .AddHealthieDnsChecker("apex-dns", "example.com",
        PulseSchedule.Every(TimeSpan.FromMinutes(5)))
    .AddHealthieDiskSpaceChecker("data-volume", "/data",
        PulseSchedule.Cron("*/15 * * * *"));
```

Each call takes a **name**. The same type is usually registered several times — three endpoints, two drives — and the name is what separates them in storage, in the REST API and on the dashboard.

Unlike checkers you write yourself, these are not found by assembly scanning: each has to be told what to watch.

## The checkers

| Call | Watches | Healthy when |
|---|---|---|
| `AddHealthieHttpChecker` | An HTTP endpoint | The status passes your predicate (any 2xx by default) |
| `AddHealthieTcpChecker` | A TCP port | The port accepts a connection within the timeout |
| `AddHealthieCertificateChecker` | TLS certificate expiry | More than `warnWithin` left |
| `AddHealthieDnsChecker` | Name resolution | The name resolves to at least one address |
| `AddHealthieDiskSpaceChecker` | Free disk space | Above the warning threshold |

## Two of them use all three states

Certificate expiry and disk space are gradual and knowable in advance, so both report **suspicious** before they report unhealthy — a certificate inside its warning window, a drive below the warning threshold but above the critical one. That warning is the useful signal; by the time either is unhealthy it is already an outage.

The others are binary and only ever report healthy or unhealthy. Give them an `unhealthyThreshold` if you want a blip to read as suspicious rather than an outage.

## HTTP client configuration

The HTTP checker resolves its client from `IHttpClientFactory` under the name `HttpPulseChecker.HttpClientName`. Configure its timeout, handler or retry policy by naming it in your own registration:

```csharp
builder.Services.AddHttpClient(HttpPulseChecker.HttpClientName, client =>
{
    client.Timeout = TimeSpan.FromSeconds(5);
});
```

The request reads headers only — a health endpoint that returns a body is common, and downloading it to discard it is work this check does not need to do.

## Named HTTP assertions

A reporting endpoint can return 200 while its replica is behind. Use the separate opt-in checker to inspect one public numeric metric and keep the readings with each execution:

```csharp
builder.Services.AddHealthieHttpAssertions(
    "Reporting API",
    new Uri("https://reporting.internal/health"),
    PulseSchedule.Every(TimeSpan.FromMinutes(1)),
    new HttpAssertions
    {
        MaximumResponseTime = TimeSpan.FromMilliseconds(400),
        Metric = new JsonMetric("Data freshness", "replicationLagSeconds", 30, "s"),
    });
```

For `{"replicationLagSeconds":94}`, the status can pass while **Data freshness** fails: expected ≤ 30 s, observed 94 s. This measures lag, not its cause.

- The status must match `ExpectedStatus` (default: 200). The optional time limit is **exclusive** and measures time to headers, including retries. The metric limit is **inclusive**. An unavailable reading does not pass.
- The body is read only for the expected status and only when a metric is configured. Use one case-sensitive, top-level property in a UTF-8 JSON object, with a plain JSON number (up to 28 digits, no exponent). Missing, duplicate, nonnumeric, invalid or oversized readings fail closed. The maximum depth is 16; `MaximumBodyBytes` defaults to 16 KiB and cannot exceed 64 KiB.
- Use a trusted, absolute HTTP(S) URL without credentials, query or fragment. Configure authentication and timeout on the dedicated `HttpAssertionPulseChecker.HttpClientName` client. A finite timeout covers the body too; the fallback for an infinite timeout is 100 seconds. The standard handler disables redirects and cookies. Custom handlers must enforce their own policy. The named client is shared by all assertion targets: do not put credentials in `DefaultRequestHeaders`. In a handler, send credentials only when the request URI matches the intended scheme, host and port.
- Only select non-sensitive numbers, labels and units. Treat these as public: the checker records them, not the body, headers, URL or error text. Other services, including custom HTTP handlers, may have their own logging.
- Read `state.LastResult?.Evidence?.Assertions` or `entry.Evidence?.Assertions` on retained history. `evidence.FindLastPass(state.History, entry.ExecutedAt)` returns only a strictly earlier passing execution with the same ordered rules and source. Increment `Revision` when external routing or evaluator behavior changes. No comparable run means no baseline.
- Replace `IHttpAssertionEvaluator` with a singleton for custom rules. It receives numeric observations only. Existing `IStateProvider` implementations still own persistence, history and retention. Any custom checker can set `PulseCheckerResult.Evidence` with a `PulseEvidence` containing one to eight `PulseAssertion` values. Existing checkers need no changes.
