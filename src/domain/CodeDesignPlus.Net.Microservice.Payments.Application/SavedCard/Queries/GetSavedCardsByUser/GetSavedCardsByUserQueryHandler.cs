using CodeDesignPlus.Net.Microservice.Payments.Application.SavedCard.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.SavedCard.Queries.GetSavedCardsByUser;

public class GetSavedCardsByUserQueryHandler(ISavedCardRepository repository, IMapper mapper, IUserContext user) : IQueryHandler<GetSavedCardsByUserQuery, List<SavedCardDto>>
{
    public async ValueTask<List<SavedCardDto>> Handle(GetSavedCardsByUserQuery request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var cards = await repository.GetByUserIdAsync(user.IdUser, cancellationToken);

        return mapper.Map<List<SavedCardDto>>(cards);
    }
}
