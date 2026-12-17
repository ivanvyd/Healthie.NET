using System.Globalization;
using System.Text.Json.Serialization;

namespace Healthie.Abstractions.Models;

/// <summary>The numeric comparison made by an assertion.</summary>
public enum PulseComparison
{
    /// <summary>Match the limit exactly.</summary>
    Equal,

    /// <summary>Exclude the limit.</summary>
    LessThan,

    /// <summary>Include the limit.</summary>
    AtMost,
}

/// <summary>
/// One numeric measurement against a named rule. Use only public, non-sensitive labels and values.
/// A missing reading is not zero, and cannot prove the assertion passed.
/// </summary>
public sealed record PulseAssertion
{
    /// <summary>Creates a bounded, immutable observation.</summary>
    public PulseAssertion(string name, PulseComparison comparison, decimal limit, string unit, decimal? value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(unit);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, 64, nameof(name));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(unit.Length, 12, nameof(unit));
        if (name.Any(char.IsControl) || unit.Any(char.IsControl) || !Enum.IsDefined(comparison))
        {
            throw new ArgumentException("Invalid assertion label, unit or comparison.");
        }

        Name = name;
        Comparison = comparison;
        Limit = limit;
        Unit = unit;
        Value = value;
    }

    /// <summary>Public display label.</summary>
    public string Name { get; }

    /// <summary>Comparison used by the rule.</summary>
    public PulseComparison Comparison { get; }

    /// <summary>Configured limit.</summary>
    public decimal Limit { get; }

    /// <summary>Display unit, or an empty string for a unitless number.</summary>
    public string Unit { get; }

    /// <summary>Observed reading, or null if unavailable.</summary>
    public decimal? Value { get; }

    /// <summary>Whether the reading satisfied the rule. Null means no measurement was available.</summary>
    [JsonIgnore]
    public bool? Passed => Value is null ? null : Comparison switch
    {
        PulseComparison.Equal => Value == Limit,
        PulseComparison.LessThan => Value < Limit,
        _ => Value <= Limit,
    };

    /// <summary>The condition in display form, including the unit.</summary>
    [JsonIgnore]
    public string Expected => Comparison switch
    {
        PulseComparison.Equal => Format(Limit),
        PulseComparison.LessThan => "< " + Format(Limit),
        _ => "≤ " + Format(Limit),
    };

    /// <summary>The reading in display form, or "Unavailable" if it could not be measured.</summary>
    [JsonIgnore]
    public string Observed => Value is decimal reading ? Format(reading) : "Unavailable";

    private string Format(decimal value) =>
        value.ToString("G29", CultureInfo.InvariantCulture) + (Unit.Length == 0 ? "" : " " + Unit);
}
