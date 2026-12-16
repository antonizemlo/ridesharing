namespace Ridesharing.Monolith.Users.Service.Dto.Response;

public sealed class LoginResponseDto
{
    public required string AccessToken { get; init; }

    public string TokenType => "Bearer";

    public int ExpiresIn { get; init; }
}