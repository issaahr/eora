using HouseholdExpenseManager.Api.Exceptions;

namespace HouseholdExpenseManager.Api.Middlewares;

/// <summary>
/// Middleware responsável por capturar exceções não tratadas durante o
/// processamento da requisição e retornar uma resposta padronizada.
/// </summary>
public sealed class ExceptionMiddleware(
    RequestDelegate next,
    ILogger<ExceptionMiddleware> logger)
{
    /// <summary>
    /// Executa o próximo middleware da pipeline e trata exceções não capturadas.
    /// </summary>
    /// <param name="context">Contexto HTTP da requisição.</param>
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
