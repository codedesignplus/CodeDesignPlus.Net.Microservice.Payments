namespace CodeDesignPlus.Net.Microservice.Payments.Application.Banks.Queries.GetBankById;

/// <summary>
/// A bank of the catalog.
/// </summary>
/// <param name="Id">The identifier of the bank.</param>
public record GetBankByIdQuery(Guid Id) : IQuery<BankDto>;

/// <summary>
/// A bank that does not exist is rejected.
/// </summary>
public class GetBankByIdQueryHandler(IBankRepository repository) : IQueryHandler<GetBankByIdQuery, BankDto>
{
    public async ValueTask<BankDto> Handle(GetBankByIdQuery request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var bank = await repository.FindAsync<BanksAggregate>(request.Id, cancellationToken);

        ApplicationGuard.IsNull(bank, Errors.BankNotFound);

        return BankDto.From(bank!);
    }
}
