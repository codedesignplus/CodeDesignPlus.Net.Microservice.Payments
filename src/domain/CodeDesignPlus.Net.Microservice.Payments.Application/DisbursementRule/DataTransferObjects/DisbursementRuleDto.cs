using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.DisbursementRule.DataTransferObjects;

/// <summary>
/// A disbursement rule: the commission the platform keeps when it pays the money of a payment out to a beneficiary.
/// </summary>
public class DisbursementRuleDto : IDtoBase
{
    /// <summary>
    /// The identifier of the rule.
    /// </summary>
    /// <example>9b2d6c1e-8f3a-4e57-b6d0-2a4c8e1f7b93</example>
    public required Guid Id { get; set; }

    /// <summary>
    /// Whether the commission is a fixed amount or a percentage.
    /// </summary>
    public CommissionType CommissionType { get; set; }

    /// <summary>
    /// The fixed commission, in minor units of <see cref="Currency"/> (<c>350000</c> is 3,500.00 COP). <c>null</c> when the commission is a percentage.
    /// </summary>
    /// <example>350000</example>
    public long? FixedCommission { get; set; }

    /// <summary>
    /// The currency of the fixed commission, as an ISO 4217 code. <c>null</c> when the commission is a percentage.
    /// </summary>
    /// <example>COP</example>
    public string? Currency { get; set; }

    /// <summary>
    /// The commission in basis points (<c>250</c> is 2.5 %). <c>null</c> when the commission is fixed.
    /// </summary>
    /// <example>250</example>
    public int? CommissionBasisPoints { get; set; }

    /// <summary>
    /// What the commission is for. May be <c>null</c>.
    /// </summary>
    /// <example>Commission for paying out parking space rentals</example>
    public string? Description { get; set; }

    /// <summary>
    /// Whether the rule is active.
    /// </summary>
    /// <example>true</example>
    public bool IsActive { get; set; }

    /// <summary>
    /// The tenant the rule belongs to.
    /// </summary>
    /// <example>a1b2c3d4-e5f6-4a7b-8c9d-0e1f2a3b4c5d</example>
    public Guid Tenant { get; set; }
}
