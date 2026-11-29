using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace HouseholdExpenseManager.Api.Middlewares;

internal static class TrustedForwarding
{
    public static ForwardedHeadersOptions? ReadOptions(IConfiguration configuration)
    {
        if (configuration.GetValue<bool>("ForwardedHeaders_Enabled"))
        {
            throw new InvalidOperationException("Configure proxies explicitamente em Security:TrustedProxies.");
        }

        string[] proxies = configuration.GetSection("Security:TrustedProxies").Get<string[]>() ?? [];
        if (proxies.Length == 0)
        {
            return null;
        }

        ForwardedHeadersOptions options = new()
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            ForwardLimit = 1,
            RequireHeaderSymmetry = true
        };
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();

        foreach (string proxy in proxies)
        {
            if (!IPAddress.TryParse(proxy, out IPAddress? address))
            {
                throw new InvalidOperationException("Security:TrustedProxies deve conter endereços IP de proxies confiáveis.");
            }

            options.KnownProxies.Add(address);
        }

        return options;
    }
}
