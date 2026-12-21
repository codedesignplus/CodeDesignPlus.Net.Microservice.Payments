namespace CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;

/// <summary>
/// The gateway account the payouts of a merchant are paid from, as the gateway listed it when the tenant chose it.
/// </summary>
/// <param name="Id">Id of the account at the gateway (Wompi calls its own balance <c>WOMPI_ACCOUNT</c>).</param>
/// <param name="AccountType">Type of the bank account as the gateway names it; none for the gateway's own balance.</param>
/// <param name="BankName">Bank of the account, when it is a bank account.</param>
/// <param name="MaskedNumber">The last four characters of the number behind a mask (<c>•••• 9999</c>); never the whole number.</param>
public sealed record PayoutsSourceAccount(string Id, string? AccountType, string? BankName, string? MaskedNumber)
{
    /// <summary>
    /// How many characters of the number are shown.
    /// </summary>
    private const int VisibleCharacters = 4;

    /// <summary>
    /// What kind of account it is: the gateway's own balance or a bank account.
    /// </summary>
    public PayoutsSourceAccountKind Kind { get; private set; }

    /// <summary>
    /// Creates the source account the tenant chose, masking its number.
    /// </summary>
    /// <param name="id">Id of the account at the gateway.</param>
    /// <param name="kind">What kind of account it is.</param>
    /// <param name="accountType">Type of the bank account as the gateway names it.</param>
    /// <param name="bankName">Bank of the account.</param>
    /// <param name="number">The number as the gateway gives it, whole or masked.</param>
    /// <returns>The source account; the gateway's own balance keeps no type, bank nor number.</returns>
    public static PayoutsSourceAccount Create(string id, PayoutsSourceAccountKind kind, string? accountType, string? bankName, string? number)
    {
        var wallet = kind == PayoutsSourceAccountKind.GatewayWallet;

        return new PayoutsSourceAccount(id, wallet ? null : accountType, wallet ? null : bankName, wallet ? null : MaskNumber(number)) { Kind = kind };
    }

    /// <summary>
    /// Masks an account number down to its last four characters (<c>9999999999</c> becomes <c>•••• 9999</c>). Masking a
    /// masked number gives the same mask.
    /// </summary>
    /// <param name="number">The number, whole or masked.</param>
    /// <returns>The mask, or null when the number has no letter nor digit.</returns>
    public static string? MaskNumber(string? number)
    {
        var characters = new string((number ?? string.Empty).Where(char.IsLetterOrDigit).ToArray());

        if (characters.Length == 0)
        {
            return null;
        }

        return "•••• " + characters[Math.Max(0, characters.Length - VisibleCharacters)..];
    }
}
