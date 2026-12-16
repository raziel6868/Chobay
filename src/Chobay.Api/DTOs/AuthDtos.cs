using System.ComponentModel.DataAnnotations;

namespace Chobay.Api.DTOs;

public record RegisterRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(8), MaxLength(100)] string Password,
    [Required, MaxLength(100)] string DisplayName);

public record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

public record UserDto(
    int Id,
    string Email,
    string DisplayName,
    bool IsSellerVerified,
    int AdminPermissions);
