using System.Reflection;
using CodeDesignPlus.Net.Core.Abstractions.Users;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace CodeDesignPlus.Net.Microservice.Payments.Infrastructure.Seeds;

/// <summary>
/// Seeds the catalog of banks of the deployment's country when the worker starts (pendings/809).
/// </summary>
/// <remarks>
/// <para>
/// <b>One deployment, one country.</b> The country comes from <c>Seed:Country</c> and chooses the embedded file
/// <c>seed-&lt;country&gt;-banks.json</c>, as the catalog of gateways does. Only the worker configures it. A configured
/// country without its file stops the worker from starting.
/// </para>
/// <para>
/// <b>Reconciled by its key, country and clearing code, and what exists is never overwritten</b> (rule 25): a bank the
/// Super Admin renamed or deactivated stays as it left it, and a bank the file gains reaches the catalog on the next
/// start. What a stored bank lacks (its legal id) is completed from the file.
/// </para>
/// <para>
/// The Colombian file is the list of <c>GET /banks</c> of Wompi's payouts on 2026-12-22, keyed by its <c>achCode</c>.
/// </para>
/// </remarks>
public class BankSeedService(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<BankSeedService> logger) : BackgroundService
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

            var repository = scope.ServiceProvider.GetRequiredService<IBankRepository>();

            await SeedAsync(repository, data, stoppingToken);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Error seeding the banks of {Country}.", country);
        }
    }

    /// <summary>
    /// Reads the banks of a country. It fails when the country has no file.
    /// </summary>
    /// <param name="country">The country, for example <c>co</c>.</param>
    /// <returns>The banks of the file.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the country has no file.</exception>
    public static List<BankSeed> Load(string country)
    {
        var fileName = $"seed-{country.Trim().ToLowerInvariant()}-banks.json";
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = assembly.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith(fileName, StringComparison.Ordinal))
            ?? throw new InvalidOperationException($"{fileName} does not exist: the country '{country}' has no banks to seed.");

        using var stream = assembly.GetManifestResourceStream(resourceName)!;
        using var reader = new StreamReader(stream);

        return JsonSerializer.Deserialize<List<BankSeed>>(reader.ReadToEnd())!;
    }

    /// <summary>
    /// Creates the banks of the file that are missing and completes the ones that exist, without overwriting them.
    /// </summary>
    /// <param name="repository">The catalog.</param>
    /// <param name="data">The banks of the file.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>How many it created.</returns>
    public async Task<int> SeedAsync(IBankRepository repository, List<BankSeed> data, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(data);

        var inserted = 0;

        foreach (var item in data)
        {
            try
            {
                var stored = await repository.FindByCodeAsync(item.Country, item.Code, cancellationToken);

                if (stored is not null)
                {
                    if (stored.CompleteFrom(item.LegalId))
                    {
                        await repository.UpdateAsync(stored, cancellationToken);
                    }

                    continue;
                }

                var bank = BanksAggregate.Create(BanksAggregate.IdFor(item.Country, item.Code), item.Country, item.Code, item.Name, item.LegalId, item.IsElectronicDeposit, SystemUser.Id);

                if (await repository.CreateIfAbsentAsync(bank, cancellationToken))
                {
                    inserted++;
                }
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "The bank {Code} of {Country} is not seeded.", item.Code, item.Country);
            }
        }

        logger.LogInformation("Seeded {Inserted}/{Total} banks.", inserted, data.Count);

        return inserted;
    }
}

/// <summary>
/// A bank of the seed file.
/// </summary>
/// <param name="Country">ISO 3166-1 alpha-2 country.</param>
/// <param name="Code">The clearing code of the bank in its country (in Colombia, the ACH code).</param>
/// <param name="Name">The name people read.</param>
/// <param name="LegalId">The legal id of the bank, when known.</param>
/// <param name="IsElectronicDeposit">Whether it is an electronic deposit or a wallet.</param>
public sealed record BankSeed(string Country, string Code, string Name, string? LegalId, bool IsElectronicDeposit);
