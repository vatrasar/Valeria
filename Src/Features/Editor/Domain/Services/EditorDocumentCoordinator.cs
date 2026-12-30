using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using Valeria.Src.Core.Domain.Enums;
using Valeria.Src.Core.Markdown;
using Valeria.Src.Core.Services;
using Valeria.Src.Features.Editor.Domain.Models;
using Valeria.Src.Features.Editor.UI.Screens.EditorScreen;
using Valeria.Src.Features.Editor.UI.Screens.EditorScreen.ScreenComponents.FilesDock;
using Valeria.Src.Infrastructure.Services;
using Valeria.Src.Shared.Resources;

namespace Valeria.Src.Features.Editor.Domain.Services;

/// <summary>
/// Coordinates document file operations (loading, saving, auto-saving) for EditorViewModel.
/// </summary>
public sealed class EditorDocumentCoordinator
{
    private readonly IEditorFileService _files;
    private readonly IFileDialogService _dialogs;
    private readonly ISettingsService _settings;
    private readonly FilesDockViewModel _filesDock;
    private readonly Func<EditorState> _getState;
    private readonly Action<Func<EditorState, EditorState>> _updateState;
    private readonly Func<Task> _triggerPreview;
    private readonly IMarkdownImageLoader? _imageLoader;
    private readonly Action? _onDocumentLoaded;
    private readonly SemaphoreSlim _saveGate = new(1, 1);
    private string _savedSnapshot = string.Empty;

    public string SavedSnapshot => _savedSnapshot;

    public EditorDocumentCoordinator(
        IEditorFileService files,
        IFileDialogService dialogs,
        ISettingsService settings,
        FilesDockViewModel filesDock,
        Func<EditorState> getState,
        Action<Func<EditorState, EditorState>> updateState,
        Func<Task> triggerPreview,
        IMarkdownImageLoader? imageLoader = null,
        Action? onDocumentLoaded = null)
    {
        _files = files;
        _dialogs = dialogs;
        _settings = settings;
        _filesDock = filesDock;
        _getState = getState;
        _updateState = updateState;
        _triggerPreview = triggerPreview;
        _imageLoader = imageLoader;
        _onDocumentLoaded = onDocumentLoaded;
    }

    public async Task OpenFileAsync(CancellationToken cancellationToken)
    {
        string? path = await _dialogs.PickMarkdownFileToOpenAsync(cancellationToken);

        if (path is null)
            return;

        try
        {
            string content = await _files.ReadTextAsync(path, cancellationToken);
            ApplyLoadedDocument(content, path);
        }
        catch (Exception exception)
        {
            _updateState(state => state with { ErrorMessage = exception.Message });
        }
    }

    public async Task OpenFileFromPathAsync(string path, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        try
        {
            string content = await _files.ReadTextAsync(path, cancellationToken);
            ApplyLoadedDocument(content, path);
        }
        catch (Exception exception)
        {
            _updateState(state => state with { ErrorMessage = exception.Message });
        }
    }

    /// <summary>
    /// Creates an empty in-memory note without a backing file path.
    /// Auto-save stays inactive until the note is saved via Save or Save As.
    /// Invoked by EditorViewModel when creating a new note.
    /// </summary>
    public void CreateNewNote()
    {
        ApplyLoadedDocument(string.Empty, null);
    }

    /// <summary>
    /// Confirms saving or discarding unsaved changes before replacing the document with a new note.
    /// Returns true when the new note was created, or false when cancelled or saving failed.
    /// Invoked by EditorViewModel.NewNoteCommand.
    /// </summary>
    public async Task<bool> CreateNewNoteWithConfirmationAsync(
        Func<string, CancellationToken, Task<UnsavedChangesAction>>? prompter,
        CancellationToken cancellationToken)
    {
        bool canProceed = await ConfirmUnsavedChangesAsync(prompter, cancellationToken);
        if (!canProceed)
            return false;

        CreateNewNote();
        return true;
    }

    /// <summary>
    /// Confirms saving or discarding unsaved changes before leaving or closing the active document.
    /// Returns true when the caller may proceed, or false when cancelled or saving failed.
    /// Invoked by EditorDocumentCoordinator and EditorViewModel.
    /// </summary>
    public async Task<bool> ConfirmUnsavedChangesAsync(
        Func<string, CancellationToken, Task<UnsavedChangesAction>>? prompter,
        CancellationToken cancellationToken)
    {
        EditorState state = _getState();
        if (!state.IsDirty)
            return true;

        UnsavedChangesAction action = prompter is null
            ? UnsavedChangesAction.Cancel
            : await prompter(BuildDocumentDisplayName(state.FilePath), cancellationToken);

        return await ResolveUnsavedChangesActionAsync(action, cancellationToken);
    }

    public async Task SaveFileAsync(CancellationToken cancellationToken)
    {
        await TrySaveFileAsync(cancellationToken);
    }

    public async Task SaveFileAsAsync(CancellationToken cancellationToken)
    {
        await TrySaveFileAsAsync(cancellationToken);
    }

    public async Task ProcessAutoSaveAsync(CancellationToken cancellationToken)
    {
        if (!_settings.IsAutoSaveEnabled)
            return;

        EditorState state = _getState();
        if (!state.IsDirty || string.IsNullOrEmpty(state.FilePath))
            return;

        if (cancellationToken.IsCancellationRequested)
            return;

        await TryWriteToPathAsync(state.FilePath, cancellationToken);
    }

    public async Task LoadInitialDocumentAsync(string? initialFilePath, CancellationToken cancellationToken)
    {
        try
        {
            if (string.IsNullOrEmpty(initialFilePath))
            {
                string welcome = await _files.LoadWelcomeDocumentAsync(cancellationToken);
                ApplyLoadedDocument(welcome, null);
                return;
            }

            string content = await _files.ReadTextAsync(initialFilePath, cancellationToken);
            ApplyLoadedDocument(content, initialFilePath);
        }
        catch (Exception exception)
        {
            _updateState(state => state with { ErrorMessage = exception.Message });
        }
    }

    /// <summary>
    /// Applies loaded document content to the editor state and clears decoded image cache.
    /// Invoked by EditorDocumentCoordinator and EditorViewModel.
    /// </summary>
    public void ApplyLoadedDocument(string content, string? path)
    {
        _imageLoader?.ClearCache();
        _savedSnapshot = content ?? string.Empty;

        _updateState(state => state with
        {
            MarkdownText = _savedSnapshot,
            FilePath = path,
            IsDirty = false,
            WordCount = MarkdownStats.CountWords(_savedSnapshot),
            DocumentTitle = BuildDocumentTitle(path, false),
            DocumentPath = BuildDocumentPath(path, false),
            ErrorMessage = null
        });

        _ = _filesDock.NotifyFileOpenedAsync(path);
        _onDocumentLoaded?.Invoke();
        _ = _triggerPreview();
    }

    public bool IsDirty(string text)
    {
        return !string.Equals(text, _savedSnapshot, StringComparison.Ordinal);
    }

    public static string BuildDocumentTitle(string? path, bool isDirty)
    {
        string name = path is null ? GlobalStrings.UntitledDocument : Path.GetFileName(path);

        if (string.IsNullOrEmpty(name))
            name = GlobalStrings.UntitledDocument;

        return isDirty ? name + "*" : name;
    }

    public static string BuildDocumentPath(string? path, bool isDirty)
    {
        if (string.IsNullOrWhiteSpace(path))
            return isDirty ? GlobalStrings.UntitledDocument + "*" : GlobalStrings.UntitledDocument;

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch
        {
            fullPath = path;
        }

        return isDirty ? fullPath + "*" : fullPath;
    }

    private async Task<bool> ResolveUnsavedChangesActionAsync(UnsavedChangesAction action, CancellationToken cancellationToken)
    {
        switch (action)
        {
            case UnsavedChangesAction.Discard:
                return true;
            case UnsavedChangesAction.Save:
                bool saved = await TrySaveFileAsync(cancellationToken);
                return saved && !_getState().IsDirty;
            default:
                return false;
        }
    }

    private Task<bool> TrySaveFileAsync(CancellationToken cancellationToken)
    {
        EditorState state = _getState();
        if (state.FilePath is null)
            return TrySaveFileAsAsync(cancellationToken);

        return TryWriteToPathAsync(state.FilePath, cancellationToken);
    }

    private async Task<bool> TrySaveFileAsAsync(CancellationToken cancellationToken)
    {
        string? path = await _dialogs.PickMarkdownFileToSaveAsync(SuggestFileName(), cancellationToken);

        if (path is null)
            return false;

        return await TryWriteToPathAsync(path, cancellationToken, notifyDock: true);
    }

    private static string BuildDocumentDisplayName(string? path)
    {
        string name = path is null ? GlobalStrings.UntitledDocument : Path.GetFileName(path);
        return string.IsNullOrEmpty(name) ? GlobalStrings.UntitledDocument : name;
    }

    private async Task<bool> TryWriteToPathAsync(string path, CancellationToken cancellationToken, bool notifyDock = false)
    {
        await _saveGate.WaitAsync(cancellationToken);

        try
        {
            string contentToSave = _getState().MarkdownText;
            await _files.WriteTextAsync(path, contentToSave, cancellationToken);
            _savedSnapshot = contentToSave;

            bool isStillDirty = !string.Equals(_getState().MarkdownText, contentToSave, StringComparison.Ordinal);

            string? previousDirectory = ResolveDirectory(_getState().FilePath);
            string? nextDirectory = ResolveDirectory(path);
            bool directoryChanged = !string.Equals(previousDirectory, nextDirectory, StringComparison.Ordinal);

            await RunOnUiThread(() =>
            {
                _updateState(state => state with
                {
                    FilePath = path,
                    IsDirty = isStillDirty,
                    DocumentTitle = BuildDocumentTitle(path, isStillDirty),
                    DocumentPath = BuildDocumentPath(path, isStillDirty),
                    ErrorMessage = null
                });
            });

            if (notifyDock)
            {
                await RunOnUiThread(() => _ = _filesDock.NotifyFileOpenedAsync(path));
            }

            if (directoryChanged)
                _ = _triggerPreview();

            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await RunOnUiThread(() => _updateState(state => state with { ErrorMessage = exception.Message }));
            return false;
        }
        finally
        {
            _saveGate.Release();
        }
    }

    private string SuggestFileName()
    {
        string? currentPath = _getState().FilePath;
        if (currentPath is not null)
            return Path.GetFileName(currentPath);

        return "untitled.md";
    }

    private static string? ResolveDirectory(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        try
        {
            return Path.GetDirectoryName(Path.GetFullPath(path));
        }
        catch (Exception)
        {
            return Path.GetDirectoryName(path);
        }
    }

    private static async Task RunOnUiThread(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            action();
            return;
        }

        await Dispatcher.UIThread.InvokeAsync(action, DispatcherPriority.Normal);
    }
}
