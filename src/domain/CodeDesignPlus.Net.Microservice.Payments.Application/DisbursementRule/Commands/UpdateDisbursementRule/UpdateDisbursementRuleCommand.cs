using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;
using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.DisbursementRule.Commands.UpdateDisbursementRule;

/// <summary>
/// Updates the commission the platform keeps when it pays the money of a payment out to a beneficiary. Send the fixed
/// commission or the percentage, according to <see cref="CommissionType"/>, never both.
/// </summary>
/// <param name="Id">The identifier of the rule. The one in the route is the one that counts. <example>9b2d6c1e-8f3a-4e57-b6d0-2a4c8e1f7b93</example></param>
/// <param name="CommissionType">Whether the commission is a fixed amount or a percentage of the payment.</param>
/// <param name="FixedCommission">The fixed commission, in major units (pesos, not cents) with its currency. Required when the type is <c>Fixed</c>; leave it out otherwise.</param>
/// <param name="CommissionPercentage">The commission as a percentage of the payment, as it is written (<c>2.5</c> for 2.5 %), greater than 0 and up to 100. Required when the type is <c>Percentage</c>; leave it out otherwise. <example>2.5</example></param>
/// <param name="Description">What the commission is for. Optional. <example>Commission for paying out parking space rentals</example></param>
[DtoGenerator]
public record UpdateDisbursementRuleCommand(
    Guid Id,
    CommissionType CommissionType,
    MoneyInput? FixedCommission,
    decimal? CommissionPercentage,
    string? Description
) : ICommand;

public class Validator : AbstractValidator<UpdateDisbursementRuleCommand>
{
    public Validator()
    {
        RuleFor(x => x.Id).NotEmpty();

        When(x => x.CommissionType == CommissionType.Fixed, () =>
        {
            RuleFor(x => x.FixedCommission).NotNull();
            RuleFor(x => x.FixedCommission!.Amount).GreaterThan(0).When(x => x.FixedCommission is not null);
            RuleFor(x => x.FixedCommission!.Currency).NotEmpty().NotNull().Length(3).When(x => x.FixedCommission is not null);
        });

        When(x => x.CommissionType == CommissionType.Percentage, () =>
        {
            RuleFor(x => x.CommissionPercentage).NotNull().GreaterThan(0).LessThanOrEqualTo(100);
        });
    }
}
