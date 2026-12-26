using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Threading;
using System.Threading.Tasks;
using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Microsoft.Extensions.Options;
using ReactiveUI;
using Valeria.Src.Core.Config;
using Valeria.Src.Core.Domain.Enums;
using Valeria.Src.Core.Domain.Models;
using Valeria.Src.Core.Markdown;
using Valeria.Src.Core.Services;
using Valeria.Src.Features.Editor.Domain.Models;
using Valeria.Src.Features.Editor.Domain.Services;
using Valeria.Src.Features.Editor.UI.Screens.EditorScreen;
using Valeria.Src.Features.Settings.UI.Screens.SettingsScreen;
using Valeria.Src.Infrastructure.Services;
using Xunit;

namespace Valeria.Tests.FeaturesTests.EditorTests.ServicesTests;

public sealed class EditorAutoSaveTests
{
    [Fact]
    public async Task AutoSave_WhenEnabledAndFileHasPath_SavesChangesAutomatically()
    {
        HeadlessUnitTestSession session = HeadlessUnitTestSession.GetOrStartForAssembly(Assembly.GetExecutingAssembly());
        FakeEditorFileService files = new("initial content");
        FakeSettingsService settings = new(true);
        EditorViewModel editor = CreateEditor(files, settings, "/path/to/test.md");

        await session.Dispatch(async () =>
        {
            await editor.InitializeAsync(CancellationToken.None);
            editor.SetMarkdownText("updated content");
        }, CancellationToken.None);

        Assert.True(editor.State.IsDirty);

        await WaitForConditionAsync(session, () => !editor.State.IsDirty && files.WrittenContent == "updated content", 3000);

        Assert.False(editor.State.IsDirty);
        Assert.Equal("updated content", files.WrittenContent);
        Assert.Equal("/path/to/test.md", files.WrittenPath);
    }

    [Fact]
    public async Task AutoSave_WhenDisabled_DoesNotSaveFileAutomatically()
    {
        HeadlessUnitTestSession session = HeadlessUnitTestSession.GetOrStartForAssembly(Assembly.GetExecutingAssembly());
        FakeEditorFileService files = new("initial content");
        FakeSettingsService settings = new(false);
        EditorViewModel editor = CreateEditor(files, settings, "/path/to/test.md");

        await session.Dispatch(async () =>
        {
            await editor.InitializeAsync(CancellationToken.None);
            editor.SetMarkdownText("updated content");
        }, CancellationToken.None);

        Assert.True(editor.State.IsDirty);

        await Task.Delay(400);

        await session.Dispatch(() =>
        {
            Dispatcher.UIThread.RunJobs();
            Assert.True(editor.State.IsDirty);
            Assert.Null(files.WrittenContent);
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AutoSave_WhenFilePathIsNull_DoesNotSaveFileAutomatically()
    {
        HeadlessUnitTestSession session = HeadlessUnitTestSession.GetOrStartForAssembly(Assembly.GetExecutingAssembly());
        FakeEditorFileService files = new("welcome content");
        FakeSettingsService settings = new(true);
        EditorViewModel editor = CreateEditor(files, settings, initialFilePath: string.Empty);

        await session.Dispatch(async () =>
        {
            await editor.InitializeAsync(CancellationToken.None);
            editor.SetMarkdownText("typed text on untitled document");
        }, CancellationToken.None);

        Assert.True(editor.State.IsDirty);
        Assert.Null(editor.State.FilePath);

        await Task.Delay(400);

        await session.Dispatch(() =>
        {
            Dispatcher.UIThread.RunJobs();
            Assert.True(editor.State.IsDirty);
            Assert.Null(files.WrittenContent);
        }, CancellationToken.None);
    }

    [Fact]
    public void NavigateToSettings_WhenExecuted_NavigatesRouterToSettingsViewModel()
    {
        FakeEditorFileService files = new("content");
        FakeSettingsService settings = new(true);
        TestScreen hostScreen = new();
        EditorViewModel editor = CreateEditor(files, settings, "/path/to/file.md", hostScreen);

        editor.NavigateToSettingsCommand.Execute().Subscribe();

        IRoutableViewModel? currentViewModel = hostScreen.Router.GetCurrentViewModel();
        Assert.NotNull(currentViewModel);
        Assert.IsType<SettingsViewModel>(currentViewModel);
    }

    [Fact]
    public async Task AutoSave_WhenExecuted_DoesNotInvokeNotifyFileOpenedOnFilesDock()
    {
        HeadlessUnitTestSession session = HeadlessUnitTestSession.GetOrStartForAssembly(Assembly.GetExecutingAssembly());
        FakeEditorFileService files = new("initial content");
        FakeSettingsService settings = new(true);
        FakeFilesDockService dockService = new();
        EditorViewModel editor = CreateEditor(files, settings, "/path/to/my_notes.md", filesDockService: dockService);

        await session.Dispatch(async () =>
        {
            await editor.InitializeAsync(CancellationToken.None);
        }, CancellationToken.None);

        await WaitForConditionAsync(session, () => dockService.RecordFileOpenCallCount == 1, 3000);

        await session.Dispatch(() =>
        {
            editor.SetMarkdownText("content to auto save");
        }, CancellationToken.None);

        Assert.True(editor.State.IsDirty);

        await WaitForConditionAsync(session, () => !editor.State.IsDirty && files.WrittenContent == "content to auto save", 3000);

        Assert.False(editor.State.IsDirty);
        Assert.Equal("content to auto save", files.WrittenContent);
        Assert.Equal(1, dockService.RecordFileOpenCallCount);
    }

    [Fact]
    public async Task OpenFileFromPathAsync_ClearsDecodedImageCache()
    {
        HeadlessUnitTestSession session = HeadlessUnitTestSession.GetOrStartForAssembly(Assembly.GetExecutingAssembly());
        FakeEditorFileService files = new("some content");
        FakeSettingsService settings = new(false);
        FakeImageLoader imageLoader = new();
        EditorViewModel editor = CreateEditor(files, settings, "/path/to/test.md", imageLoader: imageLoader);

        await session.Dispatch(async () =>
        {
            await editor.InitializeAsync(CancellationToken.None);
        }, CancellationToken.None);

        int countAfterInit = imageLoader.ClearCacheCallCount;
        Assert.True(countAfterInit > 0);

        await session.Dispatch(async () =>
        {
            await editor.OpenFileFromPathAsync("/path/to/another.md", CancellationToken.None);
        }, CancellationToken.None);

        Assert.Equal(countAfterInit + 1, imageLoader.ClearCacheCallCount);
    }

    [Fact]
    public async Task NewNote_WhenClean_ClearsDocumentStateAndResetsDock()
    {
        HeadlessUnitTestSession session = HeadlessUnitTestSession.GetOrStartForAssembly(Assembly.GetExecutingAssembly());
        FakeEditorFileService files = new("initial content");
        FakeSettingsService settings = new(true);
        FakeFilesDockService dockService = new();
        EditorViewModel editor = CreateEditor(files, settings, "/path/to/note.md", filesDockService: dockService);

        await session.Dispatch(async () =>
        {
            await editor.InitializeAsync(CancellationToken.None);
            editor.OpenPreviewSearchCommand.Execute().Subscribe();
            editor.SetPreviewSearchQuery("initial");
            bool created = await editor.NewNoteCommand.Execute().FirstAsync();
            Assert.True(created);
        }, CancellationToken.None);

        Assert.Equal(string.Empty, editor.State.MarkdownText);
        Assert.Null(editor.State.FilePath);
        Assert.False(editor.State.IsDirty);
        Assert.Equal(0, editor.State.WordCount);
        Assert.Equal("Untitled", editor.State.DocumentTitle);
        Assert.True(editor.State.IsEditorVisible);
        Assert.False(editor.State.IsPreviewSearchOpen);
        Assert.Equal(string.Empty, editor.State.PreviewSearchQuery);
        Assert.Null(editor.FilesDock.State.CurrentFilePath);
        Assert.False(editor.FilesDock.State.CanAddCurrentFile);
    }

    [Fact]
    public async Task AutoSave_WhenEnabledOnNewNote_DoesNotWriteToDisk()
    {
        HeadlessUnitTestSession session = HeadlessUnitTestSession.GetOrStartForAssembly(Assembly.GetExecutingAssembly());
        FakeEditorFileService files = new("existing content");
        FakeSettingsService settings = new(true);
        EditorViewModel editor = CreateEditor(files, settings, "/path/to/existing.md");

        await session.Dispatch(async () =>
        {
            await editor.InitializeAsync(CancellationToken.None);
            await editor.NewNoteCommand.Execute().FirstAsync();
            editor.SetMarkdownText("quick scratch note");
        }, CancellationToken.None);

        Assert.True(editor.State.IsDirty);
        Assert.Null(editor.State.FilePath);

        await Task.Delay(400);

        await session.Dispatch(() =>
        {
            Dispatcher.UIThread.RunJobs();
            Assert.True(editor.State.IsDirty);
            Assert.Null(files.WrittenContent);
            Assert.Null(files.WrittenPath);
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SaveFile_OnNewNote_OpensSaveAsDialogAndEnablesAutoSave()
    {
        HeadlessUnitTestSession session = HeadlessUnitTestSession.GetOrStartForAssembly(Assembly.GetExecutingAssembly());
        FakeEditorFileService files = new("welcome");
        FakeSettingsService settings = new(true);
        FakeFileDialogService dialogs = new() { SaveDialogResult = "/path/to/saved-note.md" };
        FakeFilesDockService dockService = new();
        EditorViewModel editor = CreateEditor(files, settings, initialFilePath: string.Empty, filesDockService: dockService, dialogs: dialogs);

        await session.Dispatch(async () =>
        {
            await editor.InitializeAsync(CancellationToken.None);
            await editor.NewNoteCommand.Execute().FirstAsync();
            editor.SetMarkdownText("first draft");
            await editor.SaveFileCommand.Execute().FirstAsync();
        }, CancellationToken.None);

        Assert.Equal("/path/to/saved-note.md", editor.State.FilePath);
        Assert.Equal("first draft", files.WrittenContent);
        Assert.Equal("/path/to/saved-note.md", files.WrittenPath);
        Assert.Equal(1, dialogs.SaveDialogCallCount);
        Assert.False(editor.State.IsDirty);

        await WaitForConditionAsync(session, () => dockService.RecordFileOpenCallCount == 1, 3000);

        await session.Dispatch(() =>
        {
            editor.SetMarkdownText("second draft");
        }, CancellationToken.None);

        await WaitForConditionAsync(session, () => !editor.State.IsDirty && files.WrittenContent == "second draft", 3000);

        Assert.Equal("second draft", files.WrittenContent);
        Assert.Equal("/path/to/saved-note.md", files.WrittenPath);
        Assert.Equal(1, dialogs.SaveDialogCallCount);
    }

    [Fact]
    public async Task NewNote_WhenDirtyAndUserCancels_PreservesCurrentDocument()
    {
        HeadlessUnitTestSession session = HeadlessUnitTestSession.GetOrStartForAssembly(Assembly.GetExecutingAssembly());
        FakeEditorFileService files = new("original");
        FakeSettingsService settings = new(false);
        EditorViewModel editor = CreateEditor(files, settings, "/path/to/original.md");
        string? promptedName = null;
        editor.SetUnsavedChangesPrompter((name, _) =>
        {
            promptedName = name;
            return Task.FromResult(UnsavedChangesAction.Cancel);
        });

        await session.Dispatch(async () =>
        {
            await editor.InitializeAsync(CancellationToken.None);
            editor.SetMarkdownText("unsaved edit");
            bool created = await editor.NewNoteCommand.Execute().FirstAsync();
            Assert.False(created);
        }, CancellationToken.None);

        Assert.Equal("original.md", promptedName);
        Assert.Equal("unsaved edit", editor.State.MarkdownText);
        Assert.Equal("/path/to/original.md", editor.State.FilePath);
        Assert.True(editor.State.IsDirty);
    }

    [Fact]
    public async Task NewNote_WhenDirtyAndUserDiscards_CreatesEmptyNote()
    {
        HeadlessUnitTestSession session = HeadlessUnitTestSession.GetOrStartForAssembly(Assembly.GetExecutingAssembly());
        FakeEditorFileService files = new("original");
        FakeSettingsService settings = new(false);
        EditorViewModel editor = CreateEditor(files, settings, "/path/to/original.md");
        editor.SetUnsavedChangesPrompter((_, _) => Task.FromResult(UnsavedChangesAction.Discard));

        await session.Dispatch(async () =>
        {
            await editor.InitializeAsync(CancellationToken.None);
            editor.SetMarkdownText("unsaved edit");
            bool created = await editor.NewNoteCommand.Execute().FirstAsync();
            Assert.True(created);
        }, CancellationToken.None);

        Assert.Equal(string.Empty, editor.State.MarkdownText);
        Assert.Null(editor.State.FilePath);
        Assert.False(editor.State.IsDirty);
        Assert.Null(files.WrittenContent);
        Assert.True(editor.State.IsEditorVisible);
    }

    [Fact]
    public async Task NewNote_WhenDirtyAndUserSaves_SavesThenCreatesEmptyNote()
    {
        HeadlessUnitTestSession session = HeadlessUnitTestSession.GetOrStartForAssembly(Assembly.GetExecutingAssembly());
        FakeEditorFileService files = new("original");
        FakeSettingsService settings = new(false);
        EditorViewModel editor = CreateEditor(files, settings, "/path/to/original.md");
        editor.SetUnsavedChangesPrompter((_, _) => Task.FromResult(UnsavedChangesAction.Save));

        await session.Dispatch(async () =>
        {
            await editor.InitializeAsync(CancellationToken.None);
            editor.SetMarkdownText("saved before new");
            bool created = await editor.NewNoteCommand.Execute().FirstAsync();
            Assert.True(created);
        }, CancellationToken.None);

        Assert.Equal("saved before new", files.WrittenContent);
        Assert.Equal("/path/to/original.md", files.WrittenPath);
        Assert.Equal(string.Empty, editor.State.MarkdownText);
        Assert.Null(editor.State.FilePath);
        Assert.False(editor.State.IsDirty);
        Assert.True(editor.State.IsEditorVisible);
    }

    [Fact]
    public async Task NewNote_WhenDirtyAndUserChoosesSaveButCancelsSaveDialog_PreservesCurrentDocument()
    {
        HeadlessUnitTestSession session = HeadlessUnitTestSession.GetOrStartForAssembly(Assembly.GetExecutingAssembly());
        FakeEditorFileService files = new("welcome");
        FakeSettingsService settings = new(false);
        FakeFileDialogService dialogs = new() { SaveDialogResult = null };
        EditorViewModel editor = CreateEditor(files, settings, initialFilePath: string.Empty, dialogs: dialogs);
        editor.SetUnsavedChangesPrompter((_, _) => Task.FromResult(UnsavedChangesAction.Save));

        await session.Dispatch(async () =>
        {
            await editor.InitializeAsync(CancellationToken.None);
            editor.SetMarkdownText("unsaved untitled note");
            bool created = await editor.NewNoteCommand.Execute().FirstAsync();
            Assert.False(created);
        }, CancellationToken.None);

        Assert.Equal(1, dialogs.SaveDialogCallCount);
        Assert.Equal("unsaved untitled note", editor.State.MarkdownText);
        Assert.True(editor.State.IsDirty);
        Assert.Null(files.WrittenContent);
    }

    private static EditorViewModel CreateEditor(
        FakeEditorFileService files,
        FakeSettingsService settings,
        string initialFilePath,
        IScreen? hostScreen = null,
        IFilesDockService? filesDockService = null,
        IMarkdownImageLoader? imageLoader = null,
        FakeFileDialogService? dialogs = null)
    {
        IOptions<AppConfig> config = Options.Create(new AppConfig
        {
            Editor = new EditorOptions
            {
                PreviewDebounceMilliseconds = 50,
                AutoSave = settings.IsAutoSaveEnabled,
                AutoSaveDelayMilliseconds = 150
            }
        });

        return new EditorViewModel(
            hostScreen ?? new TestScreen(),
            files,
            new FakePreviewBuilder(),
            new FakeSyntaxService(),
            dialogs ?? new FakeFileDialogService(),
            settings,
            config,
            initialFilePath,
            filesDockService,
            imageLoader);
    }

    private static async Task WaitForConditionAsync(HeadlessUnitTestSession session, Func<bool> condition, int timeoutMilliseconds)
    {
        DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMilliseconds);

        while (DateTime.UtcNow < deadline)
        {
            bool satisfied = await session.Dispatch(() =>
            {
                Dispatcher.UIThread.RunJobs();
                return condition();
            }, CancellationToken.None);

            if (satisfied)
                return;

            await Task.Delay(30);
        }

        await session.Dispatch(() =>
        {
            Dispatcher.UIThread.RunJobs();
            Assert.True(condition());
        }, CancellationToken.None);
    }

    private sealed class TestScreen : IScreen
    {
        public RoutingState Router { get; } = new();
    }

    private sealed class FakeEditorFileService : IEditorFileService
    {
        private readonly string _initialContent;

        public string? WrittenPath { get; private set; }

        public string? WrittenContent { get; private set; }

        public FakeEditorFileService(string initialContent)
        {
            _initialContent = initialContent;
        }

        public Task<string> ReadTextAsync(string path, CancellationToken cancellationToken)
        {
            return Task.FromResult(_initialContent);
        }

        public Task WriteTextAsync(string path, string content, CancellationToken cancellationToken)
        {
            WrittenPath = path;
            WrittenContent = content;
            return Task.CompletedTask;
        }

        public Task<string> LoadWelcomeDocumentAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult(_initialContent);
        }
    }

    private sealed class FakeSettingsService : ISettingsService
    {
        private readonly BehaviorSubject<bool> _subject;
        private readonly BehaviorSubject<int> _delaySubject;
        private readonly BehaviorSubject<double> _fontSubject;
        private readonly BehaviorSubject<int> _tabSubject;
        private readonly BehaviorSubject<Valeria.Src.Core.Domain.Enums.HeadingColorPalette> _paletteSubject;

        public bool IsAutoSaveEnabled => _subject.Value;
        public IObservable<bool> AutoSaveEnabledObservable => _subject;

        public int AutoSaveDelaySeconds => _delaySubject.Value;
        public IObservable<int> AutoSaveDelaySecondsObservable => _delaySubject;

        public double EditorFontSize => _fontSubject.Value;
        public IObservable<double> EditorFontSizeObservable => _fontSubject;

        public int EditorTabWidth => _tabSubject.Value;
        public IObservable<int> EditorTabWidthObservable => _tabSubject;

        public Valeria.Src.Core.Domain.Enums.HeadingColorPalette HeadingPalette => _paletteSubject.Value;
        public IObservable<Valeria.Src.Core.Domain.Enums.HeadingColorPalette> HeadingPaletteObservable => _paletteSubject;

        public bool IsHeadingNumberingEnabled { get; private set; } = true;
        public IObservable<bool> HeadingNumberingEnabledObservable => Observable.Return(IsHeadingNumberingEnabled);

        public FakeSettingsService(bool initialAutoSave, int initialDelay = 0, double initialFont = 14, int initialTab = 4, Valeria.Src.Core.Domain.Enums.HeadingColorPalette initialPalette = Valeria.Src.Core.Domain.Enums.HeadingColorPalette.Semantic)
        {
            _subject = new BehaviorSubject<bool>(initialAutoSave);
            _delaySubject = new BehaviorSubject<int>(initialDelay);
            _fontSubject = new BehaviorSubject<double>(initialFont);
            _tabSubject = new BehaviorSubject<int>(initialTab);
            _paletteSubject = new BehaviorSubject<Valeria.Src.Core.Domain.Enums.HeadingColorPalette>(initialPalette);
        }

        public void SetAutoSaveEnabled(bool enabled) => _subject.OnNext(enabled);

        public void SetAutoSaveDelaySeconds(int delaySeconds) => _delaySubject.OnNext(delaySeconds);

        public void SetEditorFontSize(double fontSize) => _fontSubject.OnNext(fontSize);

        public void SetEditorTabWidth(int tabWidth) => _tabSubject.OnNext(tabWidth);

        public void SetHeadingPalette(Valeria.Src.Core.Domain.Enums.HeadingColorPalette palette) => _paletteSubject.OnNext(palette);

        public void SetHeadingNumberingEnabled(bool enabled) => IsHeadingNumberingEnabled = enabled;
    }

    private sealed class FakePreviewBuilder : IMarkdownPreviewBuilder
    {
        public PreviewBuildResult BuildBlocks(
            MarkdownContent content,
            Action<int, bool>? onTaskToggled = null,
            string? baseDirectory = null)
        {
            return new PreviewBuildResult(Array.Empty<Control>(), ImmutableList<CodeHighlightTarget>.Empty);
        }

        public PreviewBuildResult BuildChunkBlocks(
            MarkdownChunk chunk,
            Action<int, bool>? onTaskToggled = null,
            string? baseDirectory = null)
        {
            return new PreviewBuildResult(Array.Empty<Control>(), ImmutableList<CodeHighlightTarget>.Empty);
        }

        public Task<PreviewBuildResult> BuildBlocksAsync(
            MarkdownContent content,
            Action<int, bool>? onTaskToggled = null,
            string? baseDirectory = null,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(BuildBlocks(content, onTaskToggled, baseDirectory));
        }

        public void ApplyHighlight(CodeHighlightTarget target, IReadOnlyList<HighlightedLine> lines)
        {
        }
    }

    private sealed class FakeSyntaxService : ICodeSyntaxService
    {
        public string? ResolveScope(string? language) => null;

        public IReadOnlyList<CodeLanguageSuggestion> GetLanguageSuggestions() => Array.Empty<CodeLanguageSuggestion>();

        public string GetLanguageDisplayName(string? language) => string.Empty;

        public Task<IReadOnlyList<HighlightedLine>> HighlightCodeAsync(string? language, string code, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<HighlightedLine>>(Array.Empty<HighlightedLine>());

        public Task PrewarmAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class FakeFileDialogService : IFileDialogService
    {
        public string? SaveDialogResult { get; set; }

        public int SaveDialogCallCount { get; private set; }

        public void SetTopLevelProvider(Func<TopLevel?> provider)
        {
        }

        public Task<string?> PickMarkdownFileToOpenAsync(CancellationToken cancellationToken) => Task.FromResult<string?>(null);

        public Task<string?> PickMarkdownFileToSaveAsync(string? suggestedFileName, CancellationToken cancellationToken)
        {
            SaveDialogCallCount++;
            return Task.FromResult(SaveDialogResult);
        }
    }

    private sealed class FakeFilesDockService : IFilesDockService
    {
        public int RecordFileOpenCallCount { get; private set; }

        public Task<IReadOnlyList<FavoriteFile>> GetFavoritesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<FavoriteFile>>(Array.Empty<FavoriteFile>());

        public Task<FavoriteFile> AddFavoriteAsync(string filePath, string customName, CancellationToken cancellationToken = default) =>
            Task.FromResult(new FavoriteFile(1, filePath, customName, DateTime.UtcNow, DateTime.UtcNow));

        public Task<bool> RemoveFavoriteAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<bool> IsFavoriteAsync(string filePath, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task RecordFileOpenAsync(string filePath, CancellationToken cancellationToken = default)
        {
            RecordFileOpenCallCount++;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<RecentFile>> GetRecentFilesWithin24HoursAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<RecentFile>>(Array.Empty<RecentFile>());

        public Task<RecentFile?> GetLastOpenedNonFavoriteAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<RecentFile?>(null);
    }

    private sealed class FakeImageLoader : IMarkdownImageLoader
    {
        public int ClearCacheCallCount { get; private set; }

        public Task<Avalonia.Media.Imaging.Bitmap?> LoadImageAsync(string url, string? baseDirectory = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<Avalonia.Media.Imaging.Bitmap?>(null);

        public bool TryGetCached(string url, string? baseDirectory, out Avalonia.Media.Imaging.Bitmap? bitmap)
        {
            bitmap = null;
            return false;
        }

        public void ClearCache()
        {
            ClearCacheCallCount++;
        }
    }
}
