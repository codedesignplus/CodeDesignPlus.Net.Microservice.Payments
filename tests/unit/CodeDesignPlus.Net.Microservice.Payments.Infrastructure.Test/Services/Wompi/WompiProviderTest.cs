using CodeDesignPlus.Net.gRpc.Clients.Abstractions;
using CodeDesignPlus.Net.gRpc.Clients.Services.Currencies;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services.Wompi;
using CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Services.Wompi.Models;
using CodeDesignPlus.Net.ValueObjects.Financial;
using CodeDesignPlus.Net.ValueObjects.User;
using Microsoft.AspNetCore.WebUtilities;

using AppErrors = CodeDesignPlus.Net.Microservice.Payments.Application.Errors;

namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Test.Services.Wompi;

/// <summary>
/// The Wompi adapter against a fake Wompi: no test here reaches the sandbox.
/// </summary>
public class WompiProviderTest
{
    private static readonly Guid PaymentId = Guid.Parse("aa000000-0000-4000-8000-000000000001");

    private readonly Mock<IWompiClient> client = new();
    private readonly Mock<ICurrencyGrpc> currencies = new();

    private readonly MerchantCredentials credentials = WompiCredentials.Of(MerchantAccountEnvironment.Sandbox, WompiCredentials.Values("pub_test_tenant", "prv_test_tenant", "test_events_secret", "test_integrity_secret"));

    public WompiProviderTest()
    {
        UseDecimalDigits(2);
    }

    [Fact]
    public async Task CreateCheckoutAsync_Payment_SignsTheHostedPageWithTheAccountIntegritySecret()
    {
        // Arrange
        var expiresAt = Instant.FromUtc(2026, 10, 28, 20, 0);

        // Act
        var session = await Provider().CreateCheckoutAsync(Payment(), credentials, new Uri("https://www.example.com/return"), expiresAt, CancellationToken.None);

        // Assert
        var query = QueryHelpers.ParseQuery(session.RedirectUrl.Query);
        Assert.Equal(
            ("pub_test_tenant", "COP", "11900000", PaymentId.ToString(), "2026-10-28T20:00:00.000Z", "https://www.example.com/return", WompiKeys.IntegritySignature(PaymentId.ToString(), 11_900_000L, "COP", "2026-10-28T20:00:00.000Z", "test_integrity_secret")),
            (query["public-key"].ToString(), query["currency"].ToString(), query["amount-in-cents"].ToString(), query["reference"].ToString(), query["expiration-time"].ToString(), query["redirect-url"].ToString(), query["signature:integrity"].ToString()));
    }

    [Fact]
    public async Task CreateCheckoutAsync_VisitorWithoutEmailNorPhone_LeavesThemForThePage()
    {
        // Arrange: a visitor paying at the front desk is known only by name and document (pendings/665).
        var payment = Payment(phone: "", email: "");

        // Act
        var session = await Provider().CreateCheckoutAsync(payment, credentials, new Uri("https://www.example.com/return"), Instant.FromUtc(2026, 10, 28, 20, 0), CancellationToken.None);

        // Assert
        var query = QueryHelpers.ParseQuery(session.RedirectUrl.Query);

        Assert.Equal((false, false, "Ana Restrepo", "1020304050"), (query.ContainsKey("customer-data:email"), query.ContainsKey("customer-data:phone-number"), query["customer-data:full-name"].ToString(), query["customer-data:legal-id"].ToString()));
    }

    [Fact]
    public async Task CreateCheckoutAsync_PayerWithEmailAndPhone_PrefillsThem()
    {
        // Act
        var session = await Provider().CreateCheckoutAsync(Payment(), credentials, new Uri("https://www.example.com/return"), Instant.FromUtc(2026, 10, 28, 20, 0), CancellationToken.None);

        // Assert
        var query = QueryHelpers.ParseQuery(session.RedirectUrl.Query);

        Assert.Equal(("ana@example.com", "3001112233", "+57"), (query["customer-data:email"].ToString(), query["customer-data:phone-number"].ToString(), query["customer-data:phone-number-prefix"].ToString()));
    }

    /// <summary>
    /// A phone without its country prefix cannot be split without guessing the country: neither field is sent, because they
    /// always travel together, and the payer types it on the page.
    /// </summary>
    [Fact]
    public async Task CreateCheckoutAsync_PhoneWithoutPrefix_LeavesItForThePage()
    {
        // Act
        var session = await Provider().CreateCheckoutAsync(Payment(phone: "3001112233"), credentials, new Uri("https://www.example.com/return"), Instant.FromUtc(2026, 10, 28, 20, 0), CancellationToken.None);

        // Assert
        var query = QueryHelpers.ParseQuery(session.RedirectUrl.Query);
        Assert.Equal((false, false), (query.ContainsKey("customer-data:phone-number"), query.ContainsKey("customer-data:phone-number-prefix")));
    }

    [Theory]
    [InlineData("+573105550170", "+57", "3105550170")]
    [InlineData("+57 310 555 0170", "+57", "3105550170")]
    [InlineData("+14155552671", "+1", "4155552671")]
    [InlineData("+525512345678", "+52", "5512345678")]
    public void TrySplit_InternationalPhone_GivesPrefixAndNationalNumber(string phone, string prefix, string number)
    {
        // Act
        var split = WompiPhone.TrySplit(phone, out var actualPrefix, out var actualNumber);

        // Assert
        Assert.Equal((true, prefix, number), (split, actualPrefix, actualNumber));
    }

    [Fact]
    public async Task CreateCheckoutAsync_CurrencyWithoutDecimals_ConvertsToCents()
    {
        // Arrange: a currency kept in whole units still goes to Wompi in cents.
        UseDecimalDigits(0);
        var payment = Payment(100_000L, 19_000L);

        // Act
        var session = await Provider().CreateCheckoutAsync(payment, credentials, new Uri("https://www.example.com/return"), Instant.FromUtc(2026, 10, 28, 20, 0), CancellationToken.None);

        // Assert
        Assert.Equal("11900000", QueryHelpers.ParseQuery(session.RedirectUrl.Query)["amount-in-cents"].ToString());
    }

    [Fact]
    public async Task CreateCheckoutAsync_BuyerWithDocument_PrefillsThePage()
    {
        // Act
        var session = await Provider().CreateCheckoutAsync(Payment(), credentials, new Uri("https://www.example.com/return"), Instant.FromUtc(2026, 10, 28, 20, 0), CancellationToken.None);

        // Assert
        var query = QueryHelpers.ParseQuery(session.RedirectUrl.Query);
        Assert.Equal(("ana@example.com", "Ana Restrepo", "3001112233", "1020304050", "CC"), (query["customer-data:email"].ToString(), query["customer-data:full-name"].ToString(), query["customer-data:phone-number"].ToString(), query["customer-data:legal-id"].ToString(), query["customer-data:legal-id-type"].ToString()));
    }

    [Fact]
    public async Task CreateCheckoutAsync_BuyerWithAnUnmappedType_DoesNotPrefillTheDocument()
    {
        // Act: 42 is the DIAN code of a foreign id, which Wompi's page has no type for.
        var session = await Provider().CreateCheckoutAsync(Payment(typeCode: "42"), credentials, new Uri("https://www.example.com/return"), Instant.FromUtc(2026, 10, 28, 20, 0), CancellationToken.None);

        // Assert
        var query = QueryHelpers.ParseQuery(session.RedirectUrl.Query);
        Assert.False(query.ContainsKey("customer-data:legal-id-type") || query.ContainsKey("customer-data:legal-id"));
    }

    [Fact]
    public async Task CreateCheckoutAsync_Url_CarriesNoSecret()
    {
        // Act
        var session = await Provider().CreateCheckoutAsync(Payment(), credentials, new Uri("https://www.example.com/return"), Instant.FromUtc(2026, 10, 28, 20, 0), CancellationToken.None);

        // Assert
        var url = session.RedirectUrl.ToString();
        Assert.False(url.Contains("test_integrity_secret", StringComparison.Ordinal) || url.Contains("prv_test_tenant", StringComparison.Ordinal) || url.Contains("test_events_secret", StringComparison.Ordinal), url);
    }

    [Theory]
    [InlineData("APPROVED", PaymentStatus.Succeeded)]
    [InlineData("DECLINED", PaymentStatus.Failed)]
    [InlineData("VOIDED", PaymentStatus.Failed)]
    [InlineData("ERROR", PaymentStatus.Failed)]
    [InlineData("PENDING", PaymentStatus.Pending)]
    public async Task ReadNotificationAsync_TransactionUpdated_NormalizesTheStatus(string wompiStatus, PaymentStatus expected)
    {
        // Act
        var notification = await Provider().ReadNotificationAsync(Event(wompiStatus), CancellationToken.None);

        // Assert
        Assert.Equal(expected, notification!.Outcome.Status);
    }

    [Theory]
    [InlineData("DECLINED", PaymentFailureReason.Declined)]
    [InlineData("VOIDED", PaymentFailureReason.Voided)]
    [InlineData("ERROR", PaymentFailureReason.ProviderError)]
    [InlineData("APPROVED", PaymentFailureReason.None)]
    [InlineData("PENDING", PaymentFailureReason.None)]
    public async Task ReadNotificationAsync_TransactionUpdated_TranslatesTheFailureReason(string wompiStatus, PaymentFailureReason expected)
    {
        // Act
        var notification = await Provider().ReadNotificationAsync(Event(wompiStatus), CancellationToken.None);

        // Assert
        Assert.Equal(expected, notification!.Outcome.FailureReason);
    }

    [Fact]
    public async Task ReadNotificationAsync_Declined_KeepsTheBankMessageAsItCame()
    {
        // Act
        var notification = await Provider().ReadNotificationAsync(Event("DECLINED"), CancellationToken.None);

        // Assert
        Assert.Equal("Fondos insuficientes", notification!.Outcome.ProviderMessage);
    }

    [Fact]
    public async Task ReadNotificationAsync_Approved_ReportsTheAmountInMinorUnits()
    {
        // Arrange
        UseDecimalDigits(0);

        // Act
        var notification = await Provider().ReadNotificationAsync(Event("APPROVED"), CancellationToken.None);

        // Assert
        Assert.Equal((PaymentId.ToString(), 119_000L, "COP", "CARD", "1234-1610641025-49201"), (notification!.Reference, notification.Outcome.Amount!.Amount, notification.Outcome.Amount.Currency, notification.Outcome.PaymentMethodType, notification.Outcome.TransactionId));
    }

    /// <summary>
    /// Wompi says in the payment method whether the card was credit or debit; it travels as it came, in capitals (Kappali
    /// pendings/661).
    /// </summary>
    [Fact]
    public async Task ReadNotificationAsync_CardWithType_ReportsTheCardType()
    {
        // Arrange
        var body = Event("APPROVED").Replace("\"payment_method_type\": \"CARD\",", "\"payment_method_type\": \"CARD\", \"payment_method\": { \"type\": \"CARD\", \"extra\": { \"brand\": \"VISA\", \"card_type\": \"credit\" } },", StringComparison.Ordinal);

        // Act
        var notification = await Provider().ReadNotificationAsync(body, CancellationToken.None);

        // Assert
        Assert.Equal(("CREDIT", "CREDIT"), (notification!.Outcome.CardType, notification.Outcome.Raw["cardType"]));
    }

    /// <summary>
    /// Wompi does not always say the card type: absent is unknown, never credit.
    /// </summary>
    [Fact]
    public async Task ReadNotificationAsync_CardWithoutType_ReportsNoCardType()
    {
        // Act
        var notification = await Provider().ReadNotificationAsync(Event("APPROVED"), CancellationToken.None);

        // Assert
        Assert.Null(notification!.Outcome.CardType);
    }

    [Fact]
    public async Task ReadNotificationAsync_PayoutEvent_IsNotACollectionEvent()
    {
        // Act
        var notification = await Provider().ReadNotificationAsync(Event("APPROVED").Replace("transaction.updated", "payout.updated", StringComparison.Ordinal), CancellationToken.None);

        // Assert
        Assert.Null(notification);
    }

    [Fact]
    public async Task ReadRefundNotificationAsync_RefundDeclined_NormalizesItWithItsReason()
    {
        // Arrange: the example of docs/wompi/reembolsos.md.
        const string body = "{\"event\":\"refund.updated\",\"data\":{\"refund\":{\"refund_id\":\"COa7Bk9m1\",\"transaction_id\":\"1292-1602113476-10985\",\"status\":\"DECLINED\",\"amount_in_cents\":50000,\"currency\":\"COP\",\"reference\":\"ORDER-2024-001\",\"code\":\"REFUND_DECLINED\",\"message\":\"El procesador rechazó el reembolso\"}},\"environment\":\"prod\",\"timestamp\":1530291411}";

        // Act
        var refund = await Provider().ReadRefundNotificationAsync(body, CancellationToken.None);

        // Assert
        Assert.Equal(("COa7Bk9m1", "1292-1602113476-10985", RefundStatus.Declined, 50_000L, "REFUND_DECLINED"), (refund!.RefundId, refund.TransactionId, refund.Status, refund.Amount!.Amount, refund.Code));
    }

    [Fact]
    public async Task ReadRefundNotificationAsync_TransactionEvent_IsNotARefund()
    {
        // Act
        var refund = await Provider().ReadRefundNotificationAsync(Event("APPROVED"), CancellationToken.None);

        // Assert
        Assert.Null(refund);
    }

    [Fact]
    public async Task GetOutcomeAsync_DeclinedThenApproved_TheApprovedWins()
    {
        // Arrange: a payer declined on the page can try again with the same reference.
        client.Setup(x => x.GetTransactionsByReferenceAsync("prv_test_tenant", PaymentId.ToString(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Transaction("tx-2", "DECLINED", "2026-10-28T19:50:00.000Z"), Transaction("tx-1", "APPROVED", "2026-10-28T19:46:00.000Z")]);

        // Act
        var outcome = await Provider().GetOutcomeAsync(Payment(), credentials, CancellationToken.None);

        // Assert
        Assert.Equal(("tx-1", PaymentStatus.Succeeded), (outcome!.TransactionId, outcome.Status));
    }

    [Theory]
    [InlineData("DECLINED")]
    [InlineData("ERROR")]
    [InlineData("VOIDED")]
    public async Task GetOutcomeAsync_FailedAttemptAMinuteAgo_ClosesThePaymentAsFailed(string status)
    {
        // Arrange: the attempt is reported as it is, failed; whether the payment waits for a retry is decided with
        // RetryableUntil (pendings/622).
        UseLatest(status, TimeSpan.FromMinutes(1));

        // Act
        var outcome = await Provider().GetOutcomeAsync(Payment(), credentials, CancellationToken.None);

        // Assert
        Assert.Equal((PaymentStatus.Failed, true), (outcome!.Status, outcome.IsFinal));
    }

    [Theory]
    [InlineData("DECLINED")]
    [InlineData("ERROR")]
    public async Task GetOutcomeAsync_FailedAttempt_IsRetryableForThreeMinutesFromItsEnd(string status)
    {
        // Arrange
        UseLatest(status, TimeSpan.FromMinutes(1));

        // Act
        var outcome = await Provider().GetOutcomeAsync(Payment(), credentials, CancellationToken.None);

        // Assert
        var remaining = outcome!.RetryableUntil!.Value - SystemClock.Instance.GetCurrentInstant();

        Assert.InRange(remaining.TotalSeconds, 115, 121);
    }

    [Fact]
    public async Task GetOutcomeAsync_Voided_OpensNoRetry()
    {
        // Arrange
        UseLatest("VOIDED", TimeSpan.FromMinutes(1));

        // Act
        var outcome = await Provider().GetOutcomeAsync(Payment(), credentials, CancellationToken.None);

        // Assert
        Assert.Null(outcome!.RetryableUntil);
    }

    private void UseLatest(string status, TimeSpan finalizedAgo)
    {
        var finalizedAt = (SystemClock.Instance.GetCurrentInstant() - Duration.FromTimeSpan(finalizedAgo)).ToString("uuuu-MM-dd'T'HH:mm:ss.fff'Z'", System.Globalization.CultureInfo.InvariantCulture);
        var transaction = Transaction("tx-9", status, finalizedAt);

        transaction.FinalizedAt = finalizedAt;

        client.Setup(x => x.GetTransactionsByReferenceAsync("prv_test_tenant", PaymentId.ToString(), It.IsAny<CancellationToken>())).ReturnsAsync([transaction]);
    }

    [Fact]
    public async Task GetOutcomeAsync_NoTransactionYet_IsNull()
    {
        // Arrange
        client.Setup(x => x.GetTransactionsByReferenceAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);

        // Act
        var outcome = await Provider().GetOutcomeAsync(Payment(), credentials, CancellationToken.None);

        // Assert
        Assert.Null(outcome);
    }

    [Fact]
    public async Task ValidateAsync_KeysOfDifferentEnvironments_AreRejectedWithoutCallingWompi()
    {
        // Act
        var validation = await Provider().ValidateAsync(WompiCredentials.Values("pub_test_tenant", "prv_prod_tenant", "e", "i"), CancellationToken.None);

        // Assert
        Assert.False(validation.IsValid);
        client.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ValidateAsync_UnknownPublicKey_IsRejected()
    {
        // Arrange
        client.Setup(x => x.GetMerchantAsync("pub_test_tenant", It.IsAny<CancellationToken>())).ReturnsAsync((WompiMerchant?)null);

        // Act
        var validation = await Provider().ValidateAsync(credentials.Values, CancellationToken.None);

        // Assert
        Assert.False(validation.IsValid);
    }

    [Fact]
    public async Task ValidateAsync_PrivateKeyNotAccepted_IsRejected()
    {
        // Arrange
        client.Setup(x => x.GetMerchantAsync("pub_test_tenant", It.IsAny<CancellationToken>())).ReturnsAsync(new WompiMerchant { Name = "Comercio", Active = true });
        client.Setup(x => x.IsPrivateKeyAcceptedAsync("prv_test_tenant", It.IsAny<CancellationToken>())).ReturnsAsync(false);

        // Act
        var validation = await Provider().ValidateAsync(credentials.Values, CancellationToken.None);

        // Assert
        Assert.False(validation.IsValid);
    }

    [Fact]
    public async Task ValidateAsync_KeysAccepted_ReportsEnvironmentAndMerchant()
    {
        // Arrange
        client.Setup(x => x.GetMerchantAsync("pub_test_tenant", It.IsAny<CancellationToken>())).ReturnsAsync(new WompiMerchant { Name = "Comercio", LegalName = "Comercio SAS", Active = true });
        client.Setup(x => x.IsPrivateKeyAcceptedAsync("prv_test_tenant", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        var validation = await Provider().ValidateAsync(credentials.Values, CancellationToken.None);

        // Assert
        Assert.Equal((true, MerchantAccountEnvironment.Sandbox, "Comercio SAS"), (validation.IsValid, validation.Environment, validation.MerchantName));
    }

    [Theory]
    [InlineData("prod_events_secret", "test_integrity_secret")]
    [InlineData("test_events_secret", "prod_integrity_secret")]
    [InlineData("events_without_prefix", "test_integrity_secret")]
    [InlineData("test_events_secret", "integrity_without_prefix")]
    public async Task ValidateAsync_SecretsOfAnotherEnvironment_AreRejectedWithoutCallingWompi(string eventsSecret, string integritySecret)
    {
        // Act
        var validation = await Provider().ValidateAsync(WompiCredentials.Values("pub_test_tenant", "prv_test_tenant", eventsSecret, integritySecret), CancellationToken.None);

        // Assert
        Assert.Equal((false, AppErrors.MerchantSecretsEnvironmentMismatch.Code), (validation.IsValid, validation.Reason?.Code));
        client.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ValidateAsync_FourLiveKeys_ReportProduction()
    {
        // Arrange
        client.Setup(x => x.GetMerchantAsync("pub_prod_tenant", It.IsAny<CancellationToken>())).ReturnsAsync(new WompiMerchant { Name = "Comercio", LegalName = "Comercio SAS", Active = true });
        client.Setup(x => x.IsPrivateKeyAcceptedAsync("prv_prod_tenant", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        var validation = await Provider().ValidateAsync(WompiCredentials.Values("pub_prod_tenant", "prv_prod_tenant", "prod_events_secret", "prod_integrity_secret"), CancellationToken.None);

        // Assert
        Assert.Equal((true, MerchantAccountEnvironment.Production), (validation.IsValid, validation.Environment));
    }

    [Fact]
    public async Task GetPayoutStateAsync_TransactionApproved_IsCompletedWithTheChargesWompiReported()
    {
        // Arrange
        UsePayout("TOTAL_PAYMENT", new WompiPayoutTransactionState { Id = "trx-1", Status = "APPROVED", AmountInCents = 50_000_000L, AppliedAt = DateTimeOffset.Parse("2026-12-22T15:00:00Z"), Fee = new WompiPayoutFee { FeeInCents = 184_900L, DynamicFeeInCents = 200_000L, VatInCents = 73_131L, GmfInCents = 205_832L, TotalInCents = 50_663_863L } });

        // Act
        var state = await Provider().GetPayoutStateAsync(PayoutsCredentials(), "batch-1", "COP", CancellationToken.None);

        // Assert
        Assert.Equal((PayoutStatus.Completed, "trx-1", 663_863L, 205_832L, Instant.FromUtc(2026, 12, 22, 15, 0)), (state.Status, state.TransactionId, state.Charges!.ChargesAmount(), state.Charges.TransactionTax.Amount, state.AppliedAt!.Value));
    }

    [Fact]
    public async Task GetPayoutStateAsync_BatchWaitingForTheApprover_IsAwaitingApproval()
    {
        // Arrange
        UsePayout("PENDING_APPROVAL", new WompiPayoutTransactionState { Id = "trx-1", Status = "PENDING", AmountInCents = 50_000_000L });

        // Act
        var state = await Provider().GetPayoutStateAsync(PayoutsCredentials(), "batch-1", "COP", CancellationToken.None);

        // Assert
        Assert.Equal(PayoutStatus.AwaitingApproval, state.Status);
    }

    [Fact]
    public async Task GetPayoutStateAsync_BatchNotApproved_IsFailedWithWompiStatus()
    {
        // Arrange
        UsePayout("NOT_APPROVED", new WompiPayoutTransactionState { Id = "trx-1", Status = "PENDING", AmountInCents = 50_000_000L });

        // Act
        var state = await Provider().GetPayoutStateAsync(PayoutsCredentials(), "batch-1", "COP", CancellationToken.None);

        // Assert
        Assert.Equal((PayoutStatus.Failed, "NOT_APPROVED"), (state.Status, state.FailureReason));
    }

    [Fact]
    public async Task GetPayoutStateAsync_BatchRejectedAndTransactionFailed_IsFailedWithTheBankReasonAndNoCharges()
    {
        // Arrange: the batch of 24-dic-2026, «Error al procesar» with its only transaction «Rechazado». Its fee is what Wompi
        // would have charged: the balance of the Wompi Cuenta did not move.
        UsePayout("REJECTED", new WompiPayoutTransactionState { Id = "trx-1", Status = "FAILED", AmountInCents = 20_833L, Fee = new WompiPayoutFee { FeeInCents = 184_900L, DynamicFeeInCents = 84L, VatInCents = 35_147L, TotalInCents = 240_964L }, FailureReason = new WompiPayoutFailureReason("C01", "El número de identificación no coincide con el de la cuenta indicada") });

        // Act
        var state = await Provider().GetPayoutStateAsync(PayoutsCredentials(), "batch-1", "COP", CancellationToken.None);

        // Assert
        Assert.Equal((PayoutStatus.Failed, "El número de identificación no coincide con el de la cuenta indicada", true), (state.Status, state.FailureReason, state.Charges is null));
    }

    [Fact]
    public async Task SubmitAsync_RepeatedIdempotencyKey_FindsTheBatchByItsReference()
    {
        // Arrange
        client.Setup(x => x.CreatePayoutAsync(It.IsAny<MerchantCredentials>(), It.IsAny<WompiPayoutRequest>(), PaymentId.ToString(), It.IsAny<CancellationToken>())).ReturnsAsync(new WompiPayoutCreation(null, true, null));
        client.Setup(x => x.GetPayoutTransactionsByReferenceAsync(It.IsAny<MerchantCredentials>(), PaymentId.ToString(), It.IsAny<CancellationToken>())).ReturnsAsync([new WompiPayoutTransactionState { Id = "trx-1", Payout = new WompiPayout { Id = "batch-1" } }]);

        // Act
        var submission = await Provider().SubmitAsync(PayoutOrder(), PayoutsCredentials(), CancellationToken.None);

        // Assert
        Assert.Equal("batch-1", submission.BatchId);
    }

    [Fact]
    public async Task SubmitAsync_Supplier_SendsWompiCodesForDocumentAccountAndPersonType()
    {
        // Arrange
        WompiPayoutRequest? sent = null;
        client.Setup(x => x.CreatePayoutAsync(It.IsAny<MerchantCredentials>(), It.IsAny<WompiPayoutRequest>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).Callback<MerchantCredentials, WompiPayoutRequest, string, CancellationToken>((_, request, _, _) => sent = request).ReturnsAsync(new WompiPayoutCreation("batch-1", false, null));

        // Act
        await Provider().SubmitAsync(PayoutOrder(), PayoutsCredentials(), CancellationToken.None);

        // Assert
        var transaction = sent!.Transactions.Single();
        Assert.Equal(("NIT", "CORRIENTE", "JURIDICA", 50_000_000L, PaymentId.ToString()), (transaction.LegalIdType, transaction.AccountType, transaction.PersonType, transaction.Amount, transaction.Reference));
    }

    private void UsePayout(string batchStatus, WompiPayoutTransactionState transaction)
    {
        client.Setup(x => x.GetPayoutAsync(It.IsAny<MerchantCredentials>(), "batch-1", It.IsAny<CancellationToken>())).ReturnsAsync(new WompiPayout { Id = "batch-1", Status = batchStatus });
        client.Setup(x => x.GetPayoutTransactionsAsync(It.IsAny<MerchantCredentials>(), "batch-1", It.IsAny<CancellationToken>())).ReturnsAsync([transaction]);
    }

    private static MerchantCredentials PayoutsCredentials() => WompiCredentials.Of(MerchantAccountEnvironment.Sandbox, WompiCredentials.Values("pub_test_tenant", "prv_test_tenant", "test_events_secret", "test_integrity_secret", "principal", "api-key", "payouts-events"), "WOMPI_ACCOUNT");

    private static PayoutOrder PayoutOrder() => new(PaymentId, Money.FromLong(500_000_00L, "COP"), new PayoutBeneficiaryAccount("31", "900123456", "bank-1", AccountType.Checking, "123456789", "Aseo SAS", true, null));

    private WompiProvider Provider()
    {
        var options = Options.Create(new WompiOptions
        {
            CheckoutUrl = new Uri("https://checkout.wompi.co/p/"),
            LegalIdTypeCodes = new(StringComparer.OrdinalIgnoreCase) { ["13"] = "CC", ["31"] = "NIT" }
        });

        return new WompiProvider(client.Object, currencies.Object, options, Mock.Of<ILogger<WompiProvider>>());
    }

    private void UseDecimalDigits(short digits)
    {
        currencies.Setup(x => x.GetCurrencyAsync(It.IsAny<GetCurrencyRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Currency.Create(Guid.NewGuid(), "Peso colombiano", "COP", "$", digits, 170));
    }

    private static PaymentAggregate Payment(long subTotal = 10_000_000L, long tax = 1_900_000L, string phone = "+573001112233", string email = "ana@example.com", string typeCode = "13")
    {
        var buyer = Buyer.CreateWithoutShipping(Guid.NewGuid(), "Ana Restrepo", phone, email, TypeDocument.Create(typeCode, "Cedula de ciudadania"), "1020304050");

        return PaymentAggregate.Create(PaymentId, "Invoicing", Guid.NewGuid(), Money.FromLong(subTotal, "COP"), Money.FromLong(tax, "COP"), Money.FromLong(subTotal + tax, "COP"), buyer, "Cuota de administración", "Wompi", false, Guid.NewGuid(), Guid.NewGuid());
    }

    private static WompiTransaction Transaction(string id, string status, string createdAt) => new() { Id = id, Status = status, CreatedAt = createdAt, AmountInCents = 11_900_000L, Currency = "COP", Reference = PaymentId.ToString(), PaymentMethodType = "PSE" };

    private static string Event(string status) => $$"""
        {
          "event": "transaction.updated",
          "data": {
            "transaction": {
              "id": "1234-1610641025-49201",
              "amount_in_cents": 11900000,
              "reference": "{{PaymentId}}",
              "currency": "COP",
              "payment_method_type": "CARD",
              "status": "{{status}}",
              "status_message": "Fondos insuficientes"
            }
          },
          "environment": "test",
          "signature": { "properties": ["transaction.id", "transaction.status", "transaction.amount_in_cents"], "checksum": "x" },
          "timestamp": 1530291411
        }
        """;
}
