using System.ComponentModel.DataAnnotations;

namespace HouseholdExpenseManager.Api.DTOs.Session.Request;

public sealed record LoginRequest(
    [Required(ErrorMessage = "Informe o usuário."), StringLength(100, ErrorMessage = "Use até 100 caracteres no usuário.")]
    string Username,
    [Required(ErrorMessage = "Informe a senha."), StringLength(1024, ErrorMessage = "Use até 1024 caracteres na senha.")]
    string Password);
