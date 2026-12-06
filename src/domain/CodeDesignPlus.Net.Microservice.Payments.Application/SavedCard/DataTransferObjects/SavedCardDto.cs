namespace CodeDesignPlus.Net.Microservice.Payments.Application.SavedCard.DataTransferObjects;

/// <summary>
/// A card the user keeps to pay faster. It carries no token, full number or security code.
/// </summary>
public class SavedCardDto : IDtoBase
{
    /// <summary>
    /// The identifier of the card.
    /// </summary>
    /// <example>b5e8c2a1-6d4f-4a3b-9e7c-1f0a2b3c4d5e</example>
    public required Guid Id { get; set; }

    /// <summary>
    /// The card number with the middle digits hidden.
    /// </summary>
    /// <example>453271******8823</example>
    public string MaskedNumber { get; set; } = null!;

    /// <summary>
    /// The card brand.
    /// </summary>
    /// <example>VISA</example>
    public string Franchise { get; set; } = null!;

    /// <summary>
    /// The name printed on the card.
    /// </summary>
    /// <example>MARIA F GOMEZ</example>
    public string CardHolderName { get; set; } = null!;

    /// <summary>
    /// The expiration date of the card, as <c>yyyy/MM</c>.
    /// </summary>
    /// <example>2029/08</example>
    public string ExpirationDate { get; set; } = null!;

    /// <summary>
    /// The last four digits of the card.
    /// </summary>
    /// <example>8823</example>
    public string Last4Digits { get; set; } = null!;

    /// <summary>
    /// Whether it is the card the user pays with by default.
    /// </summary>
    /// <example>true</example>
    public bool IsDefault { get; set; }

    /// <summary>
    /// Whether the card can be used.
    /// </summary>
    /// <example>true</example>
    public bool IsActive { get; set; }
}
