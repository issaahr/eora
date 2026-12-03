using HouseholdExpenseManager.Api.Adapters.Pluggy;
using HouseholdExpenseManager.Api.Services.Interfaces;
using Microsoft.AspNetCore.Antiforgery;
using HouseholdExpenseManager.Api.Exceptions;

namespace HouseholdExpenseManager.Api.Middlewares;

/// <summary>
/// Middleware responsÃ¡vel por capturar exceÃ§Ãµes nÃ£o tratadas durante o
/// processamento da requisiÃ§Ã£o e retornar uma resposta padronizada.
/// </summary>
public sealed class ExceptionMiddleware(
    RequestDelegate next,
    ILogger<ExceptionMiddleware> logger)
{
    /// <summary>
    /// Executa o prÃ³ximo middleware da pipeline e trata exceÃ§Ãµes nÃ£o capturadas.
    /// </summary>
    /// <param name="context">Contexto HTTP da requisiÃ§Ã£o.</param>
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (NotFoundException exception)
        {
            await ApiProblems.WriteAsync(context, StatusCodes.Status404NotFound, exception.Message);
        }
        catch (ConflictException exception)
        {
            await ApiProblems.WriteAsync(context, StatusCodes.Status409Conflict, exception.Message);
        }
        catch (BusinessException exception)
        {
            await ApiProblems.WriteAsync(context, StatusCodes.Status400BadRequest, exception.Message);
        }
        catch (BadHttpRequestException exception) when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            await ApiRequestLimits.RejectOversizedBodyAsync(context);
        }
        catch (AntiforgeryValidationException)
        {
            await ApiProblems.WriteAsync(context, StatusCodes.Status400BadRequest, "Token CSRF ausente ou inválido.");
        }
        catch (ImportWriteException error) when (error.IsConcurrencyConflict)
        {
            await ApiProblems.WriteAsync(context, StatusCodes.Status409Conflict,
                "O vínculo mudou em outra operação. Atualize e tente novamente.");
        }
        catch (PluggyReadException)
        {
            await ApiProblems.WriteAsync(context, StatusCodes.Status502BadGateway,
                "Não foi possível concluir a leitura na Pluggy. Tente novamente.");
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            logger.LogError(
                "Falha interna {ExceptionType}. Rastreamento {TraceId}.",
                exception.GetType().Name,
                context.TraceIdentifier
            );

            await ApiProblems.WriteAsync(context, StatusCodes.Status500InternalServerError);
        }
    }
}
