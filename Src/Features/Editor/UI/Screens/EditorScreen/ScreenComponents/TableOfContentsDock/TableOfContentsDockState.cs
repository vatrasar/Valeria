using System.Collections.Immutable;
using Valeria.Src.Features.Editor.Domain.Models;

namespace Valeria.Src.Features.Editor.UI.Screens.EditorScreen.ScreenComponents.TableOfContentsDock;

/// <summary>
/// Immutable state of the collapsible table of contents dock component.
/// </summary>
public sealed record TableOfContentsDockState
{
    public bool IsDockExpanded { get; init; }

    public ImmutableList<TableOfContentsItem> Items { get; init; } = ImmutableList<TableOfContentsItem>.Empty;

    public ImmutableHashSet<string> ExpandedItemIds { get; init; } = ImmutableHashSet<string>.Empty;

    public bool ShowSectionNumbers { get; init; }

    public string? ActiveItemId { get; init; }

    public bool HasItems => !Items.IsEmpty;
}
