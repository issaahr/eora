using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace HouseholdExpenseManager.Api.Middlewares;

internal static class ApiProblems
{
    public static string Title(int status) => status switch
    {
        StatusCodes.Status400BadRequest => "Requisição inválida.",
        StatusCodes.Status401Unauthorized => "Autenticação necessária.",
        StatusCodes.Status403Forbidden => "Acesso negado.",
        StatusCodes.Status404NotFound => "Recurso não encontrado.",
        StatusCodes.Status405MethodNotAllowed => "Método não permitido.",
        StatusCodes.Status409Conflict => "Conflito na operação.",
        StatusCodes.Status413PayloadTooLarge => "O corpo da requisição excede o limite.",
        StatusCodes.Status415UnsupportedMediaType => "Tipo de conteúdo não suportado.",
        StatusCodes.Status429TooManyRequests => "Limite de requisições atingido.",
        StatusCodes.Status500InternalServerError => "Erro interno do servidor.",
        _ => "Não foi possível concluir a requisição."
    };

    public static ProblemDetails Create(HttpContext context, int status, string? title = null, string? detail = null)
    {
        ProblemDetails problem = new() { Status = status, Title = title ?? Title(status), Detail = detail };
        Complete(context, problem);
        return problem;
    }

    public static Task WriteAsync(HttpContext context, int status, string? detail = null) =>
        Results.Problem(Create(context, status, detail: detail)).ExecuteAsync(context);

    public static void Complete(HttpContext context, ProblemDetails problem)
    {
        if (problem is ValidationProblemDetails)
        {
            problem.Title = "Confira os campos informados.";
        }

        problem.Instance ??= context.Request.Path;
        problem.Extensions["traceId"] = context.TraceIdentifier;
    }

    public static void ConfigureBindingMessages(DefaultModelBindingMessageProvider messages)
    {
        messages.SetMissingBindRequiredValueAccessor(field => $"Informe o campo {field}.");
        messages.SetMissingKeyOrValueAccessor(() => "Informe a chave e o valor.");
        messages.SetMissingRequestBodyRequiredValueAccessor(() => "Informe o corpo da requisição.");
        messages.SetValueMustNotBeNullAccessor(_ => "O campo é obrigatório.");
        messages.SetAttemptedValueIsInvalidAccessor((_, field) => $"O campo {field} é inválido.");
        messages.SetNonPropertyAttemptedValueIsInvalidAccessor(_ => "O valor informado é inválido.");
        messages.SetUnknownValueIsInvalidAccessor(field => $"O campo {field} é inválido.");
        messages.SetNonPropertyUnknownValueIsInvalidAccessor(() => "O valor informado é inválido.");
        messages.SetValueIsInvalidAccessor(_ => "O valor informado é inválido.");
        messages.SetValueMustBeANumberAccessor(field => $"O campo {field} deve ser um número.");
        messages.SetNonPropertyValueMustBeANumberAccessor(() => "Informe um número.");
    }

    public static void LocalizeBindingErrors(ModelStateDictionary modelState)
    {
        foreach (ModelStateEntry entry in modelState.Values)
        {
            for (int index = 0; index < entry.Errors.Count; index++)
            {
                if (entry.Errors[index].Exception is not null)
                {
                    entry.Errors[index] = new ModelError("O valor informado é inválido.");
                }
            }
        }
    }
}
