using System;
using System.Collections.Immutable;
using ReactiveUI;
using Valeria.Src.Core.Markdown;
using Valeria.Src.Features.Editor.Domain.Models;
using Valeria.Src.Features.Editor.Domain.Services;
using Valeria.Src.Features.Editor.UI.Screens.EditorScreen.ScreenComponents.TableOfContentsDock;
using Xunit;

namespace Valeria.Tests.FeaturesTests.EditorTests.ViewModelsTests;

public sealed class TableOfContentsDockViewModelTests
{
    [Fact]
    public void InitialState_DockAndAllSectionsCollapsedByDefault()
    {
        TableOfContentsDockViewModel viewModel = new();

        Assert.False(viewModel.State.IsDockExpanded);
        Assert.Empty(viewModel.State.Items);
        Assert.Empty(viewModel.State.ExpandedItemIds);
        Assert.Null(viewModel.State.ActiveItemId);
    }

    [Fact]
    public void ToggleDockExpansion_TogglesExpandedState()
    {
        TableOfContentsDockViewModel viewModel = new();

        viewModel.ToggleDockExpansionCommand.Execute().Subscribe();
        Assert.True(viewModel.State.IsDockExpanded);

        viewModel.ToggleDockExpansionCommand.Execute().Subscribe();
        Assert.False(viewModel.State.IsDockExpanded);
    }

    [Fact]
    public void SetItems_WithSingleRootHeading_ExpandsRootAndKeepsChildrenCollapsed()
    {
        TableOfContentsDockViewModel viewModel = new();
        ImmutableList<TableOfContentsItem> items = BuildSampleTree();

        viewModel.SetItems(items);

        Assert.Single(viewModel.State.Items);
        Assert.Contains(items[0].Id, viewModel.State.ExpandedItemIds);
        Assert.DoesNotContain(items[0].Children[0].Id, viewModel.State.ExpandedItemIds);
    }

    [Fact]
    public void SetItems_WithMultipleRootHeadings_ExpandsAllRootsAndKeepsTheirChildrenCollapsed()
    {
        TableOfContentsDockViewModel viewModel = new();
        string markdown = "# Part 1\n\n## Section 1.1\n\n### Detail 1.1.1\n\n# Part 2\n\n## Section 2.1\n\n### Detail 2.1.1\n";
        ImmutableList<TableOfContentsItem> items = TableOfContentsBuilder.BuildFromBlocks(MarkdownParser.Parse(markdown).Blocks);

        viewModel.SetItems(items);

        Assert.Contains(items[0].Id, viewModel.State.ExpandedItemIds);
        Assert.Contains(items[1].Id, viewModel.State.ExpandedItemIds);
        Assert.DoesNotContain(items[0].Children[0].Id, viewModel.State.ExpandedItemIds);
        Assert.DoesNotContain(items[1].Children[0].Id, viewModel.State.ExpandedItemIds);
    }

    [Fact]
    public void ToggleItemExpansion_ExpandsAndCollapsesOnlyTargetedItem()
    {
        TableOfContentsDockViewModel viewModel = new();
        ImmutableList<TableOfContentsItem> items = BuildSampleTree();
        viewModel.SetItems(items);
        string sectionId = items[0].Children[0].Id;

        viewModel.ToggleItemExpansionCommand.Execute(sectionId).Subscribe();
        Assert.Contains(sectionId, viewModel.State.ExpandedItemIds);

        viewModel.ToggleItemExpansionCommand.Execute(sectionId).Subscribe();
        Assert.DoesNotContain(sectionId, viewModel.State.ExpandedItemIds);
        Assert.Contains(items[0].Id, viewModel.State.ExpandedItemIds);
    }

    [Fact]
    public void SetItems_WhenUserCollapsedExistingRoot_PreservesCollapsedStateDuringEdits()
    {
        TableOfContentsDockViewModel viewModel = new();
        ImmutableList<TableOfContentsItem> initial = BuildSampleTree();
        viewModel.SetItems(initial);
        string rootId = initial[0].Id;
        viewModel.ToggleItemExpansionCommand.Execute(rootId).Subscribe();
        Assert.DoesNotContain(rootId, viewModel.State.ExpandedItemIds);

        string editedMarkdown = "# Chapter 1\n\n## Section 1.1\n\n### Subsection 1.1.1\n\n## Section 1.2\n";
        ImmutableList<TableOfContentsItem> edited = TableOfContentsBuilder.BuildFromBlocks(MarkdownParser.Parse(editedMarkdown).Blocks);
        viewModel.SetItems(edited);

        Assert.DoesNotContain(rootId, viewModel.State.ExpandedItemIds);
    }

    [Fact]
    public void SelectHeading_EmitsSelectedItemAndUpdatesActiveItemId()
    {
        TableOfContentsDockViewModel viewModel = new();
        ImmutableList<TableOfContentsItem> items = BuildSampleTree();
        viewModel.SetItems(items);
        TableOfContentsItem target = items[0].Children[0];
        TableOfContentsItem? received = null;
        using IDisposable subscription = viewModel.HeadingSelected.Subscribe(item => received = item);

        viewModel.SelectHeadingCommand.Execute(target).Subscribe();

        Assert.Equal(target, received);
        Assert.Equal(target.Id, viewModel.State.ActiveItemId);
    }

    [Fact]
    public void ResetExpansion_ClearsStateAndReExpandsRootsOnNextDocumentLoad()
    {
        TableOfContentsDockViewModel viewModel = new();
        ImmutableList<TableOfContentsItem> items = BuildSampleTree();
        viewModel.SetItems(items);
        viewModel.ToggleItemExpansionCommand.Execute(items[0].Children[0].Id).Subscribe();
        viewModel.SelectHeadingCommand.Execute(items[0].Children[0]).Subscribe();

        viewModel.ResetExpansion();

        Assert.Empty(viewModel.State.Items);
        Assert.Empty(viewModel.State.ExpandedItemIds);
        Assert.Null(viewModel.State.ActiveItemId);

        viewModel.SetItems(items);
        Assert.Contains(items[0].Id, viewModel.State.ExpandedItemIds);
        Assert.DoesNotContain(items[0].Children[0].Id, viewModel.State.ExpandedItemIds);
    }

    [Fact]
    public void SetItems_WithStructurallyEqualTree_PreservesReferenceAndExpandedState()
    {
        TableOfContentsDockViewModel viewModel = new();
        ImmutableList<TableOfContentsItem> first = BuildSampleTree();
        ImmutableList<TableOfContentsItem> second = BuildSampleTree();
        viewModel.SetItems(first);
        viewModel.ToggleItemExpansionCommand.Execute(first[0].Children[0].Id).Subscribe();

        viewModel.SetItems(second);

        Assert.Same(first, viewModel.State.Items);
        Assert.Contains(first[0].Id, viewModel.State.ExpandedItemIds);
        Assert.Contains(first[0].Children[0].Id, viewModel.State.ExpandedItemIds);
    }

    private static ImmutableList<TableOfContentsItem> BuildSampleTree()
    {
        string markdown = "# Chapter 1\n\n## Section 1.1\n\n### Subsection 1.1.1\n";
        return TableOfContentsBuilder.BuildFromBlocks(MarkdownParser.Parse(markdown).Blocks);
    }
}
