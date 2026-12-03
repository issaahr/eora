namespace HouseholdExpenseManager.Api.DTOs.Session.Response;

public sealed record SessionResponse(string Username, DateTimeOffset ExpiresAt, bool DemoEnabled = false,
    bool PluggyEnabled = false, bool PersonalLinkEnabled = false);
