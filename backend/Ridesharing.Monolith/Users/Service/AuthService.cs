using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Ridesharing.Monolith.Users.Domain;
using Ridesharing.Monolith.Users.Service.Adapters;
using Ridesharing.Monolith.Users.Service.Dto.Request;
using Ridesharing.Monolith.Users.Service.Dto.Response;

namespace Ridesharing.Monolith.Users.Service;

public sealed class AuthService(
    UserManager<UserEntity> userManager,
    IAccessTokenAdapter tokenAdapter) : IAuthService
{
    public async Task<RegisterResponseDto> RegisterAsync(
        RegisterRequestDto request)
    {
        var username = request.Username.Trim();
        var email = request.Email.Trim();

        if (string.IsNullOrWhiteSpace(username) ||
            string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(request.Name) ||
            string.IsNullOrWhiteSpace(request.Surname))
        {
            throw new ArgumentException(
                "Required fields cannot be empty.");
        }

        var user = new UserEntity
        {
            Id = Guid.NewGuid(),
            UserName = username,
            Email = email,
            Name = request.Name.Trim(),
            Surname = request.Surname.Trim(),
            RegisteredAtUtc = DateTimeOffset.UtcNow
        };

        var result = await userManager.CreateAsync(
            user,
            request.Password);

        if (!result.Succeeded)
        {
            var errors = string.Join(
                "; ",
                result.Errors.Select(x => x.Description));

            throw new ArgumentException(errors);
        }

        return new RegisterResponseDto
        {
            Id = user.Id,
            Username = user.UserName!,
            Email = user.Email!
        };
    }

    public async Task<LoginResponseDto?> LoginAsync(
        LoginRequestDto request)
    {
        var email = request.Email.Trim();

        var user = await userManager.FindByEmailAsync(email);

        if (user is null)
        {
            return null;
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            return null;
        }

        var validPassword = await userManager
            .CheckPasswordAsync(user, request.Password);

        if (!validPassword)
        {
            await userManager.AccessFailedAsync(user);
            return null;
        }

        await userManager.ResetAccessFailedCountAsync(user);

        return tokenAdapter.GenerateToken(user);
    }
}