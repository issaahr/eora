using Eora.Api.Enums;

namespace Eora.Api.Data.Ingestion;

internal sealed class IngestionSource
{
    public Guid Id { get; init; }
    public Guid WorkspaceId { get; init; }
    public IngestionSourceKind Kind { get; init; }
}
