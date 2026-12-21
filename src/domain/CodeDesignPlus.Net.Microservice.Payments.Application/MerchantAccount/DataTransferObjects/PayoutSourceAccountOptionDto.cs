using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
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
    /// Whether it is the gateway's own balance or a bank account.
    /// </summary>
    /// <example>GatewayWallet</example>
    public PayoutsSourceAccountKind Kind { get; set; }

    /// <summary>
    /// The type of the bank account, as the gateway names it; none for the gateway's own balance.
    /// </summary>
    /// <example>AHORROS</example>
    public string? AccountType { get; set; }

    /// <summary>
    /// The bank of the account, when it is a bank account.
    /// </summary>
    /// <example>Bancolombia</example>
    public string? BankName { get; set; }

    /// <summary>
    /// The last four characters of the number behind a mask; never the whole number.
    /// </summary>
    /// <example>•••• 7890</example>
    public string? MaskedNumber { get; set; }

    /// <summary>
    /// Whether the gateway can pay from it.
    /// </summary>
    /// <example>Active</example>
    public PayoutSourceAccountStatus Status { get; set; }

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
        Kind = option.Kind,
        AccountType = option.AccountType,
        BankName = option.BankName,
        MaskedNumber = PayoutsSourceAccount.MaskNumber(option.MaskedNumber),
        Status = option.Status,
        Balance = option.Balance,
        IsSuggested = option.IsSuggested
    };
}
