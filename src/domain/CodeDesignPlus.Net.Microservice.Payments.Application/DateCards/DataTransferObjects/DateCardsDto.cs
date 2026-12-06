namespace CodeDesignPlus.Net.Microservice.Payments.Application.DateCards.DataTransferObjects;

/// <summary>
/// A month a card can expire in.
/// </summary>
public class DateCardsDto : IDtoBase
{
    /// <summary>
    /// An identifier for the entry, new on every request; use it only as a key of the list.
    /// </summary>
    /// <example>0e7b9f4c-2a1d-4c3e-8b5f-6d9a1c2e3f40</example>
    public required Guid Id { get; set; }

    /// <summary>
    /// The month, with two digits.
    /// </summary>
    /// <example>07</example>
    public required string Month { get; set; }

    /// <summary>
    /// The year, with four digits.
    /// </summary>
    /// <example>2027</example>
    public required string Year { get; set; }
}
