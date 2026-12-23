using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Services;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.Queries.GetPayoutBanks;

/// <summary>
/// The banks a beneficiary's bank is chosen from: the active banks of the catalog of the tenant's country, each saying
/// whether the tenant's gateway pays to it (pendings/809).
/// </summary>
public record GetPayoutBanksQuery : IQuery<PayoutBanksDto>;

/// <summary>
/// The banks a beneficiary's bank is chosen from.
/// </summary>
public sealed class PayoutBanksDto
{
    /// <summary>
    /// The gateway the tenant pays third parties through; null when it has none connected, and then every beneficiary is
    /// paid by hand.
    /// </summary>
    /// <example>Wompi</example>
    public string? Provider { get; set; }

    /// <summary>
    /// The active banks of the catalog of the tenant's country, by name. The same list with or without a gateway.
    /// </summary>
    public List<PayoutBankDto> Banks { get; set; } = [];
}

/// <summary>
/// A bank of the catalog of the country.
/// </summary>
public sealed class PayoutBankDto
{
    /// <summary>
    /// The clearing code of the bank in its country (in Colombia, the ACH code): what <c>BankCode</c> of a beneficiary
    /// takes.
    /// </summary>
    /// <example>1007</example>
    public required string Id { get; set; }

    /// <summary>
    /// The name of the bank.
    /// </summary>
    /// <example>Bancolombia</example>
    public required string Name { get; set; }

    /// <summary>
    /// Whether it is an electronic deposit or a wallet (Nequi, Daviplata) and not a bank account.
    /// </summary>
    /// <example>false</example>
    public bool IsElectronicDeposit { get; set; }

    /// <summary>
    /// Whether the tenant's gateway pays to this bank. Always false without a gateway: an account at a bank the gateway
    /// does not pay to is still valid, and its payments are registered by hand.
    /// </summary>
    /// <example>true</example>
    public bool PaidByGateway { get; set; }
}

/// <summary>
/// The country is the one of the tenant in session; the gateway's list is read through its cache.
/// </summary>
public class GetPayoutBanksQueryHandler(IBankRepository banks, IPayoutConnections connections, IGatewayBanks gatewayBanks, IUserContext user, Security.Abstractions.ITenant tenantContext) : IQueryHandler<GetPayoutBanksQuery, PayoutBanksDto>
{
    public async ValueTask<PayoutBanksDto> Handle(GetPayoutBanksQuery request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var country = tenantContext.Country?.Alpha2;

        ApplicationGuard.IsNullOrEmpty(country!, Domain.Errors.CountryIsRequired);

        var catalog = await banks.GetActiveByCountryAsync(country!, cancellationToken);

        var connection = await connections.FindAsync(user.Tenant, cancellationToken);

        var paid = connection is null
            ? []
            : (await gatewayBanks.ListAsync(connection, cancellationToken)).Where(x => !string.IsNullOrWhiteSpace(x.ClearingCode)).Select(x => x.ClearingCode!.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);

        return new PayoutBanksDto
        {
            Provider = connection?.Gateway.Code,
            Banks = [.. catalog.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).Select(x => new PayoutBankDto { Id = x.Code, Name = x.Name, IsElectronicDeposit = x.IsElectronicDeposit, PaidByGateway = paid.Contains(x.Code) })]
        };
    }
}
