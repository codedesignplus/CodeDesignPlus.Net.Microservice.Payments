using CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Services;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.Queries.GetPayoutBanks;

/// <summary>
/// The banks the tenant's gateway can pay to: the list a beneficiary's bank is chosen from.
/// </summary>
public record GetPayoutBanksQuery : IQuery<PayoutBanksDto>;

/// <summary>
/// The banks the tenant's gateway can pay to.
/// </summary>
public sealed class PayoutBanksDto
{
    /// <summary>
    /// The gateway that pays; null when the tenant has no payments to third parties connected, and then the bank is
    /// written by hand and the beneficiary cannot be paid through a gateway.
    /// </summary>
    public string? Provider { get; set; }

    /// <summary>
    /// The banks, by name. Empty without a gateway.
    /// </summary>
    public List<PayoutBankDto> Banks { get; set; } = [];
}

/// <summary>
/// A bank of the gateway's list.
/// </summary>
public sealed class PayoutBankDto
{
    /// <summary>
    /// The gateway's id of the bank: what <c>BankCode</c> of a beneficiary takes.
    /// </summary>
    public required string Id { get; set; }

    /// <summary>
    /// The name of the bank.
    /// </summary>
    public required string Name { get; set; }
}

/// <summary>
/// Reads the banks of the tenant's gateway, live: each gateway keeps its own list.
/// </summary>
public class GetPayoutBanksQueryHandler(IPayoutConnections connections, IUserContext user) : IQueryHandler<GetPayoutBanksQuery, PayoutBanksDto>
{
    public async ValueTask<PayoutBanksDto> Handle(GetPayoutBanksQuery request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var connection = await connections.FindAsync(user.Tenant, cancellationToken);

        if (connection is null)
        {
            return new PayoutBanksDto();
        }

        var banks = await connection.Gateway.GetBanksAsync(connection.Credentials, cancellationToken);

        return new PayoutBanksDto
        {
            Provider = connection.Gateway.Code,
            Banks = [.. banks.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).Select(x => new PayoutBankDto { Id = x.Id, Name = x.Name })]
        };
    }
}
