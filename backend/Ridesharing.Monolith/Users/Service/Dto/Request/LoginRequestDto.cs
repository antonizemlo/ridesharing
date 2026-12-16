using System.ComponentModel.DataAnnotations;

namespace Ridesharing.Monolith.Users.Service.Dto.Request;

public sealed class LoginRequestDto
{
    [Required]
    [EmailAddress]
    public required string Email { get; init; }

    [Required]
    public required string Password { get; init; }
}