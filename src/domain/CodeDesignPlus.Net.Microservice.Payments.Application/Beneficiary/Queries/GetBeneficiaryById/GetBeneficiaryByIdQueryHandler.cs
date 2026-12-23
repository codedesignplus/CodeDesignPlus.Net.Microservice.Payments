using CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.Queries.GetBeneficiaryById;

public class GetBeneficiaryByIdQueryHandler(IBeneficiaryRepository repository, IMapper mapper, IUserContext user, IBeneficiaryPayability payability) : IQueryHandler<GetBeneficiaryByIdQuery, BeneficiaryDto>
{
    public async ValueTask<BeneficiaryDto> Handle(GetBeneficiaryByIdQuery request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var aggregate = await repository.FindAsync<BeneficiaryAggregate>(request.Id, user.Tenant, cancellationToken);

        ApplicationGuard.IsNull(aggregate, Errors.BeneficiaryNotFound);

        var beneficiary = mapper.Map<BeneficiaryDto>(aggregate);

        await payability.ApplyAsync(user.Tenant, [beneficiary], cancellationToken);

        return beneficiary;
    }
}
