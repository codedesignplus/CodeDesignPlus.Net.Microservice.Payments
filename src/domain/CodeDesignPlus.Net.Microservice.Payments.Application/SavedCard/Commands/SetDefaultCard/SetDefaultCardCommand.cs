namespace CodeDesignPlus.Net.Microservice.Payments.Application.SavedCard.Commands.SetDefaultCard;

public record SetDefaultCardCommand(Guid Id) : ICommand;

public class Validator : AbstractValidator<SetDefaultCardCommand>
{
    public Validator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
