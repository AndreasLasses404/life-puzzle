using System.ComponentModel.DataAnnotations;

namespace LifePuzzle.Contracts.Common;

/// <summary>
/// A money amount that fits the database column (numeric(18,2)): at most two decimals and at most
/// <see cref="MaxValue"/>. Non-negative by default; set <see cref="AllowZero"/> to false to require a positive amount.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class MoneyAttribute : ValidationAttribute
{
    public const decimal MaxValue = 9_999_999_999_999_999.99m;

    public bool AllowZero { get; init; } = true;

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is not decimal amount)
        {
            return ValidationResult.Success;
        }

        var minimumOk = AllowZero ? amount >= 0 : amount > 0;
        if (minimumOk && amount <= MaxValue && decimal.Round(amount, 2) == amount)
        {
            return ValidationResult.Success;
        }

        var lowerBound = AllowZero ? "between 0" : "greater than 0 and at most";
        return new ValidationResult(
            $"{validationContext.DisplayName} must be {lowerBound} {(AllowZero ? "and " : string.Empty)}{MaxValue} with at most two decimals.",
            [validationContext.MemberName ?? validationContext.DisplayName]);
    }
}
