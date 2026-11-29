using System.ComponentModel.DataAnnotations;

namespace HouseholdExpenseManager.Api.DTOs.Session.Request;

public sealed record LoginRequest(
    [Required, StringLength(100)] string Username,
    [Required, StringLength(1024)] string Password);
