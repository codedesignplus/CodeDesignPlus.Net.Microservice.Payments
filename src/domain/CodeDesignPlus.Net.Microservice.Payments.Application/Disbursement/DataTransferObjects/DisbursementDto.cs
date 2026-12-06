using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Disbursement.DataTransferObjects;

/// <summary>
/// A disbursement: the money of a payment paid out to a beneficiary. Amounts are in minor units of <see cref="Currency"/> (cents: <c>11900000</c> is 119,000.00 COP).
/// </summary>
public class DisbursementDto : IDtoBase
{
    /// <summary>
    /// The identifier of the disbursement.
    /// </summary>
    /// <example>4b6e8a0c-2d4f-4e6a-9c1b-3d5f7a9b1c2d</example>
    public required Guid Id { get; set; }

    /// <summary>
    /// The identifier of the payment the money comes from.
    /// </summary>
    /// <example>e3b0c442-98fc-4c14-9afb-f4c8996fb924</example>
    public Guid PaymentId { get; set; }

    /// <summary>
    /// The identifier of the beneficiary that receives it.
    /// </summary>
    /// <example>7c9e6679-7425-40de-944b-e07fc1f90ae7</example>
    public Guid BeneficiaryId { get; set; }

    /// <summary>
    /// The identifier of the user the beneficiary belongs to.
    /// </summary>
    /// <example>3f2504e0-4f89-41d3-9a0c-0305e82c3301</example>
    public Guid BeneficiaryUserId { get; set; }

    /// <summary>
    /// The amount of the payment, in minor units.
    /// </summary>
    /// <example>11900000</example>
    public long TotalAmount { get; set; }

    /// <summary>
    /// The commission the platform keeps, in minor units.
    /// </summary>
    /// <example>297500</example>
    public long CommissionAmount { get; set; }

    /// <summary>
    /// The amount paid out to the beneficiary, in minor units: the total less the commission.
    /// </summary>
    /// <example>11602500</example>
    public long DisbursedAmount { get; set; }

    /// <summary>
    /// The currency of the amounts, as an ISO 4217 code.
    /// </summary>
    /// <example>COP</example>
    public string Currency { get; set; } = null!;

    /// <summary>
    /// Where the disbursement stands.
    /// </summary>
    public DisbursementStatus Status { get; set; }

    /// <summary>
    /// When the provider processed it. <c>null</c> until then.
    /// </summary>
    public Instant? ProcessedAt { get; set; }

    /// <summary>
    /// The reference of the transfer at the provider. May be <c>null</c>.
    /// </summary>
    /// <example>TRF-20270715-000184</example>
    public string? ProviderReference { get; set; }

    /// <summary>
    /// Why it failed. <c>null</c> unless it failed.
    /// </summary>
    /// <example>The destination account is closed.</example>
    public string? FailureReason { get; set; }

    /// <summary>
    /// The tenant the disbursement belongs to.
    /// </summary>
    /// <example>a1b2c3d4-e5f6-4a7b-8c9d-0e1f2a3b4c5d</example>
    public Guid Tenant { get; set; }
}
