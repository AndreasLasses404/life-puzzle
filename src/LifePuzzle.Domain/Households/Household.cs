using LifePuzzle.Domain.Common;
using LifePuzzle.Domain.Exceptions;

namespace LifePuzzle.Domain.Households;

public sealed class Household : AuditableEntity
{
    public const int MaxNameLength = 200;
    public const int CurrencyLength = 3;
    public const string DefaultCurrency = "SEK";

    public string Name { get; private set; }

    /// <summary>The ISO 4217 code amounts are shown in (three uppercase letters). Display only: nothing is converted.</summary>
    public string Currency { get; private set; }

    private Household(Guid id, string name, string currency)
        : base(id)
    {
        Name = name;
        Currency = currency;
    }

    // EF Core materialization.
    private Household()
    {
        Name = string.Empty;
        Currency = DefaultCurrency;
    }

    public static Household Create(string name, string? currency = null) =>
        new(Guid.NewGuid(), Guard.RequiredText(name, MaxNameLength, "Household name"), ValidateCurrency(currency ?? DefaultCurrency));

    public void Rename(string name) =>
        Name = Guard.RequiredText(name, MaxNameLength, "Household name");

    public void ChangeCurrency(string currency) =>
        Currency = ValidateCurrency(currency);

    // Format only (A-Z, exactly three); there is no list of real currencies.
    private static string ValidateCurrency(string currency)
    {
        if (currency is not { Length: CurrencyLength } || !currency.All(c => c is >= 'A' and <= 'Z'))
        {
            throw new DomainException("Currency must be a three-letter uppercase ISO 4217 code.");
        }

        return currency;
    }
}
