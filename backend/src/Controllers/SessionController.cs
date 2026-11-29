using System.Security.Claims;
using HouseholdExpenseManager.Api.Entities;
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
public sealed class SessionController(BrowserSessions sessions, IAntiforgery antiforgery) : ControllerBase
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

    /// <summary>Autentica o usuário e inicia uma sessão privada.</summary>
    /// <param name="request">Credenciais de um usuário provisionado.</param>
    /// <returns>Identidade autenticada e cookie de sessão.</returns>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<SessionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    public async Task<ActionResult<SessionResponse>> Login(LoginRequest request)
    {
        CancellationToken cancellationToken = HttpContext.RequestAborted;
        EoraUser? user = await sessions.AuthenticateAsync(request.Username, request.Password, cancellationToken);
        if (user is null)
        {
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Usuário ou senha inválidos.");
        }

        (string token, DateTimeOffset expiresAt) = await sessions.StartAsync(user.Id, User, cancellationToken);
        ClaimsIdentity identity = new(
            [
                new(ClaimTypes.NameIdentifier, user.Id.ToString("D")),
                new(ClaimTypes.Name, user.Username),
                new(WorkspaceScope.Claim, user.Workspace.Id.ToString("D")),
                new(BrowserSessions.SessionIdClaim, token)
            ],
            CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { ExpiresUtc = expiresAt, IsPersistent = true });
        return Ok(new SessionResponse(user.Username, expiresAt));
    }

    /// <summary>Consulta a identidade da sessão atual.</summary>
    /// <returns>Usuário autenticado.</returns>
    [HttpGet]
    [Authorize]
    [ProducesResponseType<SessionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<SessionResponse>> Get()
    {
        AuthenticateResult ticket = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return ticket.Properties?.ExpiresUtc is { } expiration && User.Identity?.Name is { } username
            ? Ok(new SessionResponse(username, expiration))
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
        await sessions.EndAsync(User, HttpContext.RequestAborted);
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }
}
