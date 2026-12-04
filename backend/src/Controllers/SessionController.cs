using Eora.Api.Configuration;
using Eora.Api.Adapters.Pluggy;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Eora.Api.Entities;
using Eora.Api.Data;
using Eora.Api.DTOs.Session.Request;
using Eora.Api.DTOs.Session.Response;
using Eora.Api.Middlewares;
using Eora.Api.Security;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Eora.Api.Controllers;

[ApiController]
[Route("api/session")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
public sealed class SessionController(BrowserSessions sessions, IAntiforgery antiforgery, BankConnectionSettings settings, AppDbContext database) : ControllerBase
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
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    public async Task<ActionResult<SessionResponse>> Login(
        [Required(ErrorMessage = "Informe o corpo da requisição.")] LoginRequest request)
    {
        CancellationToken cancellationToken = HttpContext.RequestAborted;
        EoraUser? user = await sessions.AuthenticateAsync(request.Username, request.Password, cancellationToken);
        if (user is null)
        {
            return Unauthorized(ApiProblems.Create(
                HttpContext, StatusCodes.Status401Unauthorized, "Usuário ou senha inválidos."));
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
        return Ok(await CreateResponseAsync(user.Username, user.Workspace.Id, expiresAt));
    }

    /// <summary>Consulta a identidade da sessão atual.</summary>
    /// <returns>Usuário autenticado.</returns>
    [HttpGet]
    [Authorize]
    [ProducesResponseType<SessionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    public async Task<ActionResult<SessionResponse>> Get()
    {
        AuthenticateResult ticket = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return ticket.Properties?.ExpiresUtc is { } expiration && User.Identity?.Name is { } username
            ? Ok(await CreateResponseAsync(username, database.WorkspaceId, expiration))
            : Unauthorized();
    }

    private async Task<SessionResponse> CreateResponseAsync(string username, Guid workspaceId, DateTimeOffset expiration) =>
        new(username, expiration, settings.Profile == BankConnectionProfile.Demo, settings.UsesWidget,
            await PluggyPersonalAccess.AllowsAsync(database, settings, workspaceId, HttpContext.RequestAborted), settings.ConfigurationUnavailable);

    /// <summary>Encerra a sessão atual e revoga seu identificador.</summary>
    /// <returns>Resposta sem conteúdo após remover o cookie.</returns>
    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    public async Task<IActionResult> Logout()
    {
        await sessions.EndAsync(User, HttpContext.RequestAborted);
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }
}
