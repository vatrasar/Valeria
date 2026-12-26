using Avalonia.Controls;
using Avalonia.Interactivity;
using Valeria.Src.Core.Domain.Enums;
using Valeria.Src.Features.Editor.Resources;

namespace Valeria.Src.Features.Editor.UI.Screens.EditorScreen.ScreenComponents.UnsavedChangesDialog;

/// <summary>
/// Unsaved changes confirmation dialog component.
/// Purpose: prompt the user to save, discard, or cancel before replacing a modified document.
/// Usage:
/// Inputs: documentName string and optional messageFormat passed to the constructor.
/// Outputs: UnsavedChangesAction returned by ShowDialog&lt;UnsavedChangesAction&gt;(owner).
/// Key UI elements: MessageTextBlock, SaveChangesButton, DiscardChangesButton, CancelChangesButton.
/// Used In: EditorView, MainWindow.
/// </summary>
public partial class UnsavedChangesDialog : Window
{
    public UnsavedChangesDialog()
        : this(string.Empty)
    {
    }

    public UnsavedChangesDialog(string documentName, string? messageFormat = null)
    {
        InitializeComponent();
        string format = string.IsNullOrWhiteSpace(messageFormat)
            ? EditorStrings.UnsavedChangesMessage
            : messageFormat;
        MessageTextBlock.Text = string.Format(format, documentName);
        SaveChangesButton.Click += OnSaveClicked;
        DiscardChangesButton.Click += OnDiscardClicked;
        CancelChangesButton.Click += OnCancelClicked;
    }

    private void OnSaveClicked(object? sender, RoutedEventArgs args)
    {
        Close(UnsavedChangesAction.Save);
    }

    private void OnDiscardClicked(object? sender, RoutedEventArgs args)
    {
        Close(UnsavedChangesAction.Discard);
    }

    private void OnCancelClicked(object? sender, RoutedEventArgs args)
    {
        Close(UnsavedChangesAction.Cancel);
    }
}
