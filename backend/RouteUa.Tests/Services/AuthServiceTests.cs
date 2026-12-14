using RouteUa.Application.Dtos.Auth;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Services;
using RouteUa.Tests.TestHelpers;

namespace RouteUa.Tests.Services;

// Вхід у систему: правильні/неправильні дані, вимкнений користувач, claims для кур'єра й адміна.
public class AuthServiceTests
{
    private readonly FakeTokenService _tokenService = new();

    private AuthService CreateService(TestDbContext db, FakeCurrentUser? currentUser = null) =>
        new(db, new FakePasswordHasher(), _tokenService, currentUser ?? new FakeCurrentUser());

    private static LoginRequestDto Request(string login, string password) => new() { Login = login, Password = password };

    [Fact]
    public async Task Login_WithCorrectPassword_ReturnsTokenAndUser()
    {
        var service = CreateService(TestData.CreateDb());

        var result = await service.Login(Request("owner", "Demo123!"), CancellationToken.None);

        Assert.Equal("test-token", result.Token);
        Assert.Equal("Owner", result.User.Role);
        Assert.Equal(TestData.BusinessA, result.User.BusinessId);
    }

    [Theory]
    [InlineData("owner", "wrong")]
    [InlineData("nobody", "Demo123!")]
    public async Task Login_WithWrongLoginOrPassword_ThrowsUnauthorized(string login, string password)
    {
        var service = CreateService(TestData.CreateDb());

        var error = await Assert.ThrowsAsync<UnauthorizedException>(() => service.Login(Request(login, password), CancellationToken.None));
        Assert.Equal("Невірний логін або пароль.", error.Message);
    }

    [Fact]
    public async Task Login_WhenUserDisabled_ThrowsForbidden()
    {
        var service = CreateService(TestData.CreateDb());

        await Assert.ThrowsAsync<ForbiddenException>(() => service.Login(Request("blocked", "Demo123!"), CancellationToken.None));
    }

    [Fact]
    public async Task Login_Courier_PutsCourierIdIntoToken()
    {
        var service = CreateService(TestData.CreateDb());

        await service.Login(Request("courier1", "Demo123!"), CancellationToken.None);

        Assert.Equal(10, _tokenService.LastUser!.CourierId);
        Assert.Equal("Courier", _tokenService.LastUser.Role);
    }

    [Fact]
    public async Task Login_PlatformAdmin_HasNoBusiness()
    {
        var service = CreateService(TestData.CreateDb());

        await service.Login(Request("admin", "Demo123!"), CancellationToken.None);

        Assert.Null(_tokenService.LastUser!.BusinessId);
    }

    [Fact]
    public async Task GetCurrentUser_ReturnsUserFromToken()
    {
        var service = CreateService(TestData.CreateDb(), new FakeCurrentUser { UserId = 2 });

        var user = await service.GetCurrentUser(CancellationToken.None);

        Assert.Equal("courier1", user.Login);
        Assert.Equal(10, user.CourierId);
    }

    [Fact]
    public async Task GetDemoAccounts_ReturnsOnlyActiveDemoUsers_InFixedOrder()
    {
        var accounts = await CreateService(TestData.CreateDb()).GetDemoAccounts(CancellationToken.None);

        Assert.Equal("owner", accounts[0].Login);
        Assert.Contains(accounts, a => a is { Login: "courier1", Role: "Courier", Label: "Кур'єр 1" });
        Assert.DoesNotContain(accounts, a => a.Login == "blocked");
    }
}
