using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.DataTransferObjects;

/// <summary>
/// A beneficiary: the bank account the money collected for a user is paid out to.
/// </summary>
public class BeneficiaryDto : IDtoBase
{
    /// <summary>
    /// The identifier of the beneficiary.
    /// </summary>
    /// <example>7c9e6679-7425-40de-944b-e07fc1f90ae7</example>
    public required Guid Id { get; set; }

    /// <summary>
    /// The identifier of the user the account belongs to.
    /// </summary>
    /// <example>3f2504e0-4f89-41d3-9a0c-0305e82c3301</example>
    public Guid? UserId { get; set; }

    /// <summary>
    /// The clearing code of the bank in the catalog of banks of the country (in Colombia, the ACH code).
    /// </summary>
    /// <example>1007</example>
    public string BankCode { get; set; } = null!;

    /// <summary>
    /// The name of the bank.
    /// </summary>
    /// <example>Bancolombia</example>
    public string BankName { get; set; } = null!;

    /// <summary>
    /// Whether the account is a savings or a checking account.
    /// </summary>
    public AccountType AccountType { get; set; }

    /// <summary>
    /// The last four characters of the account number behind a mask; the number itself is sealed and never answered.
    /// </summary>
    public string AccountNumberHint { get; set; } = null!;

    /// <summary>
    /// The type of identity document of the account holder.
    /// </summary>
    /// <example>CC</example>
    public string DocumentType { get; set; } = null!;

    /// <summary>
    /// The number of the identity document of the account holder.
    /// </summary>
    /// <example>1020304050</example>
    public string DocumentNumber { get; set; } = null!;

    /// <summary>
    /// The name of the account holder.
    /// </summary>
    /// <example>María Fernanda Gómez Rojas</example>
    public string HolderName { get; set; } = null!;

    /// <summary>
    /// Whether the holder is a company and not a natural person.
    /// </summary>
    public bool IsLegalEntity { get; set; }

    /// <summary>
    /// Whether it is one of the organization's own accounts, where the balance of the collection account can be sent.
    /// </summary>
    /// <example>false</example>
    public bool IsOwnAccount { get; set; }

    /// <summary>
    /// Where the gateway notifies the holder; optional.
    /// </summary>
    public string? Email { get; set; }

    /// <summary>
    /// The gateway the tenant pays third parties through, when it can pay this beneficiary (<see cref="PayableByGateway"/>);
    /// null otherwise. Kept for the screens published before <see cref="PayableByGateway"/> (pendings/809).
    /// </summary>
    /// <example>Wompi</example>
    public string? Provider { get; set; }

    /// <summary>
    /// Whether the tenant has payments to third parties connected, the beneficiary is active and the gateway pays to its
    /// bank. When false, its payments are registered by hand.
    /// </summary>
    /// <example>true</example>
    public bool PayableByGateway { get; set; }

    /// <summary>
    /// The country of the account, as an ISO 3166-1 alpha-2 code.
    /// </summary>
    /// <example>CO</example>
    public string Country { get; set; } = null!;

    /// <summary>
    /// The currency of the account, as an ISO 4217 code.
    /// </summary>
    /// <example>COP</example>
    public string Currency { get; set; } = null!;

    /// <summary>
    /// The SWIFT/BIC code of the bank. May be <c>null</c>.
    /// </summary>
    /// <example>COLOCOBM</example>
    public string? SwiftBic { get; set; }

    /// <summary>
    /// The IBAN of the account, where the country uses it. May be <c>null</c>.
    /// </summary>
    /// <example>ES9121000418450200051332</example>
    public string? Iban { get; set; }

    /// <summary>
    /// The routing number of the bank, where the country uses it. May be <c>null</c>.
    /// </summary>
    /// <example>021000021</example>
    public string? RoutingNumber { get; set; }

    /// <summary>
    /// Whether the account was verified.
    /// </summary>
    /// <example>false</example>
    public bool IsVerified { get; set; }

    /// <summary>
    /// Whether the beneficiary is active.
    /// </summary>
    /// <example>true</example>
    public bool IsActive { get; set; }

    /// <summary>
    /// The tenant the beneficiary belongs to.
    /// </summary>
    /// <example>a1b2c3d4-e5f6-4a7b-8c9d-0e1f2a3b4c5d</example>
    public Guid Tenant { get; set; }
}
