namespace CodeDesignPlus.Net.Microservice.Payments.Domain;

/// <summary>
/// A bank of the catalog of a country: where a beneficiary keeps its account (pendings/809).
/// </summary>
/// <remarks>
/// <para>
/// The catalog belongs to the platform, not to a gateway: the beneficiary stores <see cref="Code"/>, the clearing code
/// of the bank in its country (in Colombia, the ACH code), and each gateway translates it to its own id when it quotes
/// and pays. Changing the gateway therefore does not invalidate any account.
/// </para>
/// <para>
/// The country and the code are its key and never change; the Super Admin can rename it, correct its legal id and
/// deactivate it. It is never deleted: the beneficiaries keep its code.
/// </para>
/// </remarks>
public class BanksAggregate(Guid id) : AggregateRootBase(id)
{
    /// <summary>
    /// Namespace of the ids derived from the key. Changing it would duplicate every seeded bank.
    /// </summary>
    private static readonly Guid IdNamespace = Guid.Parse("8b3e5f21-7c4d-4a96-b2e8-1d6f0a9c3e47");

    /// <summary>
    /// ISO 3166-1 alpha-2 country of the bank.
    /// </summary>
    public string Country { get; private set; } = null!;

    /// <summary>
    /// The clearing code of the bank in its country (in Colombia, the ACH code).
    /// </summary>
    public string Code { get; private set; } = null!;

    /// <summary>
    /// The name people read.
    /// </summary>
    public string Name { get; private set; } = null!;

    /// <summary>
    /// The legal id of the bank in its country (in Colombia, the NIT without its check digit), when it is known.
    /// </summary>
    public string? LegalId { get; private set; }

    /// <summary>
    /// Whether it is an electronic deposit or a wallet (Nequi, Daviplata) and not a bank account.
    /// </summary>
    public bool IsElectronicDeposit { get; private set; }

    /// <summary>
    /// The id of the bank of a country and a code: always the same for the same key, so the seed finds what it created.
    /// </summary>
    /// <param name="country">ISO 3166-1 alpha-2 country.</param>
    /// <param name="code">The clearing code of the bank.</param>
    /// <returns>The deterministic id.</returns>
    public static Guid IdFor(string country, string code) => DeterministicGuid.Create(IdNamespace, $"{country.Trim().ToUpperInvariant()}|{code.Trim()}");

    /// <summary>
    /// Adds a bank to the catalog of a country.
    /// </summary>
    /// <param name="id">The id of the bank.</param>
    /// <param name="country">ISO 3166-1 alpha-2 country.</param>
    /// <param name="code">The clearing code of the bank in its country.</param>
    /// <param name="name">The name people read.</param>
    /// <param name="legalId">The legal id of the bank, when known.</param>
    /// <param name="isElectronicDeposit">Whether it is an electronic deposit or a wallet.</param>
    /// <param name="createdBy">Who added it.</param>
    /// <returns>The bank, active.</returns>
    public static BanksAggregate Create(Guid id, string country, string code, string name, string? legalId, bool isElectronicDeposit, Guid createdBy)
    {
        DomainGuard.GuidIsEmpty(id, Errors.BankIdCannotBeEmpty);
        DomainGuard.IsNullOrEmpty(country, Errors.CountryCannotBeNullOrEmpty);
        DomainGuard.IsTrue(country.Trim().Length != 2, Errors.CountryCannotBeGreaterThan2Characters);
        DomainGuard.IsNullOrWhiteSpace(code, Errors.BankCodeIsRequired);
        DomainGuard.IsNullOrWhiteSpace(name, Errors.BankNameIsRequired);

        var aggregate = new BanksAggregate(id)
        {
            Country = country.Trim().ToUpperInvariant(),
            Code = code.Trim(),
            Name = name.Trim(),
            LegalId = Normalize(legalId),
            IsElectronicDeposit = isElectronicDeposit,
            IsActive = true,
            CreatedBy = createdBy,
            CreatedAt = SystemClock.Instance.GetCurrentInstant()
        };

        aggregate.AddEvent(BankCreatedDomainEvent.Create(id, aggregate.Country, aggregate.Code, aggregate.Name, aggregate.IsElectronicDeposit));

        return aggregate;
    }

    /// <summary>
    /// Changes what the Super Admin can change of a bank. The country and the code do not change.
    /// </summary>
    /// <param name="name">The name people read.</param>
    /// <param name="legalId">The legal id of the bank, when known.</param>
    /// <param name="isElectronicDeposit">Whether it is an electronic deposit or a wallet.</param>
    /// <param name="isActive">Whether it is offered in the forms; an inactive bank keeps its beneficiaries.</param>
    /// <param name="updatedBy">Who changed it.</param>
    public void Update(string name, string? legalId, bool isElectronicDeposit, bool isActive, Guid updatedBy)
    {
        DomainGuard.IsNullOrWhiteSpace(name, Errors.BankNameIsRequired);

        Name = name.Trim();
        LegalId = Normalize(legalId);
        IsElectronicDeposit = isElectronicDeposit;
        IsActive = isActive;
        UpdatedBy = updatedBy;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        AddEvent(BankUpdatedDomainEvent.Create(Id, Country, Code, Name, IsElectronicDeposit, IsActive));
    }

    /// <summary>
    /// Completes, from the seed, what a bank stored without it does not have. Never overwrites what is set.
    /// </summary>
    /// <param name="legalId">The legal id of the seed.</param>
    /// <returns><see langword="true"/> when something was completed.</returns>
    public bool CompleteFrom(string? legalId)
    {
        var seeded = Normalize(legalId);

        if (LegalId is not null || seeded is null)
        {
            return false;
        }

        LegalId = seeded;
        UpdatedBy = CodeDesignPlus.Net.Core.Abstractions.Users.SystemUser.Id;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        return true;
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
