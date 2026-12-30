using System.Collections.Immutable;
using Valeria.Src.Core.Markdown;

namespace Valeria.Src.Features.Editor.Domain.Models;

/// <summary>
/// Represents a single heading node in the hierarchical table of contents tree.
/// </summary>
public sealed record TableOfContentsItem(
    string Id,
    string Title,
    string? SectionNumber,
    string? AnchorId,
    int Level,
    int Depth,
    BlockSourceSpan SourceSpan,
    ImmutableList<TableOfContentsItem> Children)
{
    public bool HasChildren => !Children.IsEmpty;
}
