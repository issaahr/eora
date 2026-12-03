using System.Text;

namespace Eora.Api.Entities;

public sealed class Category
{
    public Guid WorkspaceId { get; set; }
    public const int NameMaxLength = 150;

    public int Id { get; set; }
    public required string Name { get; set; }
    public required string NormalizedName { get; set; }

    internal static string NormalizeName(string name) =>
        name.Trim().Normalize(NormalizationForm.FormC).ToUpperInvariant();
}
