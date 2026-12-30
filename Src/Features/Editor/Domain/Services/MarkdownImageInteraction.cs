using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;

namespace Valeria.Src.Features.Editor.Domain.Services;

/// <summary>
/// Event arguments emitted when a rendered markdown image is clicked to open the enlarged viewer.
/// </summary>
public sealed class ImagePreviewRequestedEventArgs : RoutedEventArgs
{
    public Bitmap Bitmap { get; }

    public string Title { get; }

    public string Url { get; }

    public ImagePreviewRequestedEventArgs(RoutedEvent? routedEvent, Bitmap bitmap, string title, string url)
        : base(routedEvent)
    {
        Bitmap = bitmap;
        Title = title;
        Url = url;
    }
}

/// <summary>
/// Attached properties and click handling for opening loaded preview images in the enlarged viewer.
/// </summary>
public static class MarkdownImageInteraction
{
    private const double ClickTolerance = 4.0;

    public static readonly AttachedProperty<bool> IsInteractiveImageProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("IsInteractiveImage", typeof(MarkdownImageInteraction));

    public static readonly RoutedEvent<ImagePreviewRequestedEventArgs> ImagePreviewRequestedEvent =
        RoutedEvent.Register<Control, ImagePreviewRequestedEventArgs>(
            nameof(ImagePreviewRequestedEvent),
            RoutingStrategies.Bubble);

    private static readonly AttachedProperty<ImageClickHandler?> HandlerProperty =
        AvaloniaProperty.RegisterAttached<Control, ImageClickHandler?>("Handler", typeof(MarkdownImageInteraction));

    /// <summary>
    /// Gets whether the specified control represents a clickable loaded preview image.
    /// Used by EditorSyncResolver to prevent text selection and scroll-sync jumps on image click.
    /// </summary>
    public static bool GetIsInteractiveImage(Control control)
    {
        return control.GetValue(IsInteractiveImageProperty);
    }

    /// <summary>
    /// Sets whether the specified control represents a clickable loaded preview image.
    /// Used by MarkdownImageRenderer when attaching or clearing a decoded bitmap.
    /// </summary>
    public static void SetIsInteractiveImage(Control control, bool value)
    {
        control.SetValue(IsInteractiveImageProperty, value);
    }

    /// <summary>
    /// Enables click-to-enlarge interaction on the specified image container control.
    /// Used by MarkdownImageRenderer after an image bitmap is available.
    /// </summary>
    public static void AttachClickHandler(Control container, Bitmap bitmap, string title, string url)
    {
        DetachClickHandler(container);

        ImageClickHandler handler = new(container, bitmap, title, url);
        container.SetValue(HandlerProperty, handler);
        SetIsInteractiveImage(container, true);
        container.Cursor = new Cursor(StandardCursorType.Hand);
    }

    /// <summary>
    /// Disables click-to-enlarge interaction and removes attached pointer handlers from the container control.
    /// Used by MarkdownImageRenderer when showing a broken or loading placeholder.
    /// </summary>
    public static void DetachClickHandler(Control container)
    {
        ImageClickHandler? existing = container.GetValue(HandlerProperty);
        if (existing is not null)
        {
            existing.Detach();
            container.SetValue(HandlerProperty, null);
        }

        SetIsInteractiveImage(container, false);
        container.Cursor = Cursor.Default;
    }

    private sealed class ImageClickHandler
    {
        private readonly Control _container;
        private readonly Bitmap _bitmap;
        private readonly string _title;
        private readonly string _url;
        private bool _isPressed;
        private Point _pressedPoint;

        public ImageClickHandler(Control container, Bitmap bitmap, string title, string url)
        {
            _container = container;
            _bitmap = bitmap;
            _title = title;
            _url = url;

            _container.AddHandler(InputElement.PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel, handledEventsToo: false);
            _container.AddHandler(InputElement.PointerReleasedEvent, OnPointerReleased, RoutingStrategies.Tunnel, handledEventsToo: false);
            _container.AddHandler(InputElement.PointerCaptureLostEvent, OnPointerCaptureLost, RoutingStrategies.Tunnel, handledEventsToo: true);
        }

        public void Detach()
        {
            _container.RemoveHandler(InputElement.PointerPressedEvent, OnPointerPressed);
            _container.RemoveHandler(InputElement.PointerReleasedEvent, OnPointerReleased);
            _container.RemoveHandler(InputElement.PointerCaptureLostEvent, OnPointerCaptureLost);
            _isPressed = false;
        }

        private void OnPointerPressed(object? sender, PointerPressedEventArgs args)
        {
            if (!args.GetCurrentPoint(_container).Properties.IsLeftButtonPressed)
                return;

            _isPressed = true;
            _pressedPoint = args.GetPosition(_container);
            args.Handled = true;
        }

        private void OnPointerReleased(object? sender, PointerReleasedEventArgs args)
        {
            if (!_isPressed)
                return;

            _isPressed = false;

            if (args.InitialPressMouseButton != MouseButton.Left)
                return;

            Vector delta = args.GetPosition(_container) - _pressedPoint;
            if (delta.Length > ClickTolerance)
                return;

            args.Handled = true;
            _container.RaiseEvent(new ImagePreviewRequestedEventArgs(
                ImagePreviewRequestedEvent,
                _bitmap,
                _title,
                _url));
        }

        private void OnPointerCaptureLost(object? sender, PointerCaptureLostEventArgs args)
        {
            _isPressed = false;
        }
    }
}
