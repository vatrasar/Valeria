using System;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using ReactiveUI;
using Avalonia.ReactiveUI;

namespace Valeria.Src.Features.Editor.UI.Screens.EditorScreen.ScreenComponents.ImageLightbox;

/// <summary>
/// Enlarged image viewer overlay component with zooming and panning support.
/// Purpose: display clicked markdown preview images enlarged inside the window,
/// allowing smooth wheel/button zooming, drag-to-pan when zoomed, double-click zoom toggle,
/// and keyboard navigation (Escape, +, -, 0, 1, arrow keys).
/// Usage:
/// Inputs: ViewModel assigned with ImageLightboxViewModel; Open(bitmap, title, url) called on image click.
/// Outputs: pure self-contained viewer state updates inside ImageLightboxViewModel.
/// Key UI elements: LightboxRootGrid, LightboxBackdrop, LightboxCanvas, LightboxImage, LightboxTopBar,
/// LightboxTitleLabel, LightboxDimensionsLabel, ZoomOutButton, ZoomPercentLabel, ZoomInButton,
/// FitToScreenButton, ActualSizeButton, CloseLightboxButton, LightboxHintPill.
/// Used In: EditorView.
/// </summary>
public partial class ImageLightboxView : ReactiveUserControl<ImageLightboxViewModel>
{
    private const double BackdropClickTolerance = 4.0;

    private bool _isDragging;
    private bool _isBackdropPress;
    private Point _dragStartPoint;
    private double _dragStartPanX;
    private double _dragStartPanY;

    public ImageLightboxView()
    {
        InitializeComponent();

        this.WhenActivated(disposables =>
        {
            BindControls(disposables);
            AttachCanvasHandlers(disposables);
        });
    }

    /// <summary>
    /// Opens the lightbox overlay for the specified bitmap using the current canvas viewport size.
    /// Invoked by EditorView when an image click event bubbles up.
    /// </summary>
    public void OpenImage(Bitmap bitmap, string title, string url)
    {
        ViewModel?.Open(bitmap, title, url, LightboxCanvas.Bounds.Width, LightboxCanvas.Bounds.Height);
    }

    /// <summary>
    /// Processes keyboard shortcuts while the image viewer overlay is open.
    /// Invoked by EditorShortcutController before editor-level shortcuts run.
    /// </summary>
    public bool HandleKeyDown(KeyEventArgs keyEvent)
    {
        if (ViewModel?.State.IsOpen != true)
            return false;

        return keyEvent.Key switch
        {
            Key.Escape => ExecuteAndMarkHandled(() => ViewModel.CloseCommand.Execute().Subscribe(), keyEvent),
            Key.Add or Key.OemPlus => ExecuteAndMarkHandled(() => ViewModel.ZoomInCommand.Execute().Subscribe(), keyEvent),
            Key.Subtract or Key.OemMinus => ExecuteAndMarkHandled(() => ViewModel.ZoomOutCommand.Execute().Subscribe(), keyEvent),
            Key.D0 or Key.NumPad0 => ExecuteAndMarkHandled(() => ViewModel.FitToScreenCommand.Execute().Subscribe(), keyEvent),
            Key.D1 or Key.NumPad1 => ExecuteAndMarkHandled(() => ViewModel.ResetActualSizeCommand.Execute().Subscribe(), keyEvent),
            Key.Left => ExecuteAndMarkHandled(() => ViewModel.PanBy(ImageLightboxViewModel.KeyboardPanStep, 0), keyEvent),
            Key.Right => ExecuteAndMarkHandled(() => ViewModel.PanBy(-ImageLightboxViewModel.KeyboardPanStep, 0), keyEvent),
            Key.Up => ExecuteAndMarkHandled(() => ViewModel.PanBy(0, ImageLightboxViewModel.KeyboardPanStep), keyEvent),
            Key.Down => ExecuteAndMarkHandled(() => ViewModel.PanBy(0, -ImageLightboxViewModel.KeyboardPanStep), keyEvent),
            _ => false
        };
    }

    private void BindControls(CompositeDisposable disposables)
    {
        this.BindCommand(ViewModel, vm => vm.ZoomInCommand, view => view.ZoomInButton);
        this.BindCommand(ViewModel, vm => vm.ZoomOutCommand, view => view.ZoomOutButton);
        this.BindCommand(ViewModel, vm => vm.FitToScreenCommand, view => view.FitToScreenButton);
        this.BindCommand(ViewModel, vm => vm.ResetActualSizeCommand, view => view.ActualSizeButton);
        this.BindCommand(ViewModel, vm => vm.CloseCommand, view => view.CloseLightboxButton);

        this.WhenAnyValue(view => view.ViewModel!.State)
            .ObserveOn(RxApp.MainThreadScheduler)
            .Subscribe(Observer.Create<ImageLightboxState>(RenderState))
            .DisposeWith(disposables);
    }

    private void AttachCanvasHandlers(CompositeDisposable disposables)
    {
        LightboxCanvas.PropertyChanged += OnCanvasPropertyChanged;
        LightboxCanvas.PointerWheelChanged += OnCanvasPointerWheelChanged;
        LightboxCanvas.PointerPressed += OnCanvasPointerPressed;
        LightboxCanvas.PointerMoved += OnCanvasPointerMoved;
        LightboxCanvas.PointerReleased += OnCanvasPointerReleased;
        LightboxCanvas.PointerCaptureLost += OnCanvasPointerCaptureLost;
        LightboxCanvas.DoubleTapped += OnCanvasDoubleTapped;

        Disposable.Create(() =>
        {
            LightboxCanvas.PropertyChanged -= OnCanvasPropertyChanged;
            LightboxCanvas.PointerWheelChanged -= OnCanvasPointerWheelChanged;
            LightboxCanvas.PointerPressed -= OnCanvasPointerPressed;
            LightboxCanvas.PointerMoved -= OnCanvasPointerMoved;
            LightboxCanvas.PointerReleased -= OnCanvasPointerReleased;
            LightboxCanvas.PointerCaptureLost -= OnCanvasPointerCaptureLost;
            LightboxCanvas.DoubleTapped -= OnCanvasDoubleTapped;
        }).DisposeWith(disposables);
    }

    private void RenderState(ImageLightboxState state)
    {
        LightboxRootGrid.IsVisible = state.IsOpen;
        LightboxRootGrid.Classes.Set("open", state.IsOpen);

        if (!state.IsOpen)
        {
            LightboxImage.Source = null;
            _isDragging = false;
            _isBackdropPress = false;
            LightboxCanvas.Cursor = Cursor.Default;
            return;
        }

        LightboxTitleLabel.Text = state.Title;
        ToolTip.SetTip(LightboxTitleLabel, state.Url);
        LightboxDimensionsLabel.Text = state.DimensionsLabel;
        ZoomPercentLabel.Text = state.ZoomPercentLabel;
        LightboxImage.Source = state.Bitmap;

        PositionImage(state);
        UpdateCanvasCursor(state);
    }

    private void PositionImage(ImageLightboxState state)
    {
        double viewportWidth = LightboxCanvas.Bounds.Width;
        double viewportHeight = LightboxCanvas.Bounds.Height;
        double renderedWidth = Math.Max(0, state.ImagePixelWidth * state.Zoom);
        double renderedHeight = Math.Max(0, state.ImagePixelHeight * state.Zoom);

        double left = ((viewportWidth - renderedWidth) / 2.0) + state.PanX;
        double top = ((viewportHeight - renderedHeight) / 2.0) + state.PanY;

        LightboxImage.Width = renderedWidth;
        LightboxImage.Height = renderedHeight;
        Canvas.SetLeft(LightboxImage, left);
        Canvas.SetTop(LightboxImage, top);
    }

    private void UpdateCanvasCursor(ImageLightboxState state)
    {
        if (_isDragging)
        {
            LightboxCanvas.Cursor = new Cursor(StandardCursorType.SizeAll);
            return;
        }

        LightboxCanvas.Cursor = state.CanPan
            ? new Cursor(StandardCursorType.SizeAll)
            : Cursor.Default;
    }

    private void OnCanvasPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs args)
    {
        if (args.Property != BoundsProperty)
            return;

        ViewModel?.UpdateViewportSize(LightboxCanvas.Bounds.Width, LightboxCanvas.Bounds.Height);
    }

    private void OnCanvasPointerWheelChanged(object? sender, PointerWheelEventArgs args)
    {
        if (ViewModel?.State.IsOpen != true)
            return;

        double steps = args.Delta.Y;
        if (Math.Abs(steps) < 0.001)
            return;

        double factor = Math.Pow(ImageLightboxViewModel.WheelZoomFactor, steps);
        Point offset = GetPointerOffsetFromCenter(args.GetPosition(LightboxCanvas));
        ViewModel.ZoomByFactor(factor, offset.X, offset.Y);
        args.Handled = true;
    }

    private void OnCanvasPointerPressed(object? sender, PointerPressedEventArgs args)
    {
        if (ViewModel?.State.IsOpen != true)
            return;

        if (!args.GetCurrentPoint(LightboxCanvas).Properties.IsLeftButtonPressed)
            return;

        Point position = args.GetPosition(LightboxCanvas);
        bool hitImage = IsPointInsideImage(position);

        _dragStartPoint = position;
        _dragStartPanX = ViewModel.State.PanX;
        _dragStartPanY = ViewModel.State.PanY;
        _isDragging = hitImage && ViewModel.State.CanPan;
        _isBackdropPress = !hitImage;

        if (_isDragging)
        {
            args.Pointer.Capture(LightboxCanvas);
            UpdateCanvasCursor(ViewModel.State);
        }

        args.Handled = true;
    }

    private void OnCanvasPointerMoved(object? sender, PointerEventArgs args)
    {
        if (!_isDragging || ViewModel is null)
            return;

        Vector delta = args.GetPosition(LightboxCanvas) - _dragStartPoint;
        ViewModel.SetPan(_dragStartPanX + delta.X, _dragStartPanY + delta.Y);
        args.Handled = true;
    }

    private void OnCanvasPointerReleased(object? sender, PointerReleasedEventArgs args)
    {
        if (ViewModel?.State.IsOpen != true)
            return;

        bool wasDragging = _isDragging;
        bool wasBackdropPress = _isBackdropPress;
        _isDragging = false;
        _isBackdropPress = false;
        args.Pointer.Capture(null);
        UpdateCanvasCursor(ViewModel.State);

        if (wasBackdropPress && !wasDragging)
        {
            Vector delta = args.GetPosition(LightboxCanvas) - _dragStartPoint;
            if (delta.Length <= BackdropClickTolerance)
                ViewModel.CloseCommand.Execute().Subscribe();
        }

        args.Handled = true;
    }

    private void OnCanvasPointerCaptureLost(object? sender, PointerCaptureLostEventArgs args)
    {
        _isDragging = false;
        _isBackdropPress = false;

        if (ViewModel is not null)
            UpdateCanvasCursor(ViewModel.State);
    }

    private void OnCanvasDoubleTapped(object? sender, TappedEventArgs args)
    {
        if (ViewModel?.State.IsOpen != true)
            return;

        Point position = args.GetPosition(LightboxCanvas);
        if (!IsPointInsideImage(position))
            return;

        Point offset = GetPointerOffsetFromCenter(position);
        ViewModel.ToggleDoubleClickZoom(offset.X, offset.Y);
        args.Handled = true;
    }

    private bool IsPointInsideImage(Point pointInCanvas)
    {
        double left = Canvas.GetLeft(LightboxImage);
        double top = Canvas.GetTop(LightboxImage);
        double width = LightboxImage.Width;
        double height = LightboxImage.Height;

        if (double.IsNaN(left) || double.IsNaN(top) || double.IsNaN(width) || double.IsNaN(height))
            return false;

        return new Rect(left, top, width, height).Contains(pointInCanvas);
    }

    private Point GetPointerOffsetFromCenter(Point pointInCanvas)
    {
        double centerX = LightboxCanvas.Bounds.Width / 2.0;
        double centerY = LightboxCanvas.Bounds.Height / 2.0;
        return new Point(pointInCanvas.X - centerX, pointInCanvas.Y - centerY);
    }

    private static bool ExecuteAndMarkHandled(Action action, KeyEventArgs keyEvent)
    {
        action();
        keyEvent.Handled = true;
        return true;
    }
}
