using System.ComponentModel.DataAnnotations;

namespace LifePuzzle.Contracts.Pantry;

/// <summary>The request-level form of the domain rule "frozenOn only for Freezer items", so a violation is a 400.</summary>
internal static class FrozenOnRule
{
    public static IEnumerable<ValidationResult> Validate(string? storagePlace, DateOnly? frozenOn)
    {
        if (frozenOn is not null && storagePlace != "Freezer")
        {
            yield return new ValidationResult(
                "FrozenOn can only be set when StoragePlace is \"Freezer\".",
                [nameof(CreatePantryItemRequest.FrozenOn)]);
        }
    }
}
