using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Gateways;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Services;
using CodeDesignPlus.Net.Microservice.Payments.Application.Test.Common;
using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using CodeDesignPlus.Net.ValueObjects.Financial;
using Xunit;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Test.Payout;

/// <summary>
/// A payout is quoted with the catalog's tariff and the tax on the movement, and blocked when the source account or the
/// daily limit of the gateway does not cover the total (pendings/660, B2.2).
/// </summary>
public class PayoutQuoterTest
{
    // $ 500.000 to the supplier: tariff 0,4 % ($ 2.000) + $ 1.849, VAT 19 % ($ 731,31), 4×1000 over what is debited.
    private static readonly Money Amount = Money.FromLong(50_000_000L, "COP");
    private const long ExpectedTotal = 50_659_863L;

    private readonly Mock<IPayoutProvider> gateway = new();
    private readonly Mock<IPayoutConnections> connections = new();
    private readonly Mock<IBeneficiaryRepository> beneficiaries = new();
    private readonly Mock<IGatewayBanks> gatewayBanks = new();

    public PayoutQuoterTest()
    {
        gateway.SetupGet(x => x.Code).Returns("Wompi");
        connections.Setup(x => x.FindAsync(TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(new PayoutConnection(TestData.ActiveAccount("WOMPI_ACCOUNT"), TestData.Credentials() with { PayoutsSourceAccountId = "WOMPI_ACCOUNT" }, gateway.Object));

        UseBalance(ExpectedTotal);
        UseDailyAvailable(ExpectedTotal);
    }

    [Fact]
    public async Task QuoteAsync_EnoughMoney_EstimatesTheTariffItsTaxAndTheTaxOnTheMovement()
    {
        // Act
        var quote = await Quoter().QuoteAsync(TestData.Tenant, Amount, null, CancellationToken.None);

        // Assert
        Assert.Equal((PayoutRejection.None, 384_900L, 73_131L, 201_832L, ExpectedTotal), (quote.Rejection, quote.Fee.Amount, quote.FeeTax.Amount, quote.TransactionTax.Amount, quote.Total.Amount));
    }

    [Fact]
    public async Task QuoteAsync_SourceAccountOnePesoShort_IsBlocked()
    {
        // Arrange
        UseBalance(ExpectedTotal - 100);

        // Act
        var quote = await Quoter().QuoteAsync(TestData.Tenant, Amount, null, CancellationToken.None);

        // Assert
        Assert.Equal((PayoutRejection.InsufficientGatewayBalance, Errors.PayoutGatewayBalanceIsInsufficient.Code), (quote.Rejection, quote.Error?.Code));
    }

    [Fact]
    public async Task QuoteAsync_DailyLimitShort_IsBlocked()
    {
        // Arrange
        UseDailyAvailable(ExpectedTotal - 100);

        // Act
        var quote = await Quoter().QuoteAsync(TestData.Tenant, Amount, null, CancellationToken.None);

        // Assert
        Assert.Equal(PayoutRejection.DailyLimitExceeded, quote.Rejection);
    }

    [Fact]
    public async Task QuoteAsync_BelowTheGatewayMinimum_IsBlocked()
    {
        // Act
        var quote = await Quoter().QuoteAsync(TestData.Tenant, Money.FromLong(50L, "COP"), null, CancellationToken.None);

        // Assert
        Assert.Equal(PayoutRejection.BelowMinimum, quote.Rejection);
    }

    [Fact]
    public async Task QuoteAsync_BeneficiaryAtABankTheGatewayPays_IsQuoted()
    {
        // Arrange: the beneficiary stores the ACH code of the catalog, never the gateway's id (pendings/809).
        var beneficiaryId = UseBeneficiary("1007");
        gatewayBanks.Setup(x => x.FindAsync(It.IsAny<PayoutConnection>(), "1007", It.IsAny<CancellationToken>())).ReturnsAsync(new PayoutBank("fe0dc841-bancolombia", "Bancolombia", "1007"));

        // Act
        var quote = await Quoter().QuoteAsync(TestData.Tenant, Amount, beneficiaryId, CancellationToken.None);

        // Assert
        Assert.Equal(PayoutRejection.None, quote.Rejection);
    }

    [Fact]
    public async Task QuoteAsync_BeneficiaryAtABankTheGatewayDoesNotPay_IsRejectedSayingWhy()
    {
        // Arrange
        var beneficiaryId = UseBeneficiary("1047");
        gatewayBanks.Setup(x => x.FindAsync(It.IsAny<PayoutConnection>(), "1047", It.IsAny<CancellationToken>())).ReturnsAsync((PayoutBank?)null);

        // Act
        var quote = await Quoter().QuoteAsync(TestData.Tenant, Amount, beneficiaryId, CancellationToken.None);

        // Assert
        Assert.Equal((PayoutRejection.BeneficiaryNotFound, Errors.BeneficiaryBankIsNotPaidByGateway.Code), (quote.Rejection, quote.Error?.Code));
    }

    [Fact]
    public async Task QuoteAsync_DeactivatedBeneficiary_CannotBePaidThroughTheGateway()
    {
        // Arrange
        var beneficiaryId = Guid.NewGuid();
        var beneficiary = BeneficiaryAggregate.Create(beneficiaryId, TestData.Tenant, null, TestData.BankAccount("NIT", "900123456", "Aseo SAS"));
        beneficiary.Deactivate();
        beneficiaries.Setup(x => x.FindAsync<BeneficiaryAggregate>(beneficiaryId, TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(beneficiary);

        // Act
        var quote = await Quoter().QuoteAsync(TestData.Tenant, Amount, beneficiaryId, CancellationToken.None);

        // Assert
        Assert.Equal((PayoutRejection.BeneficiaryNotFound, Errors.BeneficiaryCannotReceivePayouts.Code), (quote.Rejection, quote.Error?.Code));
    }

    [Fact]
    public async Task QuoteAsync_WithoutPayoutsConnected_IsBlocked()
    {
        // Arrange
        connections.Setup(x => x.FindAsync(TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync((PayoutConnection?)null);

        // Act
        var quote = await Quoter().QuoteAsync(TestData.Tenant, Amount, null, CancellationToken.None);

        // Assert
        Assert.Equal(PayoutRejection.PayoutsNotConnected, quote.Rejection);
    }

    [Theory]
    [InlineData("397")]
    [InlineData("398")]
    public async Task QuoteAsync_PayoutsKeysTheGatewayRefuses_IsRejectedAsNotConnectedSayingWhy(string code)
    {
        // Arrange: a sandbox collection account with the payouts keys of production (24-dic-2026, a 500 on the quote).
        var error = code == Errors.PayoutsCredentialsAreFromOtherEnvironment.Code ? Errors.PayoutsCredentialsAreFromOtherEnvironment : Errors.PayoutsCredentialsWereRejected;

        gateway
            .Setup(x => x.GetSourceAccountsAsync(It.IsAny<MerchantAccountEnvironment>(), It.IsAny<CredentialValues>(), "COP", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new CodeDesignPlus.Net.Exceptions.CodeDesignPlusException(CodeDesignPlus.Net.Exceptions.Layer.Application, error.Code, "refused"));

        // Act
        var quote = await Quoter().QuoteAsync(TestData.Tenant, Amount, null, CancellationToken.None);

        // Assert
        Assert.Equal((PayoutRejection.PayoutsNotConnected, code), (quote.Rejection, quote.Error?.Code));
    }

    private Guid UseBeneficiary(string bankCode)
    {
        var beneficiaryId = Guid.NewGuid();

        beneficiaries.Setup(x => x.FindAsync<BeneficiaryAggregate>(beneficiaryId, TestData.Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(BeneficiaryAggregate.Create(beneficiaryId, TestData.Tenant, null, TestData.BankAccount("NIT", "900123456", "Aseo SAS", bankCode)));

        return beneficiaryId;
    }

    private void UseBalance(long balance) => gateway
        .Setup(x => x.GetSourceAccountsAsync(It.IsAny<MerchantAccountEnvironment>(), It.IsAny<CredentialValues>(), "COP", It.IsAny<CancellationToken>()))
        .ReturnsAsync([new PayoutSourceAccountOption("WOMPI_ACCOUNT", PayoutsSourceAccountKind.GatewayWallet, null, null, null, PayoutSourceAccountStatus.Active, Money.FromLong(balance, "COP"), true)]);

    private void UseDailyAvailable(long available) => gateway
        .Setup(x => x.GetDailyAvailableAsync(It.IsAny<MerchantCredentials>(), "COP", It.IsAny<CancellationToken>()))
        .ReturnsAsync(Money.FromLong(available, "COP"));

    private PayoutQuoter Quoter()
    {
        var entry = TestData.WompiColombia();
        entry.CompleteFrom(SeededTerms());

        return new PayoutQuoter(connections.Object, beneficiaries.Object, TestData.Terms(entry), gatewayBanks.Object);

        static PaymentGatewayCountryTerms SeededTerms() => new(true, ProviderFeeSchedule.Create(ProviderFeeRate.Create(265, Money.FromLong(70_000L, "COP"), 1900), []), ProviderFeeRate.Create(40, Money.FromLong(184_900L, "COP"), 1900), Money.FromLong(150_000L, "COP"), Money.FromLong(100L, "COP"), null) { PayoutTransactionTaxBasisPoints = 40 };
    }
}
