using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Auth;
using RouteUa.Application.Common;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Services;

// Вхід у систему (видача JWT) і дані поточного користувача.
public class AuthService
{
    private readonly IAppDbContext _db;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITokenService _tokenService;
    private readonly ICurrentUser _currentUser;

    public AuthService(IAppDbContext db, IPasswordHasher passwordHasher, ITokenService tokenService, ICurrentUser currentUser)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
        _currentUser = currentUser;
    }

    public async Task<Result<LoginResponseDto>> Login(LoginRequestDto request, CancellationToken cancellationToken)
    {
        var user = await LoadUser(u => u.Login == request.Login.Trim(), cancellationToken);

        // Однакове повідомлення для «немає логіна» і «невірний пароль» — щоб не підказувати, які логіни існують.
        if (user == null || !_passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            return new Refusal(401, "Невірний логін або пароль.");
        }
        if (!user.IsActive)
        {
            return new Refusal(403, "Обліковий запис вимкнено. Зверніться до власника бізнесу.");
        }
        if (user.Business is { IsActive: false })
        {
            return new Refusal(403, "Бізнес заблоковано на платформі. Зверніться до адміністратора.");
        }

        var tokenData = new TokenUserData(user.Id, user.Login, user.Role.Code, user.BusinessId, user.Courier?.Id);
        var (token, expiresAt) = _tokenService.CreateToken(tokenData);
        return new LoginResponseDto(token, expiresAt, ToDto(user));
    }

    public async Task<CurrentUserDto> GetCurrentUser(CancellationToken cancellationToken)
    {
        var user = await LoadUser(u => u.Id == _currentUser.UserId, cancellationToken)
            ?? throw new NotFoundException("Користувача не знайдено.");
        return ToDto(user);
    }

    // Облікові записи з database/seed.sql для кнопок швидкого входу. Викликається лише в демо-режимі (AuthController).
    public const string DemoPassword = "Demo123!";

    private static readonly Dictionary<string, string> DemoLabels = new()
    {
        ["owner"] = "Власник", ["dispatcher"] = "Диспетчер", ["admin"] = "Адмін",
        ["courier1"] = "Кур'єр 1", ["courier2"] = "Кур'єр 2", ["courier3"] = "Кур'єр 3", ["courier4"] = "Кур'єр 4",
    };

    public async Task<List<DemoAccountDto>> GetDemoAccounts(CancellationToken cancellationToken)
    {
        var logins = DemoLabels.Keys.ToList();
        var users = await _db.Users.Where(u => logins.Contains(u.Login) && u.IsActive)
            .Select(u => new { u.Login, u.FullName, Role = u.Role.Code }).ToListAsync(cancellationToken);
        return users.OrderBy(u => logins.IndexOf(u.Login))
            .Select(u => new DemoAccountDto(u.Login, DemoPassword, DemoLabels[u.Login], u.FullName, u.Role)).ToList();
    }

    // Користувач разом з роллю, бізнесом і записом кур'єра (якщо є).
    private Task<User?> LoadUser(System.Linq.Expressions.Expression<Func<User, bool>> filter, CancellationToken cancellationToken)
    {
        return _db.Users
            .Include(u => u.Role)
            .Include(u => u.Business)
            .Include(u => u.Courier)
            .FirstOrDefaultAsync(filter, cancellationToken);
    }

    private static CurrentUserDto ToDto(User user) => new(
        user.Id,
        user.Login,
        user.FullName,
        user.Role.Code,
        user.Role.Name,
        user.BusinessId,
        user.Business?.Name,
        user.Courier?.Id);
}
