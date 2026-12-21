namespace CodeDesignPlus.Net.Microservice.Payments.Application.Payout.Commands.ReconcilePayouts;

/// <summary>
/// Asks the gateways about the payouts still open: sends the ones a failure left unsent and closes the ones whose event
/// never arrived.
/// </summary>
public record ReconcilePayoutsCommand : ICommand;
