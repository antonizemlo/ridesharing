namespace Ridesharing.Monolith.Users.Service.Dto.Response;

public sealed class RegisterResponseDto
{
    public Guid Id { get; init; }

    public required string Username { get; init; }

    public required string Email { get; init; }
}