using System.Net;
using System.Net.Http.Json;
using HouseholdExpenseManager.Api.DTOs.Session.Response;
using HouseholdExpenseManager.Api.Security;
using Microsoft.AspNetCore.Hosting;
using Xunit;

namespace HouseholdExpenseManager.Api.Tests.Fixtures;

internal static class OwnerTestSession
{
    public const string Username = "titular-teste";

    private static readonly string password = Guid.NewGuid().ToString("N");
    private static readonly string passwordHash = OwnerCredentials.HashPassword(password);

    public static void Configure(IWebHostBuilder builder)
    {
        builder.UseSetting("Owner:Username", Username);
        builder.UseSetting("Owner:PasswordHash", passwordHash);
    }

    public static async Task<string> GetCsrfAsync(HttpClient client)
    {
        CsrfResponse? csrf = await client.GetFromJsonAsync<CsrfResponse>("/api/session/csrf");
        return Assert.IsType<CsrfResponse>(csrf).Token;
    }

    public static async Task<HttpResponseMessage> LoginAsync(HttpClient client, string? token = null, bool valid = true)
    {
        token ??= await GetCsrfAsync(client);
        using HttpRequestMessage login = new(HttpMethod.Post, "/api/session/login")
        {
            Content = JsonContent.Create(new { username = Username, password = valid ? password : Guid.NewGuid().ToString("N") })
        };
        login.Headers.Add("X-CSRF-Token", token);
        HttpResponseMessage response = await client.SendAsync(login);
        Assert.Equal(valid ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, response.StatusCode);
        return response;
    }
}
