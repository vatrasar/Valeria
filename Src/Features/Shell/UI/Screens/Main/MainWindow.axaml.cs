using System;
using System.Linq;
using System.Reactive;
using System.Reactive.Disposables;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.ReactiveUI;
using Valeria.Src.Core.Domain.Enums;
using Valeria.Src.Features.Editor.Resources;
using Valeria.Src.Features.Editor.UI.Screens.EditorScreen;
using Valeria.Src.Features.Editor.UI.Screens.EditorScreen.ScreenComponents.UnsavedChangesDialog;
using Valeria.Src.Features.Settings.Resources;
using Valeria.Src.Features.Settings.UI.Screens.SettingsScreen;
using Valeria.Src.Shared.Resources;
using ReactiveUI;

namespace Valeria.Src.Features.Shell.UI.Screens.Main;

/// <summary>
/// Application shell window: hosts the router outlet and tracks the document title.
/// Purpose: display the active routed screen and reflect the edited document name.
/// Available functionalities: routing outlet, window title tracking, unsaved changes confirmation on close.
/// Key UI elements: MainRouter (RoutedViewHost).
/// Navigate From: application startup.
/// Navigate To: editor screen, settings screen.
/// </summary>
public partial class MainWindow : ReactiveWindow<MainWindowViewModel>
{
    private IDisposable? _titleSubscription;
    private Func<string, CancellationToken, Task<UnsavedChangesAction>>? _closeConfirmationPrompter;
    private bool _isCloseConfirmed;
    private bool _isHandlingClose;

    public MainWindow()
    {
        InitializeComponent();
        Closing += OnClosing;

        this.WhenActivated(disposables =>
        {
            this.OneWayBind(ViewModel, viewModel => viewModel.Router, view => view.MainRouter.Router);

            this.WhenAnyValue(view => view.ViewModel!.Router.NavigationStack.Count)
                .Subscribe(Observer.Create<int>(_ => AttachTitleTracker()))
                .DisposeWith(disposables);

            Disposable.Create(DetachTitleTracker).DisposeWith(disposables);

            ViewModel?.NavigateToEditor();
        });
    }

    /// <summary>
    /// Overrides the unsaved changes confirmation prompt shown before closing the window.
    /// Used by automated tests to supply a non-blocking choice.
    /// </summary>
    public void SetCloseConfirmationPrompter(Func<string, CancellationToken, Task<UnsavedChangesAction>>? prompter)
    {
        _closeConfirmationPrompter = prompter;
    }

    private async void OnClosing(object? sender, WindowClosingEventArgs args)
    {
        if (_isCloseConfirmed)
            return;

        EditorViewModel? editor = ViewModel?.Router.NavigationStack.OfType<EditorViewModel>().LastOrDefault();
        if (editor is null || !editor.State.IsDirty)
            return;

        args.Cancel = true;

        if (_isHandlingClose)
            return;

        _isHandlingClose = true;
        try
        {
            if (ViewModel?.Router.GetCurrentViewModel() is not EditorViewModel)
                editor.SetTopLevelProvider(() => this);

            Func<string, CancellationToken, Task<UnsavedChangesAction>> prompter =
                _closeConfirmationPrompter ?? PromptUnsavedChangesAsync;

            bool canClose = await editor.ConfirmCanCloseAsync(prompter, CancellationToken.None);
            if (!canClose)
                return;

            _isCloseConfirmed = true;
            Close();
        }
        finally
        {
            _isHandlingClose = false;
        }
    }

    private Task<UnsavedChangesAction> PromptUnsavedChangesAsync(string documentName, CancellationToken cancellationToken)
    {
        UnsavedChangesDialog dialog = new(documentName, EditorStrings.UnsavedChangesCloseMessage);
        return dialog.ShowDialog<UnsavedChangesAction>(this);
    }

    private void AttachTitleTracker()
    {
        DetachTitleTracker();

        if (ViewModel?.Router.GetCurrentViewModel() is EditorViewModel editor)
        {
            _titleSubscription = editor
                .WhenAnyValue(viewModel => viewModel.State.DocumentTitle)
                .Subscribe(Observer.Create<string>(RenderTitle));
        }
        else if (ViewModel?.Router.GetCurrentViewModel() is SettingsViewModel)
        {
            RenderTitle(SettingsStrings.SettingsTitle);
        }
        else
        {
            RenderTitle(GlobalStrings.UntitledDocument);
        }
    }

    private void RenderTitle(string documentTitle)
    {
        Title = $"{documentTitle} - {GlobalStrings.AppTitle}";
    }

    private void DetachTitleTracker()
    {
        _titleSubscription?.Dispose();
        _titleSubscription = null;
    }
}
