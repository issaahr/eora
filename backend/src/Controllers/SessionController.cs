using System.Security.Claims;
using HouseholdExpenseManager.Api.Data;
using Microsoft.EntityFrameworkCore;
using HouseholdExpenseManager.Api.DTOs.Session.Request;
using HouseholdExpenseManager.Api.DTOs.Session.Response;
using HouseholdExpenseManager.Api.Security;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HouseholdExpenseManager.Api.Controllers;

[ApiController]
[Route("api/session")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
public sealed class SessionController(OwnerCredentials owner, OwnerSessions sessions, IAntiforgery antiforgery, AppDbContext database) : ControllerBase
{
    /// <summary>Emite o token que acompanha a próxima gravação da sessão atual.</summary>
    /// <returns>Token para enviar no cabeçalho X-CSRF-Token.</returns>
    [HttpGet("csrf")]
    [AllowAnonymous]
    [ProducesResponseType<CsrfResponse>(StatusCodes.Status200OK)]
    public ActionResult<CsrfResponse> GetCsrf()
    {
        AntiforgeryTokenSet tokens = antiforgery.GetAndStoreTokens(HttpContext);
        return Ok(new CsrfResponse(tokens.RequestToken!));
    }

    /// <summary>Autentica o titular e inicia uma sessão privada.</summary>
    /// <param name="request">Credenciais do titular configurado no servidor.</param>
    /// <returns>Identidade autenticada e cookie de sessão.</returns>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<SessionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    public async Task<ActionResult<SessionResponse>> Login(LoginRequest request)
    {
        if (!owner.Matches(request.Username, request.Password))
        {
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Usuário ou senha inválidos.");
        }

        sessions.End(User.FindFirstValue(OwnerSessions.SessionIdClaim));
        Guid? workspace = await database.PersonalWorkspaces
            .Where(space => database.Users.Any(user => user.Id == space.UserId && user.NormalizedUsername == UserProvisioningCommand.NormalizeUsername(owner.Username)))
            .Select(space => (Guid?)space.Id)
            .SingleOrDefaultAsync(HttpContext.RequestAborted);
        if (workspace is null) return Unauthorized();

        (string id, DateTimeOffset expiresAt) = sessions.Create();
        ClaimsIdentity identity = new(
            [
                new(ClaimTypes.NameIdentifier, OwnerCredentials.Subject),
                new(ClaimTypes.Name, owner.Username),
                new(WorkspaceScope.Claim, workspace.Value.ToString("D")),
                new(OwnerSessions.SessionIdClaim, id)
            ],
            CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { ExpiresUtc = expiresAt });
        return Ok(new SessionResponse(owner.Username, expiresAt));
    }

    /// <summary>Consulta a identidade da sessão atual.</summary>
    /// <returns>Titular autenticado.</returns>
    [HttpGet]
    [Authorize]
    [ProducesResponseType<SessionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<SessionResponse> Get()
    {
        DateTimeOffset? expiresAt = sessions.GetExpiration(User.FindFirstValue(OwnerSessions.SessionIdClaim));
        return expiresAt is { } expiration
            ? Ok(new SessionResponse(owner.Username, expiration))
            : Unauthorized();
    }

    /// <summary>Encerra a sessão atual e revoga seu identificador.</summary>
    /// <returns>Resposta sem conteúdo após remover o cookie.</returns>
    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout()
    {
        sessions.End(User.FindFirstValue(OwnerSessions.SessionIdClaim));
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }
}
