using System.Globalization;
using CodeDesignPlus.Net.Exceptions.Guards;
using CodeDesignPlus.Net.gRpc.Clients.Abstractions;
using CodeDesignPlus.Net.gRpc.Clients.Services.Currencies;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services.Wompi.Models;
using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.Exceptions.Extensions;
using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services.Gateways;
using CodeDesignPlus.Net.ValueObjects.Financial;
using Microsoft.AspNetCore.WebUtilities;
using AppErrors = CodeDesignPlus.Net.Microservice.Payments.Application.Errors;

namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services.Wompi;

/// <summary>
/// Wompi (Colombia): collects through its hosted page (Web Checkout), validates the keys a tenant connects, pays
/// third parties through «Pagos a terceros» and tells the settlements it paid out to the merchant's bank.
/// </summary>
/// <remarks>
/// Wompi counts money in cents of the currency, whatever the currency's own minor unit is, while this service keeps
/// money in the minor unit that ms-locations declares for the currency. Every amount crosses that boundary here and
/// nowhere else.
/// </remarks>
public sealed class WompiProvider(IWompiClient client, ICurrencyGrpc currencyGrpc, IOptions<WompiOptions> options, ILogger<WompiProvider> logger) : IPaymentGateway, ICollectProvider, IMerchantCredentialsProvider, IPayoutProvider, IRefundProvider, ISettlementProvider
{
    /// <summary>
    /// The code this provider is routed and stored with.
    /// </summary>
    public const string ProviderCode = "Wompi";

    /// <summary>
    /// Wompi's amounts are always in cents: two decimals, by its API contract.
    /// </summary>
    private const int CentsDigits = 2;

    /// <summary>
    /// The id Wompi gives the Wompi Cuenta among the accounts payouts can leave from: where the collected money is, so
    /// it is the one suggested.
    /// </summary>
    public const string WompiAccountId = "WOMPI_ACCOUNT";

    /// <summary>
    /// Longest value accepted for a credential: Wompi's are well under it.
    /// </summary>
    private const int CredentialMaxLength = 256;

    /// <summary>
    /// What Wompi asks for (docs/wompi/ambientes-y-llaves.md and pagos-a-terceros/ambientes-y-llaves-pagos-a-terceros.md):
    /// the four collection keys tell their environment by their prefix; the payouts ones have no format, only the API of
    /// an environment answering to them tells it.
    /// </summary>
    private static readonly PaymentGatewayDeclaration GatewayDeclaration = new(ProviderCode,
    [
        new GatewayCredential(WompiCredentialKeys.PublicKey, GatewayCredentialGroup.Collect, false, true, "pub_test_", "pub_prod_", null, CredentialMaxLength),
        new GatewayCredential(WompiCredentialKeys.PrivateKey, GatewayCredentialGroup.Collect, true, true, "prv_test_", "prv_prod_", null, CredentialMaxLength),
        new GatewayCredential(WompiCredentialKeys.EventsSecret, GatewayCredentialGroup.Collect, true, true, "test_events_", "prod_events_", null, CredentialMaxLength),
        new GatewayCredential(WompiCredentialKeys.IntegritySecret, GatewayCredentialGroup.Collect, true, true, "test_integrity_", "prod_integrity_", null, CredentialMaxLength),
        new GatewayCredential(WompiCredentialKeys.PayoutsUserPrincipalId, GatewayCredentialGroup.Payouts, true, false, null, null, null, CredentialMaxLength),
        new GatewayCredential(WompiCredentialKeys.PayoutsApiKey, GatewayCredentialGroup.Payouts, true, false, null, null, null, CredentialMaxLength),
        new GatewayCredential(WompiCredentialKeys.PayoutsEventsSecret, GatewayCredentialGroup.Payouts, true, false, null, null, null, CredentialMaxLength)
    ]);

    private static readonly Lazy<GatewayTextsResource> Texts = new(() => GatewayTextsResource.Load(ProviderCode));

    /// <inheritdoc/>
    public string Code => ProviderCode;

    /// <inheritdoc/>
    public PaymentGatewayDeclaration Declaration => GatewayDeclaration;

    /// <inheritdoc/>
    public GatewayTexts TextsIn(string? language) => Texts.Value.In(language);

    /// <inheritdoc/>
    public async Task<CheckoutSession> CreateCheckoutAsync(PaymentAggregate payment, MerchantCredentials credentials, Uri returnUrl, Instant expiresAt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payment);
        ArgumentNullException.ThrowIfNull(credentials);

        var reference = payment.Id.ToString();
        var currency = payment.Total.Currency;
        var amountInCents = await ToCentsAsync(payment.Total, cancellationToken);

        // Milliseconds and a Z, the ISO 8601 form Wompi documents; the same text goes in the URL and in the signature.
        var expirationTime = expiresAt.ToDateTimeUtc().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

        var parameters = new Dictionary<string, string?>
        {
            ["public-key"] = Require(credentials, WompiCredentialKeys.PublicKey),
            ["currency"] = currency,
            ["amount-in-cents"] = amountInCents.ToString(CultureInfo.InvariantCulture),
            ["reference"] = reference,
            ["signature:integrity"] = WompiKeys.IntegritySignature(reference, amountInCents, currency, expirationTime, Require(credentials, WompiCredentialKeys.IntegritySecret)),
            ["redirect-url"] = returnUrl.ToString(),
            ["expiration-time"] = expirationTime
        };

        AddCustomerData(parameters, payment.Buyer);

        var url = QueryHelpers.AddQueryString(options.Value.CheckoutUrl.ToString(), parameters);

        return new CheckoutSession(new Uri(url));
    }

    /// <inheritdoc/>
    public async Task<ProviderNotification?> ReadNotificationAsync(string body, CancellationToken cancellationToken)
    {
        var root = WompiKeys.Parse(body);

        if (root is null || root.Value<string>("event") != "transaction.updated")
        {
            return null;
        }

        var transaction = root.SelectToken("data.transaction")?.ToObject<WompiTransaction>();

        if (transaction is null || string.IsNullOrWhiteSpace(transaction.Reference))
        {
            return null;
        }

        var outcome = await ToOutcomeAsync(transaction, root.Value<string>("environment"), cancellationToken);

        return new ProviderNotification(transaction.Reference, outcome);
    }

    /// <inheritdoc/>
    public async Task<ProviderRefundNotification?> ReadRefundNotificationAsync(string body, CancellationToken cancellationToken)
    {
        var root = WompiKeys.Parse(body);

        if (root is null || root.Value<string>("event") != "refund.updated")
        {
            return null;
        }

        var refund = root.SelectToken("data.refund")?.ToObject<WompiRefund>();

        if (refund is null || string.IsNullOrWhiteSpace(refund.RefundId))
        {
            return null;
        }

        // The statuses of «Reembolsos» (docs/wompi/reembolsos.md): only PENDING is not final.
        var status = refund.Status switch
        {
            "APPROVED" => RefundStatus.Approved,
            "DECLINED" => RefundStatus.Declined,
            "CANCELLED" => RefundStatus.Cancelled,
            "ERROR" => RefundStatus.Error,
            _ => RefundStatus.Pending
        };

        Money? amount = null;

        if (refund.AmountInCents is { } cents && !string.IsNullOrWhiteSpace(refund.Currency))
        {
            amount = await FromCentsAsync(cents, refund.Currency, cancellationToken);
        }

        return new ProviderRefundNotification(refund.Reference, refund.TransactionId, refund.RefundId, status, amount, refund.Code, refund.Message);
    }

    /// <inheritdoc/>
    public bool IsAuthentic(string body, MerchantCredentials credentials)
    {
        ArgumentNullException.ThrowIfNull(credentials);

        return WompiKeys.IsAuthenticEvent(body, credentials.Values.Find(WompiCredentialKeys.EventsSecret) ?? string.Empty);
    }

    /// <inheritdoc/>
    public async Task<CollectOutcome?> GetOutcomeAsync(PaymentAggregate payment, MerchantCredentials credentials, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payment);
        ArgumentNullException.ThrowIfNull(credentials);

        var transactions = await client.GetTransactionsByReferenceAsync(Require(credentials, WompiCredentialKeys.PrivateKey), payment.Id.ToString(), cancellationToken);

        // A payer who is declined can try again on the same page, and each attempt is a transaction with the same
        // reference: an approved one wins, otherwise the latest one tells how it stands.
        var transaction = transactions.FirstOrDefault(x => x.Status == "APPROVED")
            ?? transactions.OrderByDescending(x => x.CreatedAt, StringComparer.Ordinal).FirstOrDefault();

        // A declined or failed attempt says until when the page lets the payer retry (RetryableUntil); the payment decides with it
        // whether to wait or to close (pendings/622).
        return transaction is null ? null : await ToOutcomeAsync(transaction, null, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<MerchantValidation> ValidateAsync(CredentialValues credentials, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(credentials);

        var publicKey = credentials.Find(WompiCredentialKeys.PublicKey) ?? string.Empty;
        var privateKey = credentials.Find(WompiCredentialKeys.PrivateKey) ?? string.Empty;
        var eventsSecret = credentials.Find(WompiCredentialKeys.EventsSecret);
        var integritySecret = credentials.Find(WompiCredentialKeys.IntegritySecret);

        var environment = WompiKeys.EnvironmentOf(publicKey);

        if (environment is null || !publicKey.StartsWith("pub_", StringComparison.Ordinal))
        {
            return new MerchantValidation(false, null, null, AppErrors.MerchantPublicKeyIsNotFromProvider);
        }

        if (WompiKeys.EnvironmentOf(privateKey) != environment || !privateKey.StartsWith("prv_", StringComparison.Ordinal))
        {
            return new MerchantValidation(false, environment, null, AppErrors.MerchantPrivateKeyDoesNotMatchPublicKey);
        }

        // The four keys of a merchant are of one environment (pendings/660): a live public key with a test events secret
        // would charge for real and then reject every event Wompi signs.
        if (WompiKeys.EnvironmentOfSecret(eventsSecret) != environment || WompiKeys.EnvironmentOfSecret(integritySecret) != environment)
        {
            return new MerchantValidation(false, environment, null, AppErrors.MerchantSecretsEnvironmentMismatch);
        }

        var merchant = await client.GetMerchantAsync(publicKey, cancellationToken);

        if (merchant is null)
        {
            return new MerchantValidation(false, environment, null, AppErrors.MerchantPublicKeyIsUnknown);
        }

        if (!merchant.Active)
        {
            return new MerchantValidation(false, environment, merchant.Name, AppErrors.MerchantIsInactive);
        }

        var accepted = await client.IsPrivateKeyAcceptedAsync(privateKey, cancellationToken);

        if (!accepted)
        {
            return new MerchantValidation(false, environment, merchant.Name, AppErrors.MerchantPrivateKeyWasRejected);
        }

        return new MerchantValidation(true, environment, merchant.LegalName ?? merchant.Name, null);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The batch and its only transaction take the id of the payout as reference, and it is also the idempotency key: a
    /// repeated key answers 409 and the batch is found by its reference.
    /// </remarks>
    public async Task<PayoutSubmission> SubmitAsync(PayoutOrder order, MerchantCredentials credentials, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(credentials);
        InfrastructureGuard.IsNullOrEmpty(credentials.PayoutsSourceAccountId, Errors.PaymentProviderKeyIsNotRecognized);

        var reference = order.PayoutId.ToString();

        var request = new WompiPayoutRequest
        {
            Reference = reference,
            AccountId = credentials.PayoutsSourceAccountId!,
            PaymentType = "PROVIDERS",
            Transactions =
            [
                new WompiPayoutTransaction
                {
                    LegalIdType = PayoutLegalIdType(order.Beneficiary.LegalIdType),
                    LegalId = order.Beneficiary.LegalId,
                    BankId = order.Beneficiary.BankId,
                    AccountType = order.Beneficiary.AccountType == AccountType.Checking ? "CORRIENTE" : "AHORROS",
                    AccountNumber = order.Beneficiary.AccountNumber,
                    Name = order.Beneficiary.Name,
                    PersonType = order.Beneficiary.IsLegalEntity ? "JURIDICA" : "NATURAL",
                    Email = order.Beneficiary.Email,
                    Amount = await ToCentsAsync(order.Amount, cancellationToken),
                    Reference = reference
                }
            ]
        };

        var creation = await client.CreatePayoutAsync(credentials, request, reference, cancellationToken);

        if (creation.BatchId is { Length: > 0 } batchId)
        {
            return new PayoutSubmission(batchId, null);
        }

        if (!creation.Duplicated)
        {
            return new PayoutSubmission(null, creation.RejectionReason);
        }

        var sent = await client.GetPayoutTransactionsByReferenceAsync(credentials, reference, cancellationToken);
        var existing = sent.Select(x => x.Payout?.Id).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));

        // The key was used but the batch is not found yet: a retry finds it.
        InfrastructureGuard.IsNullOrEmpty(existing, Errors.PaymentProviderIsUnavailable);

        return new PayoutSubmission(existing, null);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The batch says whether it waits for an approver (<c>PENDING_APPROVAL</c>) or was refused as a whole
    /// (<c>NOT_APPROVED</c>, <c>REJECTED</c>); the transaction says whether the money arrived and what Wompi charged.
    /// The charges are taken as Wompi reports them: <c>totalInCents</c> is the amount plus every charge.
    /// <para>
    /// A failed payout carries no charges: Wompi charges «por transacción exitosa» (docs/wompi/pagos-a-terceros), and the
    /// <c>fee</c> of a failed transaction is what it would have charged. Taking it put a fee in the books that the balance of
    /// the Wompi Cuenta never paid (Kappali pendings/660, 24-dic-2026).
    /// </para>
    /// </remarks>
    public async Task<ProviderPayoutState> GetPayoutStateAsync(MerchantCredentials credentials, string batchId, string currency, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(credentials);
        ArgumentException.ThrowIfNullOrWhiteSpace(batchId);

        var batch = await client.GetPayoutAsync(credentials, batchId, cancellationToken);
        var transactions = await client.GetPayoutTransactionsAsync(credentials, batchId, cancellationToken);
        var transaction = transactions.FirstOrDefault();

        var appliedAt = transaction?.AppliedAt is { } applied ? Instant.FromDateTimeOffset(applied) : (Instant?)null;

        var status = (BatchStatus: batch.Status?.Trim().ToUpperInvariant(), TransactionStatus: transaction?.Status?.Trim().ToUpperInvariant()) switch
        {
            (_, "APPROVED") => PayoutStatus.Completed,
            (_, "FAILED" or "CANCELLED") => PayoutStatus.Failed,
            ("NOT_APPROVED" or "REJECTED", _) => PayoutStatus.Failed,
            ("PENDING_APPROVAL", _) => PayoutStatus.AwaitingApproval,
            _ => PayoutStatus.Processing
        };

        var reason = status == PayoutStatus.Failed ? transaction?.FailureReason?.Text ?? batch.StatusMessage ?? batch.Status : null;

        var charges = status != PayoutStatus.Failed && transaction?.Fee is { } fee ? await ChargesOfAsync(fee, transaction.AmountInCents, currency, cancellationToken) : null;

        return new ProviderPayoutState(status, transaction?.Id, charges, appliedAt, reason);
    }

    /// <inheritdoc/>
    public async Task<Money?> GetDailyAvailableAsync(MerchantCredentials credentials, string currency, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(credentials);

        var limits = await client.GetPayoutLimitsAsync(credentials, cancellationToken);

        return limits?.Limits?.DailyAvailable is { } cents ? await FromCentsAsync(cents, currency, cancellationToken) : null;
    }

    // The catalog's code (DIAN's in Colombia) goes through the same map as the hosted page; a code already in Wompi's
    // list (CC, NIT…) passes as it is.
    private string PayoutLegalIdType(string documentType)
    {
        var code = documentType.Trim();

        return options.Value.LegalIdTypeCodes.TryGetValue(code, out var legalIdType) ? legalIdType.ToUpperInvariant() : code.ToUpperInvariant();
    }

    private async Task<PayoutCharges> ChargesOfAsync(WompiPayoutFee fee, long amountInCents, string currency, CancellationToken cancellationToken)
    {
        // Older answers of the sandbox carry the total and not every part: what the parts do not explain is tariff.
        var total = fee.TotalInCents > 0 ? fee.TotalInCents : amountInCents + fee.FeeInCents + fee.DynamicFeeInCents + fee.VatInCents + fee.GmfInCents;

        return new PayoutCharges(
            await ChargeAsync(fee.FeeInCents, currency, cancellationToken),
            await ChargeAsync(fee.DynamicFeeInCents, currency, cancellationToken),
            await ChargeAsync(fee.VatInCents, currency, cancellationToken),
            await ChargeAsync(fee.GmfInCents, currency, cancellationToken),
            await ChargeAsync(total, currency, cancellationToken));
    }

    // A charge is never left out: in a currency without cents it is rounded to its minor unit, as the bank debits it.
    private async Task<Money> ChargeAsync(long cents, string currency, CancellationToken cancellationToken)
    {
        var digits = await DecimalDigitsAsync(currency, cancellationToken);

        if (digits >= CentsDigits)
        {
            return Money.FromLong(checked(cents * Pow10(digits - CentsDigits)), currency);
        }

        return Money.FromLong((long)Math.Round(cents / (decimal)Pow10(CentsDigits - digits), MidpointRounding.AwayFromZero), currency);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The payouts credentials have no prefix: they are asked in the environment of the collection account and, when it
    /// rejects them, in the other one, only to tell the tenant that it pasted the ones of the other environment.
    /// </remarks>
    public async Task<IReadOnlyList<PayoutSourceAccountOption>> GetSourceAccountsAsync(MerchantAccountEnvironment environment, CredentialValues credentials, string currency, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(credentials);

        var accounts = await client.GetPayoutAccountsAsync(environment, credentials, cancellationToken);

        if (accounts is null)
        {
            var other = environment == MerchantAccountEnvironment.Production ? MerchantAccountEnvironment.Sandbox : MerchantAccountEnvironment.Production;

            var elsewhere = await client.GetPayoutAccountsAsync(other, credentials, cancellationToken);

            Throw(elsewhere is null ? AppErrors.PayoutsCredentialsWereRejected : AppErrors.PayoutsCredentialsAreFromOtherEnvironment);
        }

        var options = new List<PayoutSourceAccountOption>();

        foreach (var account in accounts!.Where(x => !string.IsNullOrWhiteSpace(x.Id)))
        {
            var balance = account.BalanceInCents is { } cents ? await FromCentsAsync(cents, currency, cancellationToken) : null;

            var wallet = string.Equals(account.Id, WompiAccountId, StringComparison.Ordinal);
            var kind = wallet ? PayoutsSourceAccountKind.GatewayWallet : PayoutsSourceAccountKind.BankAccount;

            // Wompi lists its own balance with a bank and a type of its own («wompi», AHORROS): they say nothing of it.
            options.Add(new PayoutSourceAccountOption(account.Id!, kind, wallet ? null : account.AccountType, wallet ? null : account.Bank?.Name, wallet ? null : PayoutsSourceAccount.MaskNumber(account.Number), StatusOf(account.Status), balance, wallet));
        }

        return options;
    }

    /// <summary>
    /// Reads the status Wompi gives a source account: <c>ACTIVE</c> pays; <c>INACTIVE</c>, <c>DISABLED</c> and
    /// <c>BLOCKED</c> do not.
    /// </summary>
    private static PayoutSourceAccountStatus StatusOf(string? status) => status?.Trim().ToUpperInvariant() switch
    {
        "ACTIVE" => PayoutSourceAccountStatus.Active,
        "INACTIVE" or "DISABLED" or "BLOCKED" => PayoutSourceAccountStatus.Inactive,
        _ => PayoutSourceAccountStatus.Unknown
    };

    /// <inheritdoc/>
    /// <remarks>
    /// <c>payout.updated</c> names the batch and the reference this service gave it (the id of the payout);
    /// <c>transaction.updated</c> names the transaction and its batch (<c>payoutId</c>). Anything else is not a payouts event.
    /// </remarks>
    public Task<ProviderPayoutNotification?> ReadPayoutNotificationAsync(string body, CancellationToken cancellationToken)
    {
        var root = WompiKeys.Parse(body);

        var name = root?.Value<string>("event");

        ProviderPayoutNotification? notification = name switch
        {
            "payout.updated" when root!.SelectToken("data.payout") is { } payout => new ProviderPayoutNotification(name, payout.Value<string>("reference"), payout.Value<string>("id"), null, payout.Value<string>("status")),
            "transaction.updated" when root!.SelectToken("data.transaction") is { } transaction && transaction["payoutId"] is not null => new ProviderPayoutNotification(name, transaction.Value<string>("reference"), transaction.Value<string>("payoutId"), transaction.Value<string>("id"), transaction.Value<string>("status")),
            _ => null
        };

        return Task.FromResult(notification);
    }

    /// <inheritdoc/>
    public bool IsAuthenticPayoutEvent(string body, string? checksumHeader, MerchantCredentials credentials)
    {
        ArgumentNullException.ThrowIfNull(credentials);

        var secret = credentials.Values.Find(WompiCredentialKeys.PayoutsEventsSecret);

        return secret is not null && WompiKeys.IsAuthenticEvent(body, secret, checksumHeader);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<PayoutBank>> GetBanksAsync(MerchantCredentials credentials, CancellationToken cancellationToken)
    {
        var banks = await client.GetBanksAsync(credentials, cancellationToken);

        return [.. banks.Where(x => !string.IsNullOrWhiteSpace(x.Id)).Select(x => new PayoutBank(x.Id!, x.Name ?? x.Id!, string.IsNullOrWhiteSpace(x.AchCode) ? null : x.AchCode.Trim()))];
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Reads <c>GET /disbursements</c>, which Wompi does not document (seen in production on 14-dec-2026, Kappali
    /// pendings/755). Only <c>APPROVED</c> is paid; its <c>updated_at</c> is when it was paid out (settlement 3942470 was
    /// created on 30-oct and approved on 11-dec, when the bank account was activated).
    /// </remarks>
    public async Task<IReadOnlyList<ProviderSettlement>> GetSettlementsAsync(MerchantCredentials credentials, Instant from, Instant until, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(credentials);

        var disbursements = await client.GetDisbursementsAsync(Require(credentials, WompiCredentialKeys.PrivateKey), UtcDay(from), UtcDay(until), cancellationToken);

        var settlements = new List<ProviderSettlement>();

        foreach (var disbursement in disbursements)
        {
            var createdAt = ParseInstant(disbursement.CreatedAt);
            var updatedAt = ParseInstant(disbursement.UpdatedAt) ?? createdAt;

            if (createdAt is null || updatedAt is null)
            {
                logger.LogWarning("Wompi listed settlement {Settlement} without readable dates; it is left for the next run.", disbursement.Id);

                continue;
            }

            settlements.Add(new ProviderSettlement(disbursement.Id.ToString(CultureInfo.InvariantCulture), disbursement.Status == "APPROVED", createdAt.Value, updatedAt.Value, disbursement.BankAccountType, LastFour(disbursement.BankAccountNumber)));
        }

        return settlements;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The list of transactions names the settlement each went out in (<c>disbursement.id</c>) and the whole amount of that
    /// settlement; the settlement itself does not say its currency, so it is the one of its transactions. They are looked for
    /// from <see cref="WompiOptions.SettlementTransactionsLookback"/> before the settlement was created.
    /// </remarks>
    public async Task<ProviderSettlementContent?> GetContentAsync(MerchantCredentials credentials, ProviderSettlement settlement, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(credentials);
        ArgumentNullException.ThrowIfNull(settlement);

        var from = settlement.CreatedAt.Minus(Duration.FromTimeSpan(options.Value.SettlementTransactionsLookback));
        var until = settlement.CreatedAt.Plus(Duration.FromDays(1));

        var transactions = (await client.GetTransactionsAsync(Require(credentials, WompiCredentialKeys.PrivateKey), UtcDay(from), UtcDay(until), cancellationToken))
            .Where(x => x.Disbursement is not null && x.Disbursement.Id.ToString(CultureInfo.InvariantCulture) == settlement.Id && !string.IsNullOrWhiteSpace(x.Id))
            .ToList();

        var currency = transactions.Select(x => x.Currency).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));

        if (transactions.Count == 0 || currency is null)
        {
            return null;
        }

        var amount = await FromCentsAsync(transactions[0].Disbursement!.AmountInCents, currency, cancellationToken);

        InfrastructureGuard.IsNull(amount, Errors.AmountCannotBeExpressedInCents);

        return new ProviderSettlementContent(amount!, [.. transactions.Select(x => new ProviderSettledTransaction(x.Id!, x.Reference))]);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// From the <c>entries</c> of <c>GET /transactions/{id}</c> (not documented): <c>PAYMENT</c> is the gross,
    /// <c>TRANSACTION_FEE</c> and <c>TRANSACTION_FEE_VAT</c> come negative, and the net is what they add up to. The real PSE
    /// of 29-oct-2026 gave 1.000.000, −96.500 and −18.335 cents: 885.165 paid out. Without entries the breakdown is not
    /// guessed: the run fails for that settlement and tries again the next day.
    /// </remarks>
    public async Task<ProviderTransactionBreakdown> GetBreakdownAsync(MerchantCredentials credentials, string transactionId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(credentials);

        var transaction = await client.GetTransactionAsync(Require(credentials, WompiCredentialKeys.PrivateKey), transactionId, cancellationToken);

        InfrastructureGuard.IsTrue(transaction.Entries is null || transaction.Entries.Count == 0 || string.IsNullOrWhiteSpace(transaction.Currency), Errors.SettlementBreakdownIsMissing);

        var entries = transaction.Entries!;
        var currency = transaction.Currency!;

        var gross = entries.Where(x => x.Concept == "PAYMENT").Sum(x => x.AmountInCents);
        var fee = -entries.Where(x => x.Concept == "TRANSACTION_FEE").Sum(x => x.AmountInCents);
        var feeTax = -entries.Where(x => x.Concept == "TRANSACTION_FEE_VAT").Sum(x => x.AmountInCents);
        var net = entries.Sum(x => x.AmountInCents);

        var amounts = new[] { gross, fee, feeTax, net };
        var converted = new List<Money>();

        foreach (var cents in amounts)
        {
            var money = await FromCentsAsync(cents, currency, cancellationToken);

            InfrastructureGuard.IsNull(money, Errors.AmountCannotBeExpressedInCents);

            converted.Add(money!);
        }

        return new ProviderTransactionBreakdown(converted[0], converted[1], converted[2], converted[3]);
    }

    private static string Require(MerchantCredentials credentials, string key)
    {
        var value = credentials.Values.Find(key);

        InfrastructureGuard.IsNullOrEmpty(value!, Errors.PaymentProviderKeyIsNotRecognized);

        return value!;
    }

    private static void Throw(Error error) => throw new CodeDesignPlusException(Layer.Application, error.GetCode(), error.GetMessage());

    /// <summary>
    /// The day of an instant for the date filters of the Wompi API (<c>from_date</c>, <c>until_date</c>), which take a day
    /// with no zone while every timestamp it returns is in UTC.
    /// </summary>
    /// <remarks>
    /// UTC on purpose, not as a fallback for the tenant zone (Kappali pendings/793): it is the contract of a third party,
    /// not a calendar day of the tenant.
    /// </remarks>
    private static LocalDate UtcDay(Instant instant) => instant.InUtc().Date;

    private static Instant? ParseInstant(string? text) => DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed)
        ? Instant.FromDateTimeOffset(parsed)
        : null;

    private static string? LastFour(string? accountNumber)
    {
        var digits = accountNumber?.Trim();

        if (string.IsNullOrEmpty(digits))
        {
            return null;
        }

        return digits.Length <= 4 ? digits : digits[^4..];
    }

    private void AddCustomerData(Dictionary<string, string?> parameters, Net.ValueObjects.User.Buyer buyer)
    {
        if (buyer is null)
        {
            return;
        }

        // A payer known only by name and document (the visitor at the front desk, pendings/665) types the email and the phone
        // on the page: an empty one would prefill nothing useful.
        if (!string.IsNullOrWhiteSpace(buyer.Email))
        {
            parameters["customer-data:email"] = buyer.Email;
        }

        parameters["customer-data:full-name"] = buyer.Name;

        // The page takes the number and its country prefix in two fields that always travel together
        // (docs/wompi/widget-checkout-web.md). Before, a phone written with its prefix was skipped and the prefix was never
        // sent, so no payer ever got the phone prefilled.
        if (WompiPhone.TrySplit(buyer.Phone, out var prefix, out var number))
        {
            parameters["customer-data:phone-number"] = number;
            parameters["customer-data:phone-number-prefix"] = prefix;
        }

        var catalogCode = buyer.TypeDocument?.Code?.Trim();

        if (!string.IsNullOrWhiteSpace(buyer.Document) && !string.IsNullOrEmpty(catalogCode) && options.Value.LegalIdTypeCodes.TryGetValue(catalogCode, out var legalIdType))
        {
            parameters["customer-data:legal-id"] = buyer.Document;
            parameters["customer-data:legal-id-type"] = legalIdType.ToUpperInvariant();
        }
    }

    /// <summary>
    /// Whether the card was credit or debit, as Wompi says it (CREDIT or DEBIT); null when it does not say it or the
    /// method is not a card. It is never guessed: the tax authority's code of a card depends on it (Kappali pendings/661).
    /// </summary>
    private static string? CardTypeOf(WompiTransaction transaction)
    {
        var cardType = transaction.PaymentMethod?.Extra?.CardType?.Trim();

        return string.IsNullOrEmpty(cardType) ? null : cardType.ToUpperInvariant();
    }

    private async Task<CollectOutcome> ToOutcomeAsync(WompiTransaction transaction, string? environment, CancellationToken cancellationToken)
    {
        var status = transaction.Status switch
        {
            "APPROVED" => PaymentStatus.Succeeded,
            "DECLINED" or "VOIDED" or "ERROR" => PaymentStatus.Failed,
            _ => PaymentStatus.Pending
        };

        Money? amount = null;

        if (transaction.AmountInCents is { } cents && !string.IsNullOrWhiteSpace(transaction.Currency))
        {
            amount = await FromCentsAsync(cents, transaction.Currency, cancellationToken);
        }

        var raw = new Dictionary<string, string?>
        {
            ["provider"] = ProviderCode,
            ["transactionId"] = transaction.Id,
            ["status"] = transaction.Status,
            ["statusMessage"] = transaction.StatusMessage,
            ["paymentMethodType"] = transaction.PaymentMethodType,
            ["cardType"] = CardTypeOf(transaction),
            ["amountInCents"] = transaction.AmountInCents?.ToString(CultureInfo.InvariantCulture),
            ["currency"] = transaction.Currency,
            ["finalizedAt"] = transaction.FinalizedAt
        };

        if (environment is not null)
        {
            raw["environment"] = environment;
        }

        return new CollectOutcome(status, transaction.Id, amount, transaction.PaymentMethodType, raw)
        {
            CardType = CardTypeOf(transaction),
            FailureReason = FailureReasonOf(transaction.Status),
            ProviderMessage = transaction.StatusMessage,
            RetryableUntil = RetryableUntil(transaction)
        };
    }

    /// <summary>
    /// Until when the hosted page lets the payer retry after this transaction (docs/wompi/reintento-de-pago.md): only after a
    /// declined attempt or an error, counted from when it was finalized or, without that, from when it was created.
    /// </summary>
    /// <remarks>
    /// A voided transaction opens no retry. Without a readable moment the retry is counted from now: the window must never be
    /// skipped because a date came in another format.
    /// </remarks>
    private Instant? RetryableUntil(WompiTransaction transaction)
    {
        if (transaction.Status is not ("DECLINED" or "ERROR"))
        {
            return null;
        }

        var failedAt = transaction.FinalizedAt ?? transaction.CreatedAt;

        var moment = DateTimeOffset.TryParse(failedAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed)
            ? Instant.FromDateTimeOffset(parsed)
            : SystemClock.Instance.GetCurrentInstant();

        return moment + Duration.FromTimeSpan(options.Value.CheckoutRetryWindow);
    }

    /// <summary>
    /// Translates the final statuses of a Wompi transaction that are not an approval (pendings/622).
    /// </summary>
    /// <remarks>
    /// Wompi has no status of its own for a lapsed session: a page that expires leaves no transaction, and the platform
    /// closes the payment as <see cref="PaymentFailureReason.Expired"/> by itself.
    /// </remarks>
    private static PaymentFailureReason FailureReasonOf(string? status) => status switch
    {
        "DECLINED" => PaymentFailureReason.Declined,
        "VOIDED" => PaymentFailureReason.Voided,
        "ERROR" => PaymentFailureReason.ProviderError,
        _ => PaymentFailureReason.None
    };

    private async Task<long> ToCentsAsync(Money money, CancellationToken cancellationToken)
    {
        var digits = await DecimalDigitsAsync(money.Currency, cancellationToken);

        if (digits <= CentsDigits)
        {
            return checked(money.Amount * Pow10(CentsDigits - digits));
        }

        var divisor = Pow10(digits - CentsDigits);

        InfrastructureGuard.IsTrue(money.Amount % divisor != 0, Errors.AmountCannotBeExpressedInCents);

        return money.Amount / divisor;
    }

    private async Task<Money?> FromCentsAsync(long cents, string currency, CancellationToken cancellationToken)
    {
        var digits = await DecimalDigitsAsync(currency, cancellationToken);

        if (digits >= CentsDigits)
        {
            return Money.FromLong(checked(cents * Pow10(digits - CentsDigits)), currency);
        }

        var divisor = Pow10(CentsDigits - digits);

        if (cents % divisor != 0)
        {
            logger.LogWarning("Wompi reported {Cents} cents of {Currency}, which is not a whole minor unit; the captured amount is left out.", cents, currency);

            return null;
        }

        return Money.FromLong(cents / divisor, currency);
    }

    private async Task<int> DecimalDigitsAsync(string currency, CancellationToken cancellationToken)
    {
        var response = await currencyGrpc.GetCurrencyAsync(new GetCurrencyRequest { Code = currency }, cancellationToken);

        return response.DecimalDigits;
    }

    private static long Pow10(int exponent)
    {
        var result = 1L;

        for (var i = 0; i < exponent; i++)
        {
            result *= 10;
        }

        return result;
    }
}
