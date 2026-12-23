using CodeDesignPlus.Net.Microservice.Payments.Application.Banks.Commands.CreateBank;
using CodeDesignPlus.Net.Microservice.Payments.Application.Banks.Commands.UpdateBank;
using CodeDesignPlus.Net.Microservice.Payments.Application.Test.Common;
using Xunit;
using AppErrors = CodeDesignPlus.Net.Microservice.Payments.Application.Errors;

namespace CodeDesignPlus.Net.Microservice.Payments.Application.Test.Banks;

/// <summary>
/// The Super Admin administers the catalog of banks: a code enters once per country, and the code never changes
/// (pendings/809).
/// </summary>
public class BankCommandsTest
{
    private readonly Mock<IBankRepository> repository = new();
    private readonly Mock<IUserContext> user = new();
    private readonly Mock<IPubSub> pubsub = new();

    public BankCommandsTest()
    {
        user.SetupGet(x => x.IdUser).Returns(TestData.User);
        repository.Setup(x => x.CreateIfAbsentAsync(It.IsAny<BanksAggregate>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
    }

    [Fact]
    public async Task Create_CodeAlreadyInTheCountry_IsRejected()
    {
        // Arrange
        repository.Setup(x => x.FindByCodeAsync("CO", "1007", It.IsAny<CancellationToken>())).ReturnsAsync(BanksAggregate.Create(Guid.NewGuid(), "CO", "1007", "Bancolombia", null, false, TestData.User));

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => new CreateBankCommandHandler(repository.Object, user.Object, pubsub.Object).Handle(new CreateBankCommand(Guid.NewGuid(), "CO", "1007", "Bancolombia", null, false), CancellationToken.None).AsTask());

        // Assert
        Assert.Equal(AppErrors.BankAlreadyExists.GetCode(), exception.Code);
    }

    [Fact]
    public async Task Create_NewCode_IsStoredActive()
    {
        // Arrange
        BanksAggregate? stored = null;
        repository.Setup(x => x.CreateIfAbsentAsync(It.IsAny<BanksAggregate>(), It.IsAny<CancellationToken>())).Callback<BanksAggregate, CancellationToken>((x, _) => stored = x).ReturnsAsync(true);

        // Act
        await new CreateBankCommandHandler(repository.Object, user.Object, pubsub.Object).Handle(new CreateBankCommand(Guid.NewGuid(), "co", "1809", "Nu Bank", "901658107", false), CancellationToken.None);

        // Assert
        Assert.Equal(("CO", "1809", true), (stored!.Country, stored.Code, stored.IsActive));
    }

    [Fact]
    public async Task Update_UnknownBank_IsRejected()
    {
        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => new UpdateBankCommandHandler(repository.Object, user.Object, pubsub.Object).Handle(new UpdateBankCommand(Guid.NewGuid(), "Nu Bank", null, false, true), CancellationToken.None).AsTask());

        // Assert
        Assert.Equal(AppErrors.BankNotFound.GetCode(), exception.Code);
    }
}
