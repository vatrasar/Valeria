using System;
using System.Collections.Immutable;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.ReactiveUI;
using Material.Icons;
using Material.Icons.Avalonia;
using ReactiveUI;
using Valeria.Src.Features.Editor.Domain.Models;
using Valeria.Src.Features.Editor.Resources;

namespace Valeria.Src.Features.Editor.UI.Screens.EditorScreen.ScreenComponents.TableOfContentsDock;

/// <summary>
/// Table of contents dock component: collapsible left panel displaying a hierarchical outline of document headings.
/// Purpose: display chapters and nested subsections derived from markdown headings with top-level headings expanded
/// and deeper subsections collapsed by default, allow per-section expand/collapse toggling, and emit selection events
/// to jump directly to the chosen heading.
/// Usage:
/// Inputs: ViewModel assigned with TableOfContentsDockViewModel.
/// Outputs: ViewModel.HeadingSelected observable emitted when a heading entry is clicked.
/// Key UI elements: TocDockRootBorder, TocDockTitleText, CollapseTocDockButton, TocScroller, EmptyTocHint, TocItemsPanel.
/// Used In: EditorView.
/// </summary>
public partial class TableOfContentsDockView : ReactiveUserControl<TableOfContentsDockViewModel>
{
    private const double IndentPerDepth = 14.0;
    private const double ExpandSlotWidth = 22.0;

    public TableOfContentsDockView()
    {
        InitializeComponent();

        this.WhenActivated(disposables =>
        {
            this.BindCommand(ViewModel, vm => vm.ToggleDockExpansionCommand, view => view.CollapseTocDockButton);

            this.WhenAnyValue(view => view.ViewModel!.State.IsDockExpanded)
                .ObserveOn(RxApp.MainThreadScheduler)
                .Subscribe(Observer.Create<bool>(isExpanded => TocDockRootBorder.Classes.Set("collapsed", !isExpanded)))
                .DisposeWith(disposables);

            this.WhenAnyValue(view => view.ViewModel!.State)
                .ObserveOn(RxApp.MainThreadScheduler)
                .Subscribe(Observer.Create<TableOfContentsDockState>(RenderTree))
                .DisposeWith(disposables);
        });
    }

    private void RenderTree(TableOfContentsDockState state)
    {
        TocItemsPanel.Children.Clear();
        EmptyTocHint.IsVisible = !state.HasItems;

        if (!state.HasItems)
            return;

        AppendVisibleNodes(state.Items, state);
    }

    private void AppendVisibleNodes(ImmutableList<TableOfContentsItem> nodes, TableOfContentsDockState state)
    {
        for (int i = 0; i < nodes.Count; i++)
            AppendNode(nodes[i], state);
    }

    private void AppendNode(TableOfContentsItem item, TableOfContentsDockState state)
    {
        bool isExpanded = state.ExpandedItemIds.Contains(item.Id);
        bool isActive = string.Equals(state.ActiveItemId, item.Id, StringComparison.Ordinal);

        TocItemsPanel.Children.Add(CreateRowControl(item, isExpanded, isActive, state.ShowSectionNumbers));

        if (item.HasChildren && isExpanded)
            AppendVisibleNodes(item.Children, state);
    }

    private Control CreateRowControl(
        TableOfContentsItem item,
        bool isExpanded,
        bool isActive,
        bool showSectionNumbers)
    {
        Border rowBorder = new() { Classes = { "tocRow" } };
        rowBorder.Classes.Set("active", isActive);

        Grid rowGrid = new()
        {
            Margin = new Thickness(item.Depth * IndentPerDepth, 0, 0, 0)
        };
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));

        Control expandSlot = CreateExpandSlot(item, isExpanded);
        Button itemButton = CreateHeadingButton(item, showSectionNumbers);

        Grid.SetColumn(expandSlot, 0);
        Grid.SetColumn(itemButton, 1);

        rowGrid.Children.Add(expandSlot);
        rowGrid.Children.Add(itemButton);

        rowBorder.Child = rowGrid;
        return rowBorder;
    }

    private Control CreateExpandSlot(TableOfContentsItem item, bool isExpanded)
    {
        if (!item.HasChildren)
            return new Border { Width = ExpandSlotWidth, Background = null };

        Button expandButton = new()
        {
            Classes = { "tocExpandButton" },
            Content = new MaterialIcon
            {
                Kind = isExpanded ? MaterialIconKind.ChevronDown : MaterialIconKind.ChevronRight,
                Width = 14,
                Height = 14
            }
        };

        ToolTip.SetTip(expandButton, isExpanded ? EditorStrings.CollapseSection : EditorStrings.ExpandSection);
        expandButton.Click += (_, _) => ViewModel?.ToggleItemExpansionCommand.Execute(item.Id).Subscribe();

        return expandButton;
    }

    private Button CreateHeadingButton(TableOfContentsItem item, bool showSectionNumbers)
    {
        StackPanel labelPanel = new()
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };

        string tooltip = item.Title;
        if (showSectionNumbers && !string.IsNullOrEmpty(item.SectionNumber))
        {
            labelPanel.Children.Add(new TextBlock
            {
                Classes = { "tocItemNumber" },
                Text = item.SectionNumber
            });
            tooltip = $"{item.SectionNumber} {item.Title}";
        }

        TextBlock titleBlock = new()
        {
            Classes = { "tocItemTitle", ResolveDepthClass(item.Depth) },
            Text = item.Title
        };
        labelPanel.Children.Add(titleBlock);

        Button button = new()
        {
            Classes = { "tocItemButton" },
            Content = labelPanel
        };

        ToolTip.SetTip(button, tooltip);
        button.Click += (_, _) => ViewModel?.SelectHeadingCommand.Execute(item).Subscribe();

        return button;
    }

    private static string ResolveDepthClass(int depth) => depth switch
    {
        0 => "level-top",
        1 => "level-mid",
        _ => "level-deep"
    };
}
