using System.ComponentModel.DataAnnotations;

namespace Eora.Api.DTOs.Transaction.Request;

public sealed class ImportedEntryVisibilityRequest
{
    [Required]
    public bool? IsStricken { get; init; }
}
