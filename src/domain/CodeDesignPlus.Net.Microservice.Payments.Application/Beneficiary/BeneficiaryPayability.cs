using CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.DataTransferObjects;
using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Services;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary;

/// <summary>
/// Tells, on the view of each beneficiary, whether the gateway of the tenant can pay it (pendings/809).
/// </summary>
public interface IBeneficiaryPayability
{
    /// <summary>
    /// Fills <see cref="BeneficiaryDto.PayableByGateway"/> and <see cref="BeneficiaryDto.Provider"/> of the views.
    /// </summary>
    /// <param name="tenant">The tenant of the beneficiaries.</param>
    /// <param name="beneficiaries">The views to fill.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that completes when the views are filled.</returns>
    Task ApplyAsync(Guid tenant, IReadOnlyCollection<BeneficiaryDto> beneficiaries, CancellationToken cancellationToken);
}

/// <summary>
/// A beneficiary is payable by the gateway when the tenant has payments to third parties connected, the beneficiary is
/// active and the gateway lists a bank with its clearing code. The screens do not cross lists: this service does.
/// </summary>
public sealed class BeneficiaryPayability(IPayoutConnections connections, IGatewayBanks gatewayBanks) : IBeneficiaryPayability
{
    /// <inheritdoc/>
    public async Task ApplyAsync(Guid tenant, IReadOnlyCollection<BeneficiaryDto> beneficiaries, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(beneficiaries);

        foreach (var beneficiary in beneficiaries)
        {
            beneficiary.PayableByGateway = false;
            beneficiary.Provider = null;
        }

        if (beneficiaries.Count == 0)
        {
            return;
        }

        var connection = await connections.FindAsync(tenant, cancellationToken);

        if (connection is null)
        {
            return;
        }

        var banks = await gatewayBanks.ListAsync(connection, cancellationToken);

        var codes = banks.Where(x => !string.IsNullOrWhiteSpace(x.ClearingCode)).Select(x => x.ClearingCode!.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var beneficiary in beneficiaries.Where(x => x.IsActive && codes.Contains(x.BankCode)))
        {
            beneficiary.PayableByGateway = true;
            beneficiary.Provider = connection.Gateway.Code;
        }
    }
}
