namespace CodeDesignPlus.Net.Microservice.Payments.Application.Banks.DataTransferObjects;

/// <summary>
/// A bank of the catalog of a country (pendings/809).
/// </summary>
public class BankDto
{
    /// <summary>
    /// The identifier of the bank.
    /// </summary>
    /// <example>5d1c2b3a-4e6f-4a7b-8c9d-0e1f2a3b4c5d</example>
    public Guid Id { get; set; }

    /// <summary>
    /// The country of the bank, as an ISO 3166-1 alpha-2 code.
    /// </summary>
    /// <example>CO</example>
    public string Country { get; set; } = null!;

    /// <summary>
    /// The clearing code of the bank in its country (in Colombia, the ACH code): what <c>BankCode</c> of a beneficiary takes.
    /// </summary>
    /// <example>1007</example>
    public string Code { get; set; } = null!;

    /// <summary>
    /// The name people read.
    /// </summary>
    /// <example>Bancolombia</example>
    public string Name { get; set; } = null!;

    /// <summary>
    /// The legal id of the bank in its country (in Colombia, the NIT without its check digit), when it is known.
    /// </summary>
    /// <example>890903938</example>
    public string? LegalId { get; set; }

    /// <summary>
    /// Whether it is an electronic deposit or a wallet (Nequi, Daviplata) and not a bank account.
    /// </summary>
    /// <example>false</example>
    public bool IsElectronicDeposit { get; set; }

    /// <summary>
    /// Whether it is offered in the forms. An inactive bank keeps the accounts already registered at it.
    /// </summary>
    /// <example>true</example>
    public bool IsActive { get; set; }

    /// <summary>
    /// When it was added.
    /// </summary>
    public Instant CreatedAt { get; set; }

    /// <summary>
    /// When it last changed.
    /// </summary>
    public Instant? UpdatedAt { get; set; }

    /// <summary>
    /// The view of a bank.
    /// </summary>
    /// <param name="bank">The bank.</param>
    /// <returns>The view.</returns>
    public static BankDto From(BanksAggregate bank) => new()
    {
        Id = bank.Id,
        Country = bank.Country,
        Code = bank.Code,
        Name = bank.Name,
        LegalId = bank.LegalId,
        IsElectronicDeposit = bank.IsElectronicDeposit,
        IsActive = bank.IsActive,
        CreatedAt = bank.CreatedAt,
        UpdatedAt = bank.UpdatedAt
    };
}
