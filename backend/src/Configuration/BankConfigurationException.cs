namespace Eora.Api.Configuration;

// Os diagnósticos de configuração citam apenas as opções, nunca os valores recebidos.
internal sealed class BankConfigurationException(string message) : InvalidOperationException(message);
