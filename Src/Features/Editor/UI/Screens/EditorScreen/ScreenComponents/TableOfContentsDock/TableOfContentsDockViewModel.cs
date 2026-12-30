using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Reactive.Subjects;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Valeria.Src.Core.Mvvm;
using Valeria.Src.Features.Editor.Domain.Models;
using Valeria.Src.Features.Editor.Domain.Services;

namespace Valeria.Src.Features.Editor.UI.Screens.EditorScreen.ScreenComponents.TableOfContentsDock;

/// <summary>
/// Smart component view model managing the hierarchical table of contents tree,
/// default-collapsed subsection state, and heading selection navigation.
/// </summary>
public partial class TableOfContentsDockViewModel : ViewModelBase<TableOfContentsDockState>
{
    private readonly Subject<TableOfContentsItem> _headingSelectedSubject = new();

    public IObservable<TableOfContentsItem> HeadingSelected => _headingSelectedSubject;

    public TableOfContentsDockViewModel(bool isDockExpanded = false, bool showSectionNumbers = false)
        : base(new TableOfContentsDockState
        {
            IsDockExpanded = isDockExpanded,
            ShowSectionNumbers = showSectionNumbers
        })
    {
    }

    /// <summary>
    /// Replaces the table of contents tree when its structure, labels, numbering, or spans change.
    /// Automatically expands newly introduced top-level headings (and those gaining their first child)
    /// while keeping deeper subsections collapsed by default.
    /// Invoked by EditorViewModel after background markdown parsing completes.
    /// </summary>
    public void SetItems(ImmutableList<TableOfContentsItem> items)
    {
        ImmutableList<TableOfContentsItem> safeItems = items ?? ImmutableList<TableOfContentsItem>.Empty;
        if (TableOfContentsBuilder.AreStructurallyEqual(State.Items, safeItems))
            return;

        UpdateState(state => state with
        {
            Items = safeItems,
            ExpandedItemIds = ExpandNewRootItems(state.Items, safeItems, state.ExpandedItemIds)
        });
    }

    /// <summary>
    /// Sets whether heading section numbers are displayed next to chapter titles.
    /// Invoked by EditorViewModel when the heading numbering setting changes.
    /// </summary>
    public void SetShowSectionNumbers(bool showSectionNumbers)
    {
        if (State.ShowSectionNumbers == showSectionNumbers)
            return;

        UpdateState(state => state with { ShowSectionNumbers = showSectionNumbers });
    }

    /// <summary>
    /// Explicitly opens or collapses the table of contents dock panel.
    /// Invoked by EditorViewModel when coordinating mutually exclusive left docks.
    /// </summary>
    public void SetDockExpanded(bool isExpanded)
    {
        if (State.IsDockExpanded == isExpanded)
            return;

        UpdateState(state => state with { IsDockExpanded = isExpanded });
    }

    /// <summary>
    /// Clears cached items, expanded sections, and active heading selection so the next loaded document
    /// starts with its top-level headings expanded and all deeper subsections collapsed.
    /// Invoked by EditorViewModel when switching documents or creating a new note.
    /// </summary>
    public void ResetExpansion()
    {
        if (State.Items.IsEmpty && State.ExpandedItemIds.IsEmpty && State.ActiveItemId is null)
            return;

        UpdateState(state => state with
        {
            Items = ImmutableList<TableOfContentsItem>.Empty,
            ExpandedItemIds = ImmutableHashSet<string>.Empty,
            ActiveItemId = null
        });
    }

    private static ImmutableHashSet<string> ExpandNewRootItems(
        ImmutableList<TableOfContentsItem> previousItems,
        ImmutableList<TableOfContentsItem> nextItems,
        ImmutableHashSet<string> currentExpandedIds)
    {
        HashSet<string> previousRootsWithChildren = CollectRootIdsWithChildren(previousItems);
        ImmutableHashSet<string>.Builder builder = currentExpandedIds.ToBuilder();

        for (int i = 0; i < nextItems.Count; i++)
        {
            TableOfContentsItem root = nextItems[i];
            if (root.HasChildren && !previousRootsWithChildren.Contains(root.Id))
                builder.Add(root.Id);
        }

        return builder.ToImmutable();
    }

    private static HashSet<string> CollectRootIdsWithChildren(ImmutableList<TableOfContentsItem> items)
    {
        HashSet<string> ids = new(StringComparer.Ordinal);
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].HasChildren)
                ids.Add(items[i].Id);
        }

        return ids;
    }

    [ReactiveCommand]
    private void ToggleDockExpansion()
    {
        UpdateState(state => state with
        {
            IsDockExpanded = !state.IsDockExpanded
        });
    }

    [ReactiveCommand]
    private void ToggleItemExpansion(string itemId)
    {
        if (string.IsNullOrEmpty(itemId))
            return;

        UpdateState(state => state with
        {
            ExpandedItemIds = state.ExpandedItemIds.Contains(itemId)
                ? state.ExpandedItemIds.Remove(itemId)
                : state.ExpandedItemIds.Add(itemId)
        });
    }

    [ReactiveCommand]
    private void SelectHeading(TableOfContentsItem item)
    {
        if (item is null)
            return;

        UpdateState(state => state with { ActiveItemId = item.Id });
        _headingSelectedSubject.OnNext(item);
    }
}
