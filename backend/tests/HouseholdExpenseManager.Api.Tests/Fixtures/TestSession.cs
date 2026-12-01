using System.Net;
using System.Net.Http.Json;
using HouseholdExpenseManager.Api.DTOs.Session.Response;
using HouseholdExpenseManager.Api.Security;
using HouseholdExpenseManager.Api.Data;
using HouseholdExpenseManager.Api.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.AspNetCore.Hosting;
using Xunit;

namespace HouseholdExpenseManager.Api.Tests.Fixtures;

internal static class TestSession
{
    public const string Username = "usuario-teste";
    public const string OtherUsername = "outro-usuario-teste";

    private static readonly string password = Guid.NewGuid().ToString("N");


    public static void Configure(IWebHostBuilder builder)
    {
        string name = Guid.NewGuid().ToString();
        InMemoryDatabaseRoot root = new();
        using AppDbContext database = new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(name, root).Options, new WorkspaceScope(() => null));
        foreach (string username in new[] { Username, OtherUsername })
        {
            database.Users.Add(CreateUser(username));
        }
        database.SaveChanges();

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(name, root));
        });
    }

    public static EoraUser CreateUser(string username)
    {
        string normalized = username.ToUpperInvariant();
        return new EoraUser
        {
            Username = username, NormalizedUsername = normalized,
            PasswordHash = new PasswordHasher<string>().HashPassword(normalized, password)
        };
    }

    public static async Task<string> GetCsrfAsync(HttpClient client)
    {
        CsrfResponse? csrf = await client.GetFromJsonAsync<CsrfResponse>("/api/session/csrf");
        return Assert.IsType<CsrfResponse>(csrf).Token;
    }

    public static async Task<HttpResponseMessage> LoginAsync(HttpClient client, string? token = null, bool valid = true, string username = Username)
    {
        token ??= await GetCsrfAsync(client);
        using HttpRequestMessage login = new(HttpMethod.Post, "/api/session/login")
        {
            Content = JsonContent.Create(new { username, password = valid ? password : Guid.NewGuid().ToString("N") })
        };
        login.Headers.Add("X-CSRF-Token", token);
        HttpResponseMessage response = await client.SendAsync(login);
        Assert.Equal(valid ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, response.StatusCode);
        return response;
    }
}
