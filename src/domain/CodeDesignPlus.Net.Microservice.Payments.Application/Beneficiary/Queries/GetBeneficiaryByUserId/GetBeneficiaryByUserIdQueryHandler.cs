using CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.Queries.GetBeneficiaryByUserId;

public class GetBeneficiaryByUserIdQueryHandler(IBeneficiaryRepository repository, IMapper mapper, IUserContext user, IBeneficiaryPayability payability) : IQueryHandler<GetBeneficiaryByUserIdQuery, BeneficiaryDto>
{
    public async ValueTask<BeneficiaryDto> Handle(GetBeneficiaryByUserIdQuery request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var aggregate = await repository.GetByUserIdAsync(request.UserId, user.Tenant, cancellationToken);

        ApplicationGuard.IsNull(aggregate, Errors.BeneficiaryNotFound);

        var beneficiary = mapper.Map<BeneficiaryDto>(aggregate);

        await payability.ApplyAsync(user.Tenant, [beneficiary], cancellationToken);

        return beneficiary;
    }
}
