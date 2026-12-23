using CodeDesignPlus.Net.Microservice.Payments.Domain.Enums;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Beneficiary.Commands.UpdateBeneficiary;

/// <summary>
/// Replaces the bank account of a beneficiary. The number is asked again: it is sealed and never answered back.
/// </summary>
/// <param name="Id">The identifier of the beneficiary. The one in the route is the one that counts. <example>7c9e6679-7425-40de-944b-e07fc1f90ae7</example></param>
/// <param name="BankCode">The bank: the <c>id</c> of one of <c>GET api/Beneficiary/banks</c>, which is its clearing code in the catalog of banks of the country (in Colombia, the ACH code). The same with or without a gateway connected. <example>1007</example></param>
/// <param name="BankName">Optional and ignored: the name of the catalog is the one stored. <example>Bancolombia</example></param>
/// <param name="AccountType">Whether the account is a savings or a checking account.</param>
/// <param name="AccountNumber">The number of the bank account; it is sealed and never answered back. <example>04512345678</example></param>
/// <param name="DocumentType">The type of identity document of the account holder (up to 10 characters). <example>CC</example></param>
/// <param name="DocumentNumber">The number of the identity document of the account holder. <example>1020304050</example></param>
/// <param name="HolderName">The name of the account holder, as the bank has it. <example>María Fernanda Gómez Rojas</example></param>
/// <param name="IsLegalEntity">Whether the holder is a company and not a natural person. <example>false</example></param>
/// <param name="Email">Where the gateway notifies the holder of each payment. Optional. <example>proveedor@example.com</example></param>
/// <param name="Country">The country of the account, as an ISO 3166-1 alpha-2 code in upper case. <example>CO</example></param>
/// <param name="Currency">The currency of the account, as an ISO 4217 code in upper case. <example>COP</example></param>
/// <param name="SwiftBic">The SWIFT/BIC code of the bank, for transfers from abroad. Optional. <example>COLOCOBM</example></param>
/// <param name="Iban">The IBAN of the account, where the country uses it. Optional. <example>ES9121000418450200051332</example></param>
/// <param name="RoutingNumber">The routing number of the bank, where the country uses it. Optional. <example>021000021</example></param>
[DtoGenerator]
public record UpdateBeneficiaryCommand(
    Guid Id,
    string BankCode,
    string? BankName,
    AccountType AccountType,
    string AccountNumber,
    string DocumentType,
    string DocumentNumber,
    string HolderName,
    bool IsLegalEntity,
    string? Email,
    string Country,
    string Currency,
    string? SwiftBic,
    string? Iban,
    string? RoutingNumber
) : ICommand;

public class Validator : AbstractValidator<UpdateBeneficiaryCommand>
{
    public Validator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.BankCode).NotEmpty().MaximumLength(50);
        RuleFor(x => x.BankName).MaximumLength(FieldLength.Name);
        RuleFor(x => x.AccountType).IsInEnum();
        RuleFor(x => x.AccountNumber).NotEmpty().MaximumLength(50);
        RuleFor(x => x.DocumentType).NotEmpty().MaximumLength(10);
        RuleFor(x => x.DocumentNumber).NotEmpty().MaximumLength(30);
        RuleFor(x => x.HolderName).NotEmpty().MaximumLength(FieldLength.Name);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(255).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Country).NotEmpty().Length(2).Matches(@"^[A-Z]{2}$");
        RuleFor(x => x.Currency).NotEmpty().Length(3).Matches(@"^[A-Z]{3}$");
    }
}
