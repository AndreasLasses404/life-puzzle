using System.ComponentModel.DataAnnotations;

namespace LifePuzzle.Contracts.Common;

/// <summary>
/// A pantry quantity that fits the database column (numeric(12,3)): at most three decimals and at most
/// <see cref="MaxValue"/> in size. Non-negative by default; set <see cref="IsDelta"/> for a non-zero change
/// that may be negative.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class QuantityAttribute : ValidationAttribute
{
    public const decimal MaxValue = 999_999_999.999m;

    public bool IsDelta { get; init; }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is not decimal quantity)
        {
            return ValidationResult.Success;
        }

        var rangeOk = IsDelta
            ? quantity != 0 && Math.Abs(quantity) <= MaxValue
            : quantity >= 0 && quantity <= MaxValue;
        if (rangeOk && decimal.Round(quantity, 3) == quantity)
        {
            return ValidationResult.Success;
        }

        var range = IsDelta ? $"non-zero and between -{MaxValue} and {MaxValue}" : $"between 0 and {MaxValue}";
        return new ValidationResult(
            $"{validationContext.DisplayName} must be {range} with at most three decimals.",
            [validationContext.MemberName ?? validationContext.DisplayName]);
    }
}
