using Eora.Api.Enums;

namespace Eora.Api.Entities;

public class Transaction
{
    public Guid? WorkspaceId { get; set; }
    public const int DescriptionMaxLength = 250;
    public const int AmountPrecision = 18;
    public const int AmountScale = 2;

    public int Id { get; set; }
    public bool IsStricken { get; set; }
    public uint Version { get; set; }

    public required string Description { get; set; }

    public decimal Amount { get; set; }

    public TransactionType Type { get; set; }

    public int? PersonId { get; set; }

    public Person? Person { get; set; }
    public int? AccountId { get; set; }
    public Account? Account { get; set; }
    public int? DestinationAccountId { get; set; }
    public Account? DestinationAccount { get; set; }
    public DateOnly? TransactionDate { get; set; }
    public DateOnly? BillingDueDate { get; set; }
    public DateOnly? BillingForecastMonth { get; set; }
    public BillingForecastEvidence? BillingForecastEvidence { get; set; }
    public int? BillingForecastRuleVersion { get; set; }
    public DateOnly? ReviewedBillingMonth { get; set; }
    public TransactionOrigin? Origin { get; set; }
    public int? CategoryId { get; set; }
    public Category? Category { get; set; }
    public bool CategoryManuallySet { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
