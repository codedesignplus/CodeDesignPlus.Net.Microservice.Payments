using System.Reflection;
using CodeDesignPlus.Net.Core.Abstractions.Users;
using CodeDesignPlus.Net.Microservice.Payments.Domain.ValueObjects;
using CodeDesignPlus.Net.ValueObjects.Financial;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Seeds;

/// <summary>
/// Seeds the catalog of gateways of the deployment's country when the worker starts (pendings/792).
/// </summary>
/// <remarks>
/// <para>
/// <b>One deployment, one country.</b> The country comes from <c>Seed:Country</c> and chooses the embedded file
/// <c>seed-&lt;country&gt;-payment-gateways.json</c>, as ms-licenses does with its packages. Only the worker configures it:
/// the API and the gRPC do not seed. A configured country without its file stops the worker from starting.
/// </para>
/// <para>
/// <b>Seeded by id, and what exists is never touched</b> (rule 25): the Super Admin changes rates and minimums from the
/// screen of the catalog, and a restart does not put them back. A seeded entry that is deleted does not come back.
/// </para>
/// <para>
/// The amounts of the file are in minor units of the currency of each entry (<c>…Minor</c>) and the rates in basis
/// points: the start does not depend on ms-locations.
/// </para>
/// </remarks>
public class PaymentGatewayCountrySeedService(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<PaymentGatewayCountrySeedService> logger) : BackgroundService
{
    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var country = configuration["Seed:Country"];

        if (string.IsNullOrWhiteSpace(country))
        {
            return;
        }

        // Outside the try on purpose: a country without its file must stop the start, not stay as a warning in the log.
        var data = Load(country);

        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

        try
        {
            using var scope = scopeFactory.CreateScope();

            var repository = scope.ServiceProvider.GetRequiredService<IPaymentGatewayCountryRepository>();

            await SeedAsync(repository, data, stoppingToken);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Error seeding the payment gateways of {Country}.", country);
        }
    }

    /// <summary>
    /// Reads the gateways of a country. It fails when the country has no file.
    /// </summary>
    /// <param name="country">The country, for example <c>co</c>.</param>
    /// <returns>The entries of the file.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the country has no file.</exception>
    public static List<PaymentGatewayCountrySeed> Load(string country)
    {
        var fileName = $"seed-{country.Trim().ToLowerInvariant()}-payment-gateways.json";
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = assembly.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith(fileName, StringComparison.Ordinal))
            ?? throw new InvalidOperationException($"{fileName} does not exist: the country '{country}' has no payment gateways to seed.");

        using var stream = assembly.GetManifestResourceStream(resourceName)!;
        using var reader = new StreamReader(stream);

        return JsonSerializer.Deserialize<List<PaymentGatewayCountrySeed>>(reader.ReadToEnd())!;
    }

    /// <summary>
    /// Creates the entries of the file that are missing, without touching the ones that exist.
    /// </summary>
    /// <param name="repository">The catalog.</param>
    /// <param name="data">The entries of the file.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>How many it created.</returns>
    public async Task<int> SeedAsync(IPaymentGatewayCountryRepository repository, List<PaymentGatewayCountrySeed> data, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(data);

        var inserted = 0;

        foreach (var item in data)
        {
            try
            {
                var id = PaymentGatewayCountryAggregate.IdFor(item.Gateway, item.Country, item.Currency);

                var stored = await repository.FindAsync<PaymentGatewayCountryAggregate>(id, cancellationToken);

                if (stored is not null)
                {
                    // Rule 25: what the seed gained after the entry was created reaches it by its key, without
                    // overwriting what the Super Admin changed.
                    if (!stored.IsDeleted && stored.CompleteFrom(item.ToTerms()))
                    {
                        await repository.UpdateAsync(stored, cancellationToken);
                    }

                    continue;
                }

                // An entry the Super Admin deleted is still stored: its id collides and it does not come back.
                if (await repository.CreateIfAbsentAsync(PaymentGatewayCountryAggregate.Create(id, item.Gateway, item.Country, item.Currency, item.ToTerms(), SystemUser.Id), cancellationToken))
                {
                    inserted++;
                }
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "The payment gateway {Gateway} of {Country} is not seeded.", item.Gateway, item.Country);
            }
        }

        logger.LogInformation("Seeded {Inserted}/{Total} payment gateways.", inserted, data.Count);

        return inserted;
    }
}

/// <summary>
/// A gateway of the seed file in a country and a currency.
/// </summary>
/// <param name="Gateway">Code of the gateway, as its adapter names it.</param>
/// <param name="Country">ISO 3166-1 alpha-2 country.</param>
/// <param name="Currency">ISO 4217 currency of every amount of the entry.</param>
/// <param name="IsOffered">Whether the tenants of the country can connect it.</param>
/// <param name="CollectFee">What it charges for each collected payment.</param>
/// <param name="CollectFeesByPaymentMethod">The payment methods with a rate of their own.</param>
/// <param name="PayoutFee">What it charges for each payout, when it pays third parties.</param>
/// <param name="MinimumCollectAmountMinor">The smallest payment it accepts, in minor units.</param>
/// <param name="MinimumPayoutAmountMinor">The smallest payout it accepts, in minor units, when it pays third parties.</param>
/// <param name="InstructionsUrl">Where it explains how to open the merchant.</param>
public sealed record PaymentGatewayCountrySeed(string Gateway, string Country, string Currency, bool IsOffered, FeeRateSeed CollectFee, List<PaymentMethodFeeRateSeed>? CollectFeesByPaymentMethod, FeeRateSeed? PayoutFee, long MinimumCollectAmountMinor, long? MinimumPayoutAmountMinor, string? InstructionsUrl)
{
    /// <summary>
    /// The terms of the entry.
    /// </summary>
    /// <returns>The terms.</returns>
    public PaymentGatewayCountryTerms ToTerms() => new(
        IsOffered,
        ProviderFeeSchedule.Create(CollectFee.ToRate(Currency), [.. (CollectFeesByPaymentMethod ?? []).Select(x => new PaymentMethodFeeRate(x.PaymentMethodType, x.Rate.ToRate(Currency)))]),
        PayoutFee?.ToRate(Currency),
        Money.FromLong(MinimumCollectAmountMinor, Currency),
        MinimumPayoutAmountMinor is { } payout ? Money.FromLong(payout, Currency) : null,
        InstructionsUrl)
    {
        PayoutTransactionTaxBasisPoints = PayoutTransactionTaxBasisPoints
    };

    /// <summary>
    /// The tax on the financial movement the gateway withholds on each payout, in basis points; optional.
    /// </summary>
    public int? PayoutTransactionTaxBasisPoints { get; init; }
}

/// <summary>
/// A rate of the seed file.
/// </summary>
/// <param name="RateBasisPoints">Percentage of the gross, in basis points.</param>
/// <param name="FixedAmountMinor">Fixed amount per operation, in minor units.</param>
/// <param name="TaxRateBasisPoints">Tax on the commission, in basis points.</param>
public sealed record FeeRateSeed(int RateBasisPoints, long FixedAmountMinor, int TaxRateBasisPoints)
{
    /// <summary>
    /// The rate in a currency.
    /// </summary>
    /// <param name="currency">The currency of the entry.</param>
    /// <returns>The rate.</returns>
    public ProviderFeeRate ToRate(string currency) => ProviderFeeRate.Create(RateBasisPoints, Money.FromLong(FixedAmountMinor, currency), TaxRateBasisPoints);
}

/// <summary>
/// A payment method with a rate of its own in the seed file.
/// </summary>
/// <param name="PaymentMethodType">The method, as the gateway names it.</param>
/// <param name="Rate">Its rate.</param>
public sealed record PaymentMethodFeeRateSeed(string PaymentMethodType, FeeRateSeed Rate);
