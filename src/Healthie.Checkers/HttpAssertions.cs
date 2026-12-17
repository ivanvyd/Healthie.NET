using Healthie.Abstractions.Models;
using System.Net;

namespace Healthie.Checkers;

/// <summary>
/// A single public metric explicitly allowed out of a response. Only a top-level numeric property
/// is supported. Choose a non-sensitive property, value, unit and display name.
/// </summary>
/// <param name="Name">The public name of this assertion.</param>
/// <param name="PropertyName">The exact case-sensitive JSON property, not a path expression.</param>
/// <param name="Maximum">The inclusive upper limit, in the same unit as the response.</param>
/// <param name="Unit">A short label such as "s". No unit conversion takes place.</param>
public sealed record JsonMetric(string Name, string PropertyName, decimal Maximum, string Unit = "");

/// <summary>Named HTTP assertions. By default checks for status 200 without reading the body.</summary>
public sealed record HttpAssertions
{
    /// <summary>The exact status required.</summary>
    public HttpStatusCode ExpectedStatus { get; init; } = HttpStatusCode.OK;

    /// <summary>Optional exclusive limit on elapsed time to response headers, including any retries.</summary>
    public TimeSpan? MaximumResponseTime { get; init; }

    /// <summary>Optional, single allowlisted JSON metric. Never include secrets or personal data.</summary>
    public JsonMetric? Metric { get; init; }

    /// <summary>Maximum accepted JSON payload in bytes. Defaults to 16 KiB; hard limit 64 KiB.</summary>
    public int MaximumBodyBytes { get; init; } = 16 * 1024;

    /// <summary>
    /// Increment when an external change (e.g. routing or custom evaluator behavior) changes
    /// the meaning of a reading. An earlier revision cannot provide a comparison.
    /// </summary>
    public uint Revision { get; init; }

    internal void Validate()
    {
        if ((int)ExpectedStatus is < 100 or > 599)
        {
            throw new ArgumentOutOfRangeException(nameof(ExpectedStatus));
        }

        if (MaximumResponseTime <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(MaximumResponseTime));
        }

        if (MaximumBodyBytes is < 1 or > 64 * 1024)
        {
            throw new ArgumentOutOfRangeException(nameof(MaximumBodyBytes));
        }

        if (Metric is { } metric)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(metric.PropertyName);
            if (metric.PropertyName.Length > 128 || metric.PropertyName.Any(char.IsControl))
            {
                throw new ArgumentException("Invalid JSON property name.", nameof(Metric));
            }

            // Validate the display fields before making any request.
            _ = new PulseAssertion(metric.Name, PulseComparison.AtMost, metric.Maximum, metric.Unit, null);
        }
    }
}

/// <summary>Only these numbers reach the evaluator. No response object, body or credentials.</summary>
public readonly record struct HttpObservation(int? Status, decimal? ResponseMilliseconds, decimal? Metric);

/// <summary>
/// Optional, replaceable singleton. Produce the same ordered set of rules for every execution,
/// including unavailable readings. Return only non-sensitive observations.
/// </summary>
public interface IHttpAssertionEvaluator
{
    /// <summary>Constructs the named assertions to evaluate against these measurements.</summary>
    IReadOnlyList<PulseAssertion> Evaluate(HttpAssertions rules, HttpObservation observation);
}

/// <summary>The default status, response time and numeric JSON rules.</summary>
public sealed class HttpAssertionEvaluator : IHttpAssertionEvaluator
{
    /// <inheritdoc />
    public IReadOnlyList<PulseAssertion> Evaluate(HttpAssertions rules, HttpObservation observation)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var assertions = new List<PulseAssertion>(3)
        {
            new("HTTP status", PulseComparison.Equal, (int)rules.ExpectedStatus, "", observation.Status),
        };
        if (rules.MaximumResponseTime is { } limit)
        {
            assertions.Add(new PulseAssertion("Response time", PulseComparison.LessThan,
                limit.Ticks / (decimal)TimeSpan.TicksPerMillisecond, "ms", observation.ResponseMilliseconds));
        }

        if (rules.Metric is { } metric)
        {
            assertions.Add(new PulseAssertion(metric.Name, PulseComparison.AtMost, metric.Maximum,
                metric.Unit, observation.Metric));
        }

        return assertions;
    }
}
