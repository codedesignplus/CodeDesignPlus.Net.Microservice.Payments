namespace CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Commands.ProcessPayoutEvent;

/// <summary>
/// An event a gateway posted to the payouts webhook, still untrusted.
/// </summary>
/// <param name="Provider">Gateway code from the webhook URL.</param>
/// <param name="Body">The raw body, exactly as it arrived: its signature is computed over it.</param>
/// <param name="Checksum">The checksum the gateway sent in a header, when it sends one (Wompi's <c>X-Event-Checksum</c>).</param>
public record ProcessPayoutEventCommand(string Provider, string Body, string? Checksum) : ICommand;

public class ProcessPayoutEventCommandValidator : AbstractValidator<ProcessPayoutEventCommand>
{
    public ProcessPayoutEventCommandValidator()
    {
        RuleFor(x => x.Provider).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Body).NotEmpty();
        RuleFor(x => x.Checksum).MaximumLength(128);
    }
}
