using CodeDesignPlus.Net.gRpc.Clients.Abstractions;
using CodeDesignPlus.Net.Microservice.Payments.Application.Common.Providers;
using CodeDesignPlus.Net.Microservice.Payments.Application.MerchantAccount.Commands.SetMerchantAccountFeeSchedule;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.PaymentGatewayCountry.Commands;

/// <summary>
/// The terms of a gateway in a country as the person writes them: percentages as they are (<c>2.65</c> for 2.65 %) and
/// amounts in major units with their currency.
/// </summary>
/// <param name="IsOffered">Whether the tenants of the country can connect the gateway.</param>
/// <param name="CollectFee">What the gateway charges for each collected payment, for every payment method without its own rate.</param>
/// <param name="CollectFeesByPaymentMethod">The payment methods with a rate of their own, as the gateway names them (for example <c>BANCOLOMBIA_QR</c>). Optional.</param>
/// <param name="PayoutFee">What the gateway charges for each payout. Leave it out when the gateway does not pay third parties.</param>
/// <param name="MinimumCollectAmount">The smallest payment the gateway accepts, in major units, greater than 0.</param>
/// <param name="MinimumPayoutAmount">The smallest payout the gateway accepts, in major units, greater than 0. Leave it out when the gateway does not pay third parties.</param>
/// <param name="InstructionsUrl">An https link where the gateway explains how to open the merchant and get the credentials. Optional.</param>
public sealed record PaymentGatewayCountryTermsInput(bool IsOffered, ProviderFeeRateInput CollectFee, List<PaymentMethodFeeRateInput>? CollectFeesByPaymentMethod, ProviderFeeRateInput? PayoutFee, MoneyInput MinimumCollectAmount, MoneyInput? MinimumPayoutAmount, string? InstructionsUrl)
{
    /// <summary>
    /// The tax on the financial movement the gateway withholds on each payout, as a percentage (0.4 for Colombia's
    /// 4×1000); optional, only with a payout rate.
    /// </summary>
    /// <example>0.4</example>
    public decimal? PayoutTransactionTaxPercentage { get; init; }
}

/// <summary>
/// Validator of the terms of a gateway in a country.
/// </summary>
public sealed class PaymentGatewayCountryTermsInputValidator : AbstractValidator<PaymentGatewayCountryTermsInput>
{
    /// <summary>
    /// Initializes the rules.
    /// </summary>
    public PaymentGatewayCountryTermsInputValidator()
    {
        RuleFor(x => x.CollectFee).NotNull().SetValidator(new RateValidator());
        RuleForEach(x => x.CollectFeesByPaymentMethod).ChildRules(method =>
        {
            method.RuleFor(x => x.PaymentMethodType).NotEmpty().MaximumLength(50);
            method.RuleFor(x => x.Rate).NotNull().SetValidator(new RateValidator());
        });
        RuleFor(x => x.PayoutFee!).SetValidator(new RateValidator()).When(x => x.PayoutFee is not null);
        RuleFor(x => x.MinimumCollectAmount).NotNull();
        RuleFor(x => x.MinimumCollectAmount.Amount).GreaterThan(0m).When(x => x.MinimumCollectAmount is not null);
        RuleFor(x => x.MinimumCollectAmount.Currency).NotEmpty().Length(3).When(x => x.MinimumCollectAmount is not null);
        RuleFor(x => x.MinimumPayoutAmount!.Amount).GreaterThan(0m).When(x => x.MinimumPayoutAmount is not null);
        RuleFor(x => x.MinimumPayoutAmount!.Currency).NotEmpty().Length(3).When(x => x.MinimumPayoutAmount is not null);
        RuleFor(x => x.InstructionsUrl).MaximumLength(500);
        RuleFor(x => x.PayoutTransactionTaxPercentage).InclusiveBetween(0m, 100m).When(x => x.PayoutTransactionTaxPercentage is not null);
    }

    private sealed class RateValidator : AbstractValidator<ProviderFeeRateInput>
    {
        public RateValidator()
        {
            RuleFor(x => x.RatePercentage).InclusiveBetween(0m, 100m);
            RuleFor(x => x.TaxRatePercentage).InclusiveBetween(0m, 100m);
            RuleFor(x => x.FixedAmount).NotNull();
            RuleFor(x => x.FixedAmount.Amount).GreaterThanOrEqualTo(0m).When(x => x.FixedAmount is not null);
            RuleFor(x => x.FixedAmount.Currency).NotEmpty().Length(3).When(x => x.FixedAmount is not null);
        }
    }
}

/// <summary>
/// Converts the terms as they are written to basis points and minor units, with the decimals ms-locations declares for
/// each currency.
/// </summary>
public static class PaymentGatewayCountryTermsReader
{
    /// <summary>
    /// The terms as the catalog keeps them.
    /// </summary>
    /// <param name="input">The terms as they were written.</param>
    /// <param name="gateway">The gateway: payout terms are refused when it cannot pay third parties.</param>
    /// <param name="capabilities">What the gateway can do.</param>
    /// <param name="currencyGrpc">Reads the decimals of each currency.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The terms.</returns>
    public static async Task<PaymentGatewayCountryTerms> ReadAsync(PaymentGatewayCountryTermsInput input, string gateway, IReadOnlyList<PaymentGatewayCapability> capabilities, ICurrencyGrpc currencyGrpc, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);

        var hasPayoutTerms = input.PayoutFee is not null || input.MinimumPayoutAmount is not null || input.PayoutTransactionTaxPercentage is not null;

        // What the gateway cannot do is not offered (rule 42): a payout rate of a gateway without payouts would show a
        // price for a service no screen can use.
        ApplicationGuard.IsTrue(hasPayoutTerms && !capabilities.Contains(PaymentGatewayCapability.Payouts), Errors.PaymentGatewayCannotPayThirdPartiesInCatalog.With(gateway));

        var methods = new List<PaymentMethodFeeRate>();

        foreach (var method in input.CollectFeesByPaymentMethod ?? [])
        {
            methods.Add(new PaymentMethodFeeRate(method.PaymentMethodType, await RateAsync(method.Rate, currencyGrpc, cancellationToken)));
        }

        var collectFees = ProviderFeeSchedule.Create(await RateAsync(input.CollectFee, currencyGrpc, cancellationToken), methods);
        var payoutFee = input.PayoutFee is null ? null : await RateAsync(input.PayoutFee, currencyGrpc, cancellationToken);
        var minimumCollect = await MoneyAsync(input.MinimumCollectAmount, currencyGrpc, cancellationToken);
        var minimumPayout = input.MinimumPayoutAmount is null ? null : await MoneyAsync(input.MinimumPayoutAmount, currencyGrpc, cancellationToken);

        return new PaymentGatewayCountryTerms(input.IsOffered, collectFees, payoutFee, minimumCollect, minimumPayout, input.InstructionsUrl)
        {
            PayoutTransactionTaxBasisPoints = input.PayoutTransactionTaxPercentage is { } percentage ? BasisPoints.FromPercentage(percentage) : null
        };
    }

    private static async Task<ProviderFeeRate> RateAsync(ProviderFeeRateInput input, ICurrencyGrpc currencyGrpc, CancellationToken cancellationToken)
    {
        var fixedAmount = await MoneyAsync(input.FixedAmount, currencyGrpc, cancellationToken);

        return ProviderFeeRate.Create(BasisPoints.FromPercentage(input.RatePercentage), fixedAmount, BasisPoints.FromPercentage(input.TaxRatePercentage));
    }

    private static async Task<Money> MoneyAsync(MoneyInput input, ICurrencyGrpc currencyGrpc, CancellationToken cancellationToken)
    {
        var currency = await currencyGrpc.GetCurrencyAsync(code: input.Currency, cancellationToken: cancellationToken);

        return input.ToMoney(currency.DecimalDigits);
    }
}
