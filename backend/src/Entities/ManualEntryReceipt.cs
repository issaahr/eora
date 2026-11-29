namespace HouseholdExpenseManager.Api.Entities;

public sealed class ManualEntryReceipt
{
    public Guid WorkspaceId { get; set; }
    public Guid Id { get; init; }
    public required string RequestHash { get; init; }
    public int? TransactionId { get; set; }
    public Transaction? Transaction { get; set; }
}
