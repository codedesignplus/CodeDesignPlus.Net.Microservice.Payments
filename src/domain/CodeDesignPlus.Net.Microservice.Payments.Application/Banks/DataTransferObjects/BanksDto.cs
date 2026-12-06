namespace CodeDesignPlus.Net.Microservice.Payments.Application.Banks.DataTransferObjects;

/// <summary>
/// A bank the payment provider can pay to.
/// </summary>
public class BanksDto : IDtoBase
{
    /// <summary>
    /// The identifier of the bank.
    /// </summary>
    /// <example>5d1c2b3a-4e6f-4a7b-8c9d-0e1f2a3b4c5d</example>
    public required Guid Id { get; set; }

    /// <summary>
    /// A description of the bank, as the provider gives it.
    /// </summary>
    /// <example>Bancolombia S.A.</example>
    public required string Description { get; set; }

    /// <summary>
    /// The code of the bank at the payment provider; it is what other operations ask for.
    /// </summary>
    /// <example>1007</example>
    public required string Code { get; set; }

    /// <summary>
    /// Whether the bank can be chosen in new forms.
    /// </summary>
    /// <example>true</example>
    public required bool IsActive { get; set; }

    /// <summary>
    /// The name of the bank.
    /// </summary>
    /// <example>BANCOLOMBIA</example>
    public required string Name { get; set; }
}
