namespace Ridesharing.Monolith.Users.Service.Dto.Response;

public sealed class UserResponseDto
{
    public Guid Id { get; init; }

    public required string Username { get; init; }

    public required string Email { get; init; }

    public required string Name { get; init; }

    public required string Surname { get; init; }

    public DateTimeOffset RegisteredAtUtc { get; init; }
}
