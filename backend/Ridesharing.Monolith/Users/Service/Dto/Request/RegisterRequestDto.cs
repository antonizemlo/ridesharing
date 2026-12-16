using System.ComponentModel.DataAnnotations;

namespace Ridesharing.Monolith.Users.Service.Dto.Request;

public sealed class RegisterRequestDto
{
    [Required]
    [StringLength(256, MinimumLength = 3)]
    public required string Username { get; init; }

    [Required]
    [EmailAddress]
    [StringLength(256)]
    public required string Email { get; init; }

    [Required]
    [MinLength(8)]
    public required string Password { get; init; }

    [Required]
    [StringLength(100)]
    public required string Name { get; init; }

    [Required]
    [StringLength(100)]
    public required string Surname { get; init; }
}