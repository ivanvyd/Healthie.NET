using Healthie.Abstractions.Enums;

namespace Healthie.Abstractions.Models;

/// <summary>
/// The ordered observations for a single execution. Kept inside the checker state so that stale
/// writes, disabled history, provider selection and retention work exactly as for any other result.
/// </summary>
public sealed class PulseEvidence : IEquatable<PulseEvidence>
{
    /// <summary>
    /// Creates evidence for one to eight assertions. Change the opaque, non-sensitive rule ID if
    /// what is measured changes, even if the display labels and limits stay the same.
    /// </summary>
    public PulseEvidence(string ruleId, IReadOnlyList<PulseAssertion> assertions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ruleId);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(ruleId.Length, 128, nameof(ruleId));
        ArgumentNullException.ThrowIfNull(assertions);
        if (assertions.Count is < 1 or > 8 || assertions.Any(a => a is null))
        {
            throw new ArgumentException("Supply between one and eight assertions.", nameof(assertions));
        }

        RuleId = ruleId;
        Assertions = Array.AsReadOnly(assertions.ToArray());
    }

    /// <summary>Identifies the measurement source and rule revision, not the execution.</summary>
    public string RuleId { get; }

    /// <summary>The observations, in rule order.</summary>
    public IReadOnlyList<PulseAssertion> Assertions { get; }

    /// <summary>True only for the same source and the same ordered rules, excluding the readings.</summary>
    public bool HasSameRules(PulseEvidence? other)
    {
        if (other is null || RuleId != other.RuleId || Assertions.Count != other.Assertions.Count)
        {
            return false;
        }

        for (var i = 0; i < Assertions.Count; i++)
        {
            var a = Assertions[i];
            var b = other.Assertions[i];
            if (a.Name != b.Name || a.Comparison != b.Comparison || a.Unit != b.Unit || a.Limit != b.Limit)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Finds the latest strictly earlier, fully passing execution in this checker's retained history.
    /// Returns null rather than inferring a baseline from status alone or a different rule.
    /// </summary>
    public PulseCheckerHistoryEntry? FindLastPass(IEnumerable<PulseCheckerHistoryEntry> history, DateTime executedAt)
    {
        ArgumentNullException.ThrowIfNull(history);
        PulseCheckerHistoryEntry? last = null;
        foreach (var entry in history)
        {
            if (entry.ExecutedAt < executedAt && (last is null || entry.ExecutedAt > last.ExecutedAt)
                && entry.Health == PulseCheckerHealth.Healthy && entry.Evidence is { } evidence
                && HasSameRules(evidence) && evidence.Assertions.All(assertion => assertion.Passed == true))
            {
                last = entry;
            }
        }

        return last;
    }

    /// <inheritdoc />
    public bool Equals(PulseEvidence? other) =>
        other is not null && RuleId == other.RuleId && Assertions.SequenceEqual(other.Assertions);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is PulseEvidence other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(RuleId);
        foreach (var assertion in Assertions)
        {
            hash.Add(assertion);
        }

        return hash.ToHashCode();
    }
}
