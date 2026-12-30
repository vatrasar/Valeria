using System;
using System.ComponentModel;
using System.IO;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.ReactiveUI;
using Avalonia.Threading;
using AvaloniaEdit.Highlighting;
using AvaloniaEdit.Highlighting.Xshd;
using ReactiveUI;
using Splat;
using Valeria.Src.Core.Domain.Enums;
using Valeria.Src.Core.Markdown;
using Valeria.Src.Features.Editor.Domain.Models;
using Valeria.Src.Features.Editor.Domain.Services;
using Valeria.Src.Features.Editor.Resources;
using Valeria.Src.Features.Editor.UI.Screens.EditorScreen.ScreenComponents.ImageLightbox;
using Valeria.Src.Features.Editor.UI.Screens.EditorScreen.ScreenComponents.UnsavedChangesDialog;

namespace Valeria.Src.Features.Editor.UI.Screens.EditorScreen;

/// <summary>
/// Editor screen: split markdown source editor with live styled preview.
/// Purpose: edit markdown with syntax colored source on the left and rendered
/// dark preview with highlighted code blocks on the right.
/// Available functionalities: create new note without a backing file (Ctrl+N)
/// with unsaved changes confirmation dialog, open/save/save-as files, inline formatting
/// (bold, italic, strike, code, link), block formatting (headings, lists,
/// quote, code fence, table), Ctrl+Enter list continuation, automatic renumbering of
/// ordered lists when an item is deleted, editor panel
/// toggle, two-way click-to-sync navigation between source editor and preview panel
/// with intra-block character offset and line resolution and animated pulse highlights (active when editor panel is visible),
/// automatic closing of markdown code fences, language suggestions
/// after opening a fenced code block, live word count and caret readout,
/// preview panel text search with Ctrl+F, match navigation with Enter/Shift+Enter/F3,
/// case sensitivity toggle, live match highlighting with automatic scrolling,
/// in-document anchor and table-of-contents jump navigation with pulse highlight and editor synchronization,
/// collapsible left table-of-contents dock built from document headings with default-collapsed subsections,
/// cross-block continuous preview text selection from top to bottom with Ctrl+C and context menu copying,
/// click-to-enlarge preview image viewer overlay with zooming (wheel, buttons, double-click, +/-/0/1) and panning (drag, arrow keys),
/// YAML frontmatter header block syntax colorization,
/// debounced background AutoSave, and navigation to application settings.
/// Key UI elements: SourceEditor (AvaloniaEdit), PreviewBlocksControl
/// (ItemsControl), PreviewScroller (ScrollViewer), PreviewSearchBar, PreviewSearchTextBox,
/// SearchMatchCaseToggleButton, SearchMatchCountLabel, SearchPreviousButton,
/// SearchNextButton, CloseSearchButton, PreviewContextMenu, PreviewCopyMenuItem, code language completion window, EditorToggleButton,
/// SettingsButton, formatting toolbar, NewNoteButton, ToggleDockButton, ToggleTocButton, FilesDockControl (FilesDockView),
/// TocDockControl (TableOfContentsDockView), ImageLightboxControl (ImageLightboxView), status bar.
/// Navigate From: application startup, settings screen (back navigation).
/// Navigate To: settings screen.
/// </summary>
public partial class EditorView : ReactiveUserControl<EditorViewModel>
{
    private const string EmbeddedHighlightingResource =
        "Valeria.Src.Features.Editor.UI.Screens.EditorScreen.Markdown.xshd";

    private const double EditorColumnMinWidth = 250;

    private readonly EditorSearchController _searchController;
    private readonly EditorShortcutController _shortcutController;
    private readonly EditorTextEditController _textEditController;
    private readonly EditorScrollSyncController _scrollSyncController;
    private readonly PreviewSelectionController _previewSelectionController;
    private readonly EditorAnchorNavigator _anchorNavigator;
    private readonly ImageLightboxViewModel _imageLightboxViewModel = new();
    private bool _syncingEditor;

    internal PreviewSelectionController PreviewSelection => _previewSelectionController;

    public EditorView()
        : this(Locator.Current.GetService<IPreviewSearchService>() ?? new PreviewSearchService())
    {
    }

    public EditorView(IPreviewSearchService searchService)
    {
        InitializeComponent();

        _scrollSyncController = new EditorScrollSyncController(
            SourceEditor,
            PreviewScroller,
            PreviewBlocksControl,
            () => ViewModel);

        _previewSelectionController = new PreviewSelectionController(
            PreviewScroller,
            PreviewBlocksControl,
            () => ViewModel?.State.PreviewBlocks ?? System.Collections.Immutable.ImmutableList<Control>.Empty,
            onSelectionStarted: () => _scrollSyncController.ClearHighlight(),
            getMarkdownText: () => ViewModel?.State.MarkdownText ?? string.Empty);

        _searchController = new EditorSearchController(
            PreviewSearchBar,
            PreviewSearchTextBox,
            SearchMatchCaseToggleButton,
            SearchMatchCountLabel,
            SearchPreviousButton,
            SearchNextButton,
            CloseSearchButton,
            searchService,
            () => ViewModel);

        _shortcutController = new EditorShortcutController(
            this,
            SourceEditor,
            EditorPane,
            () => ViewModel,
            _searchController,
            ApplyInlineWrap,
            _previewSelectionController,
            HandleLightboxKeyDown);

        _textEditController = new EditorTextEditController(
            SourceEditor,
            () => ViewModel,
            ApplyResult);

        _anchorNavigator = new EditorAnchorNavigator(
            PreviewScroller,
            PreviewBlocksControl,
            _scrollSyncController,
            () => ViewModel);

        this.WhenActivated(disposables =>
        {
            FilesDockControl.ViewModel = ViewModel?.FilesDock;
            TocDockControl.ViewModel = ViewModel?.TableOfContentsDock;
            ImageLightboxControl.ViewModel = _imageLightboxViewModel;
            ViewModel?.SetTopLevelProvider(() => TopLevel.GetTopLevel(this));
            ViewModel?.SetUnsavedChangesPrompter(PromptUnsavedChangesAsync);
            Disposable.Create(() => ViewModel?.SetUnsavedChangesPrompter(null)).DisposeWith(disposables);

            _shortcutController.Attach(disposables);
            _searchController.Attach(disposables);
            _textEditController.Attach(disposables);
            _scrollSyncController.Attach(disposables);
            _previewSelectionController.Attach(disposables);

            PreviewCopyMenuItem.Click += OnPreviewCopyMenuItemClicked;
            Disposable.Create(() => PreviewCopyMenuItem.Click -= OnPreviewCopyMenuItemClicked).DisposeWith(disposables);

            PreviewContextMenu.Opening += OnPreviewContextMenuOpening;
            Disposable.Create(() => PreviewContextMenu.Opening -= OnPreviewContextMenuOpening).DisposeWith(disposables);

            AddHandler(MarkdownLinkHandler.AnchorNavigationEvent, OnAnchorNavigated);
            Disposable.Create(() => RemoveHandler(MarkdownLinkHandler.AnchorNavigationEvent, OnAnchorNavigated)).DisposeWith(disposables);

            AddHandler(MarkdownImageInteraction.ImagePreviewRequestedEvent, OnImagePreviewRequested);
            Disposable.Create(() => RemoveHandler(MarkdownImageInteraction.ImagePreviewRequestedEvent, OnImagePreviewRequested)).DisposeWith(disposables);

            ConfigureSourceEditor(disposables);
            BindPreview(disposables);
            BindStatusBar(disposables);
            BindFileCommands(disposables);
            TrackFormattingButtons(disposables);

            _ = ViewModel?.InitializeAsync(default);
        });
    }

    internal void HandleEditorPointerReleased(int caretLineOrOffset)
    {
        _scrollSyncController.HandleEditorPointerReleased(caretLineOrOffset);
    }

    internal void HandlePreviewBlockClicked(Control clickedControl, BlockLineRange range, Point positionInBlock)
    {
        _scrollSyncController.HandlePreviewBlockClicked(clickedControl, range, positionInBlock);
    }

    internal void HandlePreviewBlockClicked(Control clickedControl, BlockSourceSpan span, Point positionInBlock)
    {
        _scrollSyncController.HandlePreviewBlockClicked(clickedControl, span, positionInBlock);
    }

    private async void OnPreviewCopyMenuItemClicked(object? sender, RoutedEventArgs args)
    {
        await _previewSelectionController.CopySelectionToClipboardAsync();
    }

    private void OnPreviewContextMenuOpening(object? sender, CancelEventArgs args)
    {
        PreviewCopyMenuItem.IsEnabled = _previewSelectionController.HasSelection;
    }

    private void OnAnchorNavigated(object? sender, AnchorNavigationEventArgs args)
    {
        _anchorNavigator.NavigateToAnchor(args.Anchor);
        args.Handled = true;
    }

    private void OnImagePreviewRequested(object? sender, ImagePreviewRequestedEventArgs args)
    {
        ImageLightboxControl.OpenImage(args.Bitmap, args.Title, args.Url);
        args.Handled = true;
    }

    private bool HandleLightboxKeyDown(KeyEventArgs keyEvent)
    {
        if (!_imageLightboxViewModel.State.IsOpen)
            return false;

        ImageLightboxControl.HandleKeyDown(keyEvent);
        return true;
    }

    protected override void OnKeyDown(KeyEventArgs keyEvent)
    {
        _shortcutController.ProcessShortcutKeyEvent(keyEvent);

        if (!keyEvent.Handled)
            base.OnKeyDown(keyEvent);
    }

    private void ConfigureSourceEditor(CompositeDisposable disposables)
    {
        SourceEditor.FontFamily = FindFont("MonoFontFamily");
        SourceEditor.FontSize = ViewModel?.EditorFontSize ?? 14;
        SourceEditor.Background = FindBrush("EditorBackgroundBrush");
        SourceEditor.Foreground = FindBrush("PrimaryTextBrush");
        SourceEditor.LineNumbersForeground = FindBrush("EditorLineNumberBrush");
        SourceEditor.TextArea.SelectionBrush = FindBrush("EditorSelectionBrush");
        SourceEditor.TextArea.TextView.LinkTextForegroundBrush = FindBrush("EditorLinkBrush");
        SourceEditor.ShowLineNumbers = true;
        SourceEditor.WordWrap = true;
        SourceEditor.Options.ConvertTabsToSpaces = true;
        SourceEditor.Options.IndentationSize = ViewModel?.EditorTabWidth ?? 4;
        SourceEditor.SyntaxHighlighting = LoadMarkdownHighlighting();
        SourceEditor.TextArea.TextView.LineTransformers.Add(new FrontMatterColorizer());
        PreviewBlocksControl.MaxWidth = ViewModel?.PreviewMaxWidth ?? 860;

        SourceEditor.TextArea.Caret.PositionChanged += OnCaretPositionChanged;
        Disposable.Create(() => SourceEditor.TextArea.Caret.PositionChanged -= OnCaretPositionChanged).DisposeWith(disposables);

        this.WhenAnyValue(view => view.ViewModel!.State.EditorFontSize)
            .Where(fontSize => fontSize > 0)
            .Subscribe(Observer.Create<double>(fontSize => SourceEditor.FontSize = fontSize))
            .DisposeWith(disposables);

        this.WhenAnyValue(view => view.ViewModel!.State.EditorTabWidth)
            .Where(tabWidth => tabWidth > 0)
            .Subscribe(Observer.Create<int>(tabWidth => SourceEditor.Options.IndentationSize = tabWidth))
            .DisposeWith(disposables);
    }

    private void OnCaretPositionChanged(object? sender, EventArgs args)
    {
        ViewModel?.UpdateCaret(SourceEditor.TextArea.Caret.Line, SourceEditor.TextArea.Caret.Column);
    }

    private static IHighlightingDefinition? LoadMarkdownHighlighting()
    {
        try
        {
            using Stream? stream = Assembly
                .GetExecutingAssembly()
                .GetManifestResourceStream(EmbeddedHighlightingResource);

            if (stream is null)
                return null;

            using XmlReader reader = XmlReader.Create(stream);

            return HighlightingLoader.Load(reader, HighlightingManager.Instance);
        }
        catch (Exception exception) when (exception is XmlException || exception is IOException)
        {
            return null;
        }
    }

    private void BindPreview(CompositeDisposable disposables)
    {
        this.OneWayBind(ViewModel, viewModel => viewModel.State.PreviewBlocks, view => view.PreviewBlocksControl.ItemsSource);
        this.OneWayBind(ViewModel, viewModel => viewModel.State.IsEditorVisible, view => view.EditorToggleButton.IsChecked);
        this.OneWayBind(ViewModel, viewModel => viewModel.State.IsPreviewIdle, view => view.PreviewUpdatingIndicator.IsVisible, isIdle => !isIdle);

        this.WhenAnyValue(view => view.ViewModel!.State.IsEditorVisible)
            .ObserveOn(RxApp.MainThreadScheduler)
            .Subscribe(Observer.Create<bool>(SetEditorVisibility))
            .DisposeWith(disposables);

        this.WhenAnyValue(view => view.ViewModel!.State.MarkdownText)
            .ObserveOn(RxApp.MainThreadScheduler)
            .Subscribe(Observer.Create<string>(SyncEditorText))
            .DisposeWith(disposables);

        PreviewScroller.ScrollChanged += OnPreviewScrollerScrollChanged;
        Disposable.Create(() => PreviewScroller.ScrollChanged -= OnPreviewScrollerScrollChanged).DisposeWith(disposables);

        ViewModel?.UpdatePreviewViewport(PreviewScroller.Offset.Y, Math.Max(PreviewScroller.Viewport.Height, 800));
    }

    private void OnPreviewScrollerScrollChanged(object? sender, ScrollChangedEventArgs args)
    {
        if (Math.Abs(args.OffsetDelta.Y) < 1.0 && Math.Abs(args.ViewportDelta.Y) < 1.0)
            return;

        ViewModel?.UpdatePreviewViewport(PreviewScroller.Offset.Y, PreviewScroller.Viewport.Height);
    }

    private void SetEditorVisibility(bool visible)
    {
        if (!visible)
            _scrollSyncController.ClearHighlight();

        EditorPane.IsVisible = visible;
        SourceEditor.IsVisible = visible;
        PaneSplitter.IsVisible = visible;
        SplitGrid.ColumnDefinitions[0].Width = visible ? GridLength.Star : new GridLength(0);
        SplitGrid.ColumnDefinitions[0].MinWidth = visible ? EditorColumnMinWidth : 0;
    }

    private void SyncEditorText(string documentText)
    {
        if (_syncingEditor)
            return;

        if (SourceEditor.Document is not null && SourceEditor.Document.TextLength == (documentText?.Length ?? 0) && SourceEditor.Text == documentText)
            return;

        _syncingEditor = true;
        try
        {
            int caret = SourceEditor.CaretOffset;
            SourceEditor.Text = documentText ?? string.Empty;
            SourceEditor.CaretOffset = Math.Min(caret, SourceEditor.Text.Length);
        }
        finally
        {
            _syncingEditor = false;
        }
    }

    private void BindStatusBar(CompositeDisposable disposables)
    {
        this.WhenAnyValue(view => view.ViewModel!.State)
            .ObserveOn(RxApp.MainThreadScheduler)
            .Subscribe(Observer.Create<EditorState>(RenderStatus))
            .DisposeWith(disposables);
    }

    private void RenderStatus(EditorState state)
    {
        DocumentTitleLabel.Text = state.DocumentPath;
        ErrorLabel.Text = state.ErrorMessage ?? string.Empty;
        ErrorLabel.IsVisible = !string.IsNullOrEmpty(state.ErrorMessage);
        CaretLabel.Text = string.Format(EditorStrings.StatusCaret, state.CaretLine, state.CaretColumn);
        WordCountLabel.Text = $"{state.WordCount} {EditorStrings.Words}";
        EmptyHint.IsVisible = state.IsEmpty;
    }

    private void BindFileCommands(CompositeDisposable disposables)
    {
        this.BindCommand(ViewModel, viewModel => viewModel.NewNoteCommand, view => view.NewNoteButton);
        this.BindCommand(ViewModel, viewModel => viewModel.FilesDock.ToggleDockExpansionCommand, view => view.ToggleDockButton);
        this.BindCommand(ViewModel, viewModel => viewModel.TableOfContentsDock.ToggleDockExpansionCommand, view => view.ToggleTocButton);
        this.BindCommand(ViewModel, viewModel => viewModel.OpenFileCommand, view => view.OpenFileButton);
        this.BindCommand(ViewModel, viewModel => viewModel.SaveFileCommand, view => view.SaveFileButton);
        this.BindCommand(ViewModel, viewModel => viewModel.SaveFileAsCommand, view => view.SaveFileAsButton);
        this.BindCommand(ViewModel, viewModel => viewModel.ToggleEditorCommand, view => view.EditorToggleButton);
        this.BindCommand(ViewModel, viewModel => viewModel.NavigateToSettingsCommand, view => view.SettingsButton);

        this.WhenAnyObservable(view => view.ViewModel!.TableOfContentsDock.HeadingSelected)
            .ObserveOn(RxApp.MainThreadScheduler)
            .Subscribe(Observer.Create<TableOfContentsItem>(item => _anchorNavigator.NavigateToHeading(item)))
            .DisposeWith(disposables);

        this.WhenAnyObservable(view => view.ViewModel!.NewNoteCommand)
            .ObserveOn(RxApp.MainThreadScheduler)
            .Subscribe(Observer.Create<bool>(created =>
            {
                if (created)
                    ResetViewForNewNote();
            }))
            .DisposeWith(disposables);
    }

    private async Task<UnsavedChangesAction> PromptUnsavedChangesAsync(string documentName, CancellationToken cancellationToken)
    {
        if (TopLevel.GetTopLevel(this) is not Window owner)
            return UnsavedChangesAction.Cancel;

        UnsavedChangesDialog dialog = new(documentName);
        return await dialog.ShowDialog<UnsavedChangesAction>(owner);
    }

    private void ResetViewForNewNote()
    {
        _scrollSyncController.ClearHighlight();
        _previewSelectionController.ClearSelection();
        PreviewScroller.Offset = Vector.Zero;
        Dispatcher.UIThread.Post(() => SourceEditor.Focus(), DispatcherPriority.Input);
    }

    private void TrackFormattingButtons(CompositeDisposable disposables)
    {
        TrackClick(BoldButton, (_, _) => ApplyInlineWrap("**", EditorStrings.PlaceholderBoldText), disposables);
        TrackClick(ItalicButton, (_, _) => ApplyInlineWrap("*", EditorStrings.PlaceholderItalicText), disposables);
        TrackClick(StrikethroughButton, (_, _) => ApplyInlineWrap("~~", EditorStrings.PlaceholderStrikeText), disposables);
        TrackClick(InlineCodeButton, (_, _) => ApplyInlineWrap("`", EditorStrings.PlaceholderCodeText), disposables);
        TrackClick(LinkButton, (_, _) => ApplyLink(), disposables);
        TrackClick(Heading1Button, (_, _) => ApplyHeading(1), disposables);
        TrackClick(Heading2Button, (_, _) => ApplyHeading(2), disposables);
        TrackClick(Heading3Button, (_, _) => ApplyHeading(3), disposables);
        TrackClick(BulletListButton, (_, _) => ApplyList(), disposables);
        TrackClick(NumberedListButton, (_, _) => ApplyOrderedList(), disposables);
        TrackClick(QuoteButton, (_, _) => ApplyQuote(), disposables);
        TrackClick(CodeBlockButton, (_, _) => ApplyCodeFence(), disposables);
        TrackClick(TableButton, (_, _) => ApplyTable(), disposables);
    }

    private static void TrackClick(Button button, EventHandler<RoutedEventArgs> handler, CompositeDisposable disposables)
    {
        button.Click += handler;
        Disposable.Create(() => button.Click -= handler).DisposeWith(disposables);
    }

    private void ApplyInlineWrap(string marker, string placeholder)
    {
        if (ViewModel is null)
            return;

        ApplyResult(ViewModel.ApplyInlineWrap(marker, placeholder, SourceEditor.SelectionStart, SourceEditor.SelectionLength));
    }

    private void ApplyLink()
    {
        if (ViewModel is null)
            return;

        ApplyResult(ViewModel.ApplyLink(SourceEditor.SelectionStart, SourceEditor.SelectionLength));
    }

    private void ApplyHeading(int level)
    {
        if (ViewModel is null)
            return;

        ApplyResult(ViewModel.ApplyHeading(level, SourceEditor.SelectionStart, SourceEditor.SelectionLength));
    }

    private void ApplyList()
    {
        if (ViewModel is null)
            return;

        ApplyResult(ViewModel.ApplyBulletList(SourceEditor.SelectionStart, SourceEditor.SelectionLength));
    }

    private void ApplyOrderedList()
    {
        if (ViewModel is null)
            return;

        ApplyResult(ViewModel.ApplyOrderedList(SourceEditor.SelectionStart, SourceEditor.SelectionLength));
    }

    private void ApplyQuote()
    {
        if (ViewModel is null)
            return;

        ApplyResult(ViewModel.ApplyQuote(SourceEditor.SelectionStart, SourceEditor.SelectionLength));
    }

    private void ApplyCodeFence()
    {
        if (ViewModel is null)
            return;

        ApplyResult(ViewModel.ApplyCodeFence(SourceEditor.SelectionStart, SourceEditor.SelectionLength));
    }

    private void ApplyTable()
    {
        if (ViewModel is null)
            return;

        ApplyResult(ViewModel.ApplyTable(SourceEditor.CaretOffset));
    }

    private void ApplyResult(FormattingResult result)
    {
        _syncingEditor = true;

        try
        {
            SourceEditor.Text = result.Text;
            SelectResult(result);
        }
        finally
        {
            _syncingEditor = false;
        }

        SourceEditor.Focus();
    }

    private void SelectResult(FormattingResult result)
    {
        int caret = Math.Clamp(result.CaretOffset, 0, result.Text.Length);
        int length = Math.Clamp(result.SelectionLength, 0, result.Text.Length - caret);
        SourceEditor.Select(caret, length);
    }

    private static IBrush FindBrush(string key)
    {
        if (Application.Current?.TryFindResource(key, out object? value) == true && value is IBrush brush)
            return brush;

        return Brushes.Transparent;
    }

    private static FontFamily FindFont(string key)
    {
        if (Application.Current?.TryFindResource(key, out object? value) == true && value is FontFamily family)
            return family;

        return FontFamily.Default;
    }
}
