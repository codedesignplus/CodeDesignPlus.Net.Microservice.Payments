using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services.Logging;
using Newtonsoft.Json;

namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services.Wompi.Models;

/// <summary>
/// The envelope of every Wompi response.
/// </summary>
/// <typeparam name="T">The type of the data.</typeparam>
public sealed class WompiResponse<T>
{
    /// <summary>
    /// The data of the response.
    /// </summary>
    [JsonProperty("data")]
    public T? Data { get; set; }
}

/// <summary>
/// A merchant, as <c>GET /merchants/{public key}</c> returns it.
/// </summary>
public sealed class WompiMerchant
{
    /// <summary>
    /// Id of the merchant at Wompi.
    /// </summary>
    [JsonProperty("id")]
    public long Id { get; set; }

    /// <summary>
    /// Trade name of the merchant.
    /// </summary>
    [JsonProperty("name")]
    public string? Name { get; set; }

    /// <summary>
    /// Legal name of the merchant.
    /// </summary>
    [JsonProperty("legal_name")]
    public string? LegalName { get; set; }

    /// <summary>
    /// Whether the merchant is active.
    /// </summary>
    [JsonProperty("active")]
    public bool Active { get; set; }
}

/// <summary>
/// A refund, as Wompi reports it in its <c>refund.updated</c> event (docs/wompi/reembolsos.md).
/// </summary>
public sealed class WompiRefund
{
    /// <summary>
    /// Id of the refund at Wompi.
    /// </summary>
    [JsonProperty("refund_id")]
    public string? RefundId { get; set; }

    /// <summary>
    /// Id of the transaction refunded.
    /// </summary>
    [JsonProperty("transaction_id")]
    public string? TransactionId { get; set; }

    /// <summary>
    /// PENDING, APPROVED, DECLINED, CANCELLED or ERROR.
    /// </summary>
    [JsonProperty("status")]
    public string? Status { get; set; }

    /// <summary>
    /// Amount refunded, in cents.
    /// </summary>
    [JsonProperty("amount_in_cents")]
    public long? AmountInCents { get; set; }

    /// <summary>
    /// ISO 4217 currency.
    /// </summary>
    [JsonProperty("currency")]
    public string? Currency { get; set; }

    /// <summary>
    /// A reference of the refund, which is not necessarily the one of the transaction.
    /// </summary>
    [JsonProperty("reference")]
    public string? Reference { get; set; }

    /// <summary>
    /// Code of the reason, when the refund did not go through.
    /// </summary>
    [JsonProperty("code")]
    public string? Code { get; set; }

    /// <summary>
    /// The reason in Wompi's words, when the refund did not go through.
    /// </summary>
    [JsonProperty("message")]
    public string? Message { get; set; }
}

/// <summary>
/// A collection transaction, as Wompi reports it in its API and in its events.
/// </summary>
public sealed class WompiTransaction
{
    /// <summary>
    /// Id of the transaction at Wompi.
    /// </summary>
    [JsonProperty("id")]
    public string? Id { get; set; }

    /// <summary>
    /// The reference: the id of the payment in this service.
    /// </summary>
    [JsonProperty("reference")]
    public string? Reference { get; set; }

    /// <summary>
    /// PENDING, APPROVED, DECLINED, VOIDED or ERROR.
    /// </summary>
    [JsonProperty("status")]
    public string? Status { get; set; }

    /// <summary>
    /// Why the transaction ended as it did, in Wompi's words.
    /// </summary>
    [JsonProperty("status_message")]
    public string? StatusMessage { get; set; }

    /// <summary>
    /// Amount charged, in cents.
    /// </summary>
    [JsonProperty("amount_in_cents")]
    public long? AmountInCents { get; set; }

    /// <summary>
    /// ISO 4217 currency.
    /// </summary>
    [JsonProperty("currency")]
    public string? Currency { get; set; }

    /// <summary>
    /// Payment method the payer chose (CARD, PSE, NEQUI…).
    /// </summary>
    [JsonProperty("payment_method_type")]
    public string? PaymentMethodType { get; set; }

    /// <summary>
    /// The payment method with its details; for a card, whether it is credit or debit when Wompi says it.
    /// </summary>
    [JsonProperty("payment_method")]
    public WompiPaymentMethod? PaymentMethod { get; set; }

    /// <summary>
    /// When the transaction was created, as Wompi wrote it.
    /// </summary>
    [JsonProperty("created_at")]
    public string? CreatedAt { get; set; }

    /// <summary>
    /// When the transaction reached its final status, as Wompi wrote it.
    /// </summary>
    [JsonProperty("finalized_at")]
    public string? FinalizedAt { get; set; }

    /// <summary>
    /// The settlement that paid the transaction out to the merchant's bank, once there is one. Not in Wompi's documentation:
    /// seen in production on 14-dec-2026 (Kappali pendings/755).
    /// </summary>
    [JsonProperty("disbursement")]
    public WompiTransactionDisbursement? Disbursement { get; set; }

    /// <summary>
    /// What the transaction left in the merchant's account: the payment and, negative, the commission and its tax. Only
    /// <c>GET /transactions/{id}</c> brings them, not the list. Not in Wompi's documentation (Kappali pendings/755).
    /// </summary>
    [JsonProperty("entries")]
    public List<WompiEntry>? Entries { get; set; }
}

/// <summary>
/// The settlement a transaction went out in, as the transaction names it.
/// </summary>
public sealed class WompiTransactionDisbursement
{
    /// <summary>
    /// Id of the settlement.
    /// </summary>
    [JsonProperty("id")]
    public long Id { get; set; }

    /// <summary>
    /// What the whole settlement transferred, in cents.
    /// </summary>
    [JsonProperty("amount_in_cents")]
    public long AmountInCents { get; set; }

    /// <summary>
    /// Its status; APPROVED once paid out.
    /// </summary>
    [JsonProperty("status")]
    public string? Status { get; set; }
}

/// <summary>
/// One movement a transaction left in the merchant's account.
/// </summary>
public sealed class WompiEntry
{
    /// <summary>
    /// Concept of the movement: PAYMENT, TRANSACTION_FEE or TRANSACTION_FEE_VAT.
    /// </summary>
    [JsonProperty("concept")]
    public string? Concept { get; set; }

    /// <summary>
    /// Amount in cents; negative for what Wompi keeps.
    /// </summary>
    [JsonProperty("amount_in_cents")]
    public long AmountInCents { get; set; }
}

/// <summary>
/// A settlement (Wompi calls it disbursement) of the merchant's account to its bank, as <c>GET /disbursements</c> lists it. The
/// endpoint is not in Wompi's documentation: seen in production on 14-dec-2026 (Kappali pendings/755).
/// </summary>
public sealed class WompiDisbursement
{
    /// <summary>
    /// Id of the settlement.
    /// </summary>
    [JsonProperty("id")]
    public long Id { get; set; }

    /// <summary>
    /// What it transferred, in cents. Wompi does not say the currency: it is the one of its transactions.
    /// </summary>
    [JsonProperty("amount_in_cents")]
    public long AmountInCents { get; set; }

    /// <summary>
    /// Its status; APPROVED once paid out.
    /// </summary>
    [JsonProperty("status")]
    public string? Status { get; set; }

    /// <summary>
    /// Type of the receiving bank account (SAVINGS, CHECKING).
    /// </summary>
    [JsonProperty("bank_account_type")]
    public string? BankAccountType { get; set; }

    /// <summary>
    /// Number of the receiving bank account. Never stored nor logged whole: only its last four digits leave the adapter.
    /// </summary>
    [JsonProperty("bank_account_number")]
    [NotLogged]
    public string? BankAccountNumber { get; set; }

    /// <summary>
    /// When Wompi created it.
    /// </summary>
    [JsonProperty("created_at")]
    public string? CreatedAt { get; set; }

    /// <summary>
    /// When it last changed: for an approved one, when it was paid out.
    /// </summary>
    [JsonProperty("updated_at")]
    public string? UpdatedAt { get; set; }
}

/// <summary>
/// A page of one of Wompi's lists.
/// </summary>
/// <typeparam name="T">The type of the items.</typeparam>
public sealed class WompiPage<T>
{
    /// <summary>
    /// The items of the page.
    /// </summary>
    [JsonProperty("data")]
    public List<T>? Data { get; set; }

    /// <summary>
    /// Where the page is in the list.
    /// </summary>
    [JsonProperty("meta")]
    public WompiPageMeta? Meta { get; set; }
}

/// <summary>
/// Where a page is in a list.
/// </summary>
public sealed class WompiPageMeta
{
    /// <summary>
    /// How many items the whole list has.
    /// </summary>
    [JsonProperty("total_results")]
    public int TotalResults { get; set; }
}

/// <summary>
/// A batch of payouts, as <c>POST /payouts</c> receives it. Wompi always takes a batch; this service sends one
/// transaction per batch.
/// </summary>
public sealed class WompiPayoutRequest
{
    /// <summary>
    /// Reference of the batch.
    /// </summary>
    [JsonProperty("reference")]
    public string Reference { get; set; } = null!;

    /// <summary>
    /// Wompi account the money leaves from.
    /// </summary>
    [JsonProperty("accountId")]
    public string AccountId { get; set; } = null!;

    /// <summary>
    /// Kind of payment; payments to suppliers are <c>PROVIDERS</c>.
    /// </summary>
    [JsonProperty("paymentType")]
    public string PaymentType { get; set; } = null!;

    /// <summary>
    /// The transactions of the batch.
    /// </summary>
    [JsonProperty("transactions")]
    public List<WompiPayoutTransaction> Transactions { get; set; } = [];
}

/// <summary>
/// One payment inside a payouts batch.
/// </summary>
public sealed class WompiPayoutTransaction
{
    /// <summary>
    /// Type of the holder's document (CC, NIT, CE…).
    /// </summary>
    [JsonProperty("legalIdType")]
    public string LegalIdType { get; set; } = null!;

    /// <summary>
    /// Number of the holder's document.
    /// </summary>
    [NotLogged]
    [JsonProperty("legalId")]
    public string LegalId { get; set; } = null!;

    /// <summary>
    /// Bank, as <c>GET /banks</c> names it.
    /// </summary>
    [JsonProperty("bankId")]
    public string BankId { get; set; } = null!;

    /// <summary>
    /// AHORROS or CORRIENTE.
    /// </summary>
    [JsonProperty("accountType")]
    public string AccountType { get; set; } = null!;

    /// <summary>
    /// <c>NATURAL</c> or <c>JURIDICA</c>.
    /// </summary>
    [JsonProperty("personType")]
    public string PersonType { get; set; } = null!;

    /// <summary>
    /// Account number.
    /// </summary>
    [NotLogged]
    [JsonProperty("accountNumber")]
    public string AccountNumber { get; set; } = null!;

    /// <summary>
    /// Holder of the account.
    /// </summary>
    [NotLogged]
    [JsonProperty("name")]
    public string Name { get; set; } = null!;

    /// <summary>
    /// Where Wompi notifies the beneficiary.
    /// </summary>
    [NotLogged]
    [JsonProperty("email", NullValueHandling = NullValueHandling.Ignore)]
    public string? Email { get; set; }

    /// <summary>
    /// Amount in cents.
    /// </summary>
    [JsonProperty("amount")]
    public long Amount { get; set; }

    /// <summary>
    /// Reference of the transaction.
    /// </summary>
    [JsonProperty("reference")]
    public string Reference { get; set; } = null!;
}

/// <summary>
/// A payouts batch, as Wompi answers it.
/// </summary>
public sealed class WompiPayoutBatch
{
    /// <summary>
    /// Id of the batch. <c>POST /payouts</c> answers it as <c>payoutId</c>, not as <c>id</c> (sandbox, 21-dic-2026).
    /// </summary>
    [JsonProperty("payoutId")]
    public string? Id { get; set; }
}

/// <summary>
/// A batch of payouts as <c>GET /payouts/{id}</c> and the transactions answer it.
/// </summary>
public sealed class WompiPayout
{
    /// <summary>
    /// Id of the batch.
    /// </summary>
    [JsonProperty("id")]
    public string? Id { get; set; }

    /// <summary>
    /// Our reference of the batch: the id of the payout.
    /// </summary>
    [JsonProperty("reference")]
    public string? Reference { get; set; }

    /// <summary>
    /// <c>PENDING_APPROVAL</c>, <c>NOT_APPROVED</c>, <c>REJECTED</c>, <c>PARTIAL_PAYMENT</c>, <c>TOTAL_PAYMENT</c>…
    /// </summary>
    [JsonProperty("status")]
    public string? Status { get; set; }

    /// <summary>
    /// Wompi's explanation of the status.
    /// </summary>
    [JsonProperty("statusMessage")]
    public string? StatusMessage { get; set; }
}

/// <summary>
/// A page of the transactions of a batch.
/// </summary>
public sealed class WompiPayoutTransactionPage
{
    /// <summary>
    /// The page, from 1.
    /// </summary>
    [JsonProperty("page")]
    public int Page { get; set; }

    /// <summary>
    /// How many pages there are.
    /// </summary>
    [JsonProperty("pages")]
    public int Pages { get; set; }

    /// <summary>
    /// The transactions of the page.
    /// </summary>
    [JsonProperty("records")]
    public List<WompiPayoutTransactionState> Records { get; set; } = [];
}

/// <summary>
/// A transaction of a batch as Wompi reports it.
/// </summary>
public sealed class WompiPayoutTransactionState
{
    /// <summary>
    /// Id of the transaction.
    /// </summary>
    [JsonProperty("id")]
    public string? Id { get; set; }

    /// <summary>
    /// What reaches the beneficiary, in cents.
    /// </summary>
    [JsonProperty("amountInCents")]
    public long AmountInCents { get; set; }

    /// <summary>
    /// <c>PENDING</c>, <c>APPROVED</c>, <c>CANCELLED</c>, <c>FAILED</c>…
    /// </summary>
    [JsonProperty("status")]
    public string? Status { get; set; }

    /// <summary>
    /// What Wompi charged for it.
    /// </summary>
    [JsonProperty("fee")]
    public WompiPayoutFee? Fee { get; set; }

    /// <summary>
    /// Our reference of the transaction: the id of the payout.
    /// </summary>
    [JsonProperty("reference")]
    public string? Reference { get; set; }

    /// <summary>
    /// Why it failed; often null even when it did.
    /// </summary>
    /// <remarks>
    /// The OpenAPI of Wompi declares it a string, but production answers an object with the code and the message of the
    /// bank (24-dic-2026, a batch rejected by the bank): read as a string, the whole state could not be read and the
    /// payout stayed open (pendings/660).
    /// </remarks>
    [JsonProperty("failureReason")]
    [JsonConverter(typeof(WompiPayoutFailureReasonConverter))]
    public WompiPayoutFailureReason? FailureReason { get; set; }

    /// <summary>
    /// When the bank applied it.
    /// </summary>
    [JsonProperty("appliedAt")]
    public DateTimeOffset? AppliedAt { get; set; }

    /// <summary>
    /// The batch, when the query answers it (<c>GET /transactions/{reference}</c>).
    /// </summary>
    [JsonProperty("payout")]
    public WompiPayout? Payout { get; set; }
}

/// <summary>
/// What Wompi charged for a payout transaction, in cents.
/// </summary>
public sealed class WompiPayoutFee
{
    /// <summary>
    /// The fixed tariff.
    /// </summary>
    [JsonProperty("feeInCents")]
    public long FeeInCents { get; set; }

    /// <summary>
    /// The tariff proportional to the amount.
    /// </summary>
    [JsonProperty("dynamicFeeInCents")]
    public long DynamicFeeInCents { get; set; }

    /// <summary>
    /// The VAT on the tariff.
    /// </summary>
    [JsonProperty("vatInCents")]
    public long VatInCents { get; set; }

    /// <summary>
    /// The tax on the financial movement (4×1000).
    /// </summary>
    [JsonProperty("gmfInCents")]
    public long GmfInCents { get; set; }

    /// <summary>
    /// Everything that left the source account: the amount plus the charges.
    /// </summary>
    [JsonProperty("totalInCents")]
    public long TotalInCents { get; set; }
}

/// <summary>
/// The daily limits of payouts (<c>GET /limits</c>).
/// </summary>
public sealed class WompiPayoutLimits
{
    /// <summary>
    /// The limits, in cents.
    /// </summary>
    [JsonProperty("limits")]
    public WompiPayoutDailyLimits? Limits { get; set; }
}

/// <summary>
/// The daily limit of payouts and what is left of it, in cents.
/// </summary>
public sealed class WompiPayoutDailyLimits
{
    /// <summary>
    /// The limit of the day.
    /// </summary>
    [JsonProperty("dailyLimit")]
    public long? DailyLimit { get; set; }

    /// <summary>
    /// What is left of it today.
    /// </summary>
    [JsonProperty("dailyAvailable")]
    public long? DailyAvailable { get; set; }
}

/// <summary>
/// An error of the payouts API.
/// </summary>
public sealed class WompiPayoutError
{
    /// <summary>
    /// Wompi's code (for example <c>EXC_022</c>).
    /// </summary>
    [JsonProperty("code")]
    public string? Code { get; set; }

    /// <summary>
    /// Wompi's message.
    /// </summary>
    [JsonProperty("message")]
    public string? Message { get; set; }
}

/// <summary>
/// What <c>POST /payouts</c> answered: the batch, or why it did not create it.
/// </summary>
/// <param name="BatchId">Id of the batch; null when refused or duplicated.</param>
/// <param name="Duplicated">Whether the idempotency key was already used: the batch exists.</param>
/// <param name="RejectionReason">Wompi's code and message when it refused it.</param>
public sealed record WompiPayoutCreation(string? BatchId, bool Duplicated, string? RejectionReason);

/// <summary>
/// An account «Pagos a terceros» can pay from (<c>GET /accounts</c>).
/// </summary>
public sealed class WompiPayoutAccount
{
    /// <summary>
    /// Id of the account; the Wompi Cuenta is <c>WOMPI_ACCOUNT</c>.
    /// </summary>
    [JsonProperty("id")]
    public string? Id { get; set; }

    /// <summary>
    /// Available balance in cents.
    /// </summary>
    [JsonProperty("balanceInCents")]
    public long? BalanceInCents { get; set; }

    /// <summary>
    /// The number, masked by Wompi.
    /// </summary>
    [JsonProperty("number")]
    public string? Number { get; set; }

    /// <summary>
    /// Status: IN_REVIEW, ACTIVE or INACTIVE.
    /// </summary>
    [JsonProperty("status")]
    public string? Status { get; set; }

    /// <summary>
    /// Type of the account (AHORROS, CORRIENTE, DEPOSITO_ELECTRONICO).
    /// </summary>
    [JsonProperty("accountType")]
    public string? AccountType { get; set; }

    /// <summary>
    /// The bank of the account.
    /// </summary>
    [JsonProperty("bank")]
    public WompiBankReference? Bank { get; set; }
}

/// <summary>
/// The bank of an account, as Wompi names it.
/// </summary>
public sealed class WompiBankReference
{
    /// <summary>
    /// Code of the bank.
    /// </summary>
    [JsonProperty("code")]
    public string? Code { get; set; }

    /// <summary>
    /// Name of the bank.
    /// </summary>
    [JsonProperty("name")]
    public string? Name { get; set; }
}

/// <summary>
/// A bank Wompi can pay to.
/// </summary>
public sealed class WompiBank
{
    /// <summary>
    /// Id Wompi expects in a payout.
    /// </summary>
    [JsonProperty("id")]
    public string? Id { get; set; }

    /// <summary>
    /// Name of the bank.
    /// </summary>
    [JsonProperty("name")]
    public string? Name { get; set; }

    /// <summary>
    /// The ACH code of the bank in Colombia: the clearing code the catalog of banks keys it by (pendings/809). Wompi sends
    /// it as a number.
    /// </summary>
    [JsonProperty("achCode")]
    public string? AchCode { get; set; }
}

/// <summary>
/// The payment method of a transaction, as Wompi reports it.
/// </summary>
public sealed class WompiPaymentMethod
{
    /// <summary>
    /// CARD, PSE, NEQUI…: the same as the transaction's <c>payment_method_type</c>.
    /// </summary>
    [JsonProperty("type")]
    public string? Type { get; set; }

    /// <summary>
    /// The details of the method.
    /// </summary>
    [JsonProperty("extra")]
    public WompiPaymentMethodExtra? Extra { get; set; }
}

/// <summary>
/// The details of a payment method. Wompi fills only some of them, depending on the method and on the transaction.
/// </summary>
public sealed class WompiPaymentMethodExtra
{
    /// <summary>
    /// For a card, CREDIT or DEBIT. Wompi does not always send it: absent means unknown, not credit.
    /// </summary>
    [JsonProperty("card_type")]
    public string? CardType { get; set; }
}

/// <summary>
/// Why Wompi says a payout transaction failed: the code and the message of the bank or of Wompi.
/// </summary>
/// <param name="Code">The code of the failure, when it is given (<c>C01</c>, <c>MOL-5021</c>…).</param>
/// <param name="Message">What it means, as Wompi writes it.</param>
public sealed record WompiPayoutFailureReason(string? Code, string? Message)
{
    /// <summary>
    /// What is kept as the reason of the failed payout and shown to the tenant: the message as Wompi wrote it, or the code
    /// when there is no message; null when neither says anything.
    /// </summary>
    /// <remarks>
    /// The message is what the administrator reads («El número de identificación no coincide con el de la cuenta indicada»,
    /// 24-dic-2026); a code in front of it says nothing to them.
    /// </remarks>
    public string? Text => !string.IsNullOrWhiteSpace(Message) ? Message.Trim() : string.IsNullOrWhiteSpace(Code) ? null : Code.Trim();
}

/// <summary>
/// Reads the failure reason of a payout transaction in every shape Wompi answers it: a text, or an object with
/// <c>code</c> and <c>message</c> (payouts) or <c>description</c> (BRE-B).
/// </summary>
/// <remarks>
/// Any other shape is kept as its raw JSON: an unexpected reason must never stop the state of the payout from being read.
/// </remarks>
public sealed class WompiPayoutFailureReasonConverter : JsonConverter<WompiPayoutFailureReason?>
{
    /// <inheritdoc/>
    public override WompiPayoutFailureReason? ReadJson(JsonReader reader, Type objectType, WompiPayoutFailureReason? existingValue, bool hasExistingValue, Newtonsoft.Json.JsonSerializer serializer)
    {
        var token = Newtonsoft.Json.Linq.JToken.Load(reader);

        return token.Type switch
        {
            Newtonsoft.Json.Linq.JTokenType.Null or Newtonsoft.Json.Linq.JTokenType.Undefined => null,
            Newtonsoft.Json.Linq.JTokenType.String => string.IsNullOrWhiteSpace((string?)token) ? null : new WompiPayoutFailureReason(null, (string?)token),
            Newtonsoft.Json.Linq.JTokenType.Object => ReadObject((Newtonsoft.Json.Linq.JObject)token),
            _ => new WompiPayoutFailureReason(null, token.ToString(Formatting.None))
        };
    }

    // The payouts events say «message», BRE-B says «description»; an object with neither keeps its JSON so the reason is
    // not lost.
    private static WompiPayoutFailureReason ReadObject(Newtonsoft.Json.Linq.JObject reason)
    {
        var code = Scalar(reason["code"]);
        var message = Scalar(reason["message"]) ?? Scalar(reason["description"]) ?? Scalar(reason["detail"]) ?? Scalar(reason["reason"]);

        if (code is null && message is null)
        {
            return new WompiPayoutFailureReason(null, reason.ToString(Formatting.None));
        }

        return new WompiPayoutFailureReason(code, message);
    }

    private static string? Scalar(Newtonsoft.Json.Linq.JToken? token) => token is Newtonsoft.Json.Linq.JValue { Value: not null } value && value.ToString(System.Globalization.CultureInfo.InvariantCulture) is { } text && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;

    /// <inheritdoc/>
    public override void WriteJson(JsonWriter writer, WompiPayoutFailureReason? value, Newtonsoft.Json.JsonSerializer serializer)
    {
        if (value is null)
        {
            writer.WriteNull();

            return;
        }

        writer.WriteStartObject();
        writer.WritePropertyName("code");
        writer.WriteValue(value.Code);
        writer.WritePropertyName("message");
        writer.WriteValue(value.Message);
        writer.WriteEndObject();
    }
}
