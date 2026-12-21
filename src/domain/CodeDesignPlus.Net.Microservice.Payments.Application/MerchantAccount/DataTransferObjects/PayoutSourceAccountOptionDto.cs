using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.DataTransferObjects;

/// <summary>
/// An account the gateway can pay third parties from, to choose the one the payouts leave from.
/// </summary>
public class PayoutSourceAccountOptionDto
{
    /// <summary>
    /// The id of the account at the gateway; send it as <c>sourceAccountId</c> to connect the payouts.
    /// </summary>
    /// <example>WOMPI_ACCOUNT</example>
    public string Id { get; set; } = null!;

    /// <summary>
    /// The type of the account, as the gateway names it.
    /// </summary>
    /// <example>AHORROS</example>
    public string? AccountType { get; set; }

    /// <summary>
    /// The bank of the account, when it is a bank account.
    /// </summary>
    /// <example>Bancolombia</example>
    public string? BankName { get; set; }

    /// <summary>
    /// The number as the gateway masks it.
    /// </summary>
    /// <example>****7890</example>
    public string? MaskedNumber { get; set; }

    /// <summary>
    /// The status of the account, as the gateway names it.
    /// </summary>
    /// <example>ACTIVE</example>
    public string? Status { get; set; }

    /// <summary>
    /// The available balance in minor units, when the gateway says it.
    /// </summary>
    public Money? Balance { get; set; }

    /// <summary>
    /// Whether it is the one to preselect: the gateway's own balance, where the collected money is.
    /// </summary>
    /// <example>true</example>
    public bool IsSuggested { get; set; }

    /// <summary>
    /// The view of a source account the gateway listed.
    /// </summary>
    /// <param name="option">The account.</param>
    /// <returns>The view.</returns>
    public static PayoutSourceAccountOptionDto From(PayoutSourceAccountOption option) => new()
    {
        Id = option.Id,
        AccountType = option.AccountType,
        BankName = option.BankName,
        MaskedNumber = option.MaskedNumber,
        Status = option.Status,
        Balance = option.Balance,
        IsSuggested = option.IsSuggested
    };
}
