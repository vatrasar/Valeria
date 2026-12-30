using System;
using Avalonia.Media.Imaging;
using ReactiveUI.SourceGenerators;
using Valeria.Src.Core.Mvvm;

namespace Valeria.Src.Features.Editor.UI.Screens.EditorScreen.ScreenComponents.ImageLightbox;

/// <summary>
/// Manages state, zoom calculations, and pan clamping for the enlarged image viewer overlay.
/// </summary>
public partial class ImageLightboxViewModel : ViewModelBase<ImageLightboxState>
{
    public const double MinZoom = 0.1;
    public const double MaxZoom = 16.0;
    public const double MaxInitialFitZoom = 8.0;
    public const double ZoomStepFactor = 1.25;
    public const double WheelZoomFactor = 1.15;
    public const double ViewportPadding = 48.0;
    public const double KeyboardPanStep = 60.0;

    public ImageLightboxViewModel() : base(new ImageLightboxState())
    {
    }

    /// <summary>
    /// Opens the viewer overlay for the specified bitmap, automatically enlarging small images
    /// and fitting large images inside the available viewport.
    /// Invoked by EditorView when a preview image is clicked.
    /// </summary>
    public void Open(Bitmap bitmap, string title, string url, double viewportWidth, double viewportHeight)
    {
        double imageWidth = Math.Max(1, bitmap.PixelSize.Width);
        double imageHeight = Math.Max(1, bitmap.PixelSize.Height);
        bool hasViewport = viewportWidth > 1 && viewportHeight > 1;
        double initialZoom = hasViewport
            ? ComputeInitialFitZoom(imageWidth, imageHeight, viewportWidth, viewportHeight)
            : 1.0;

        UpdateState(state => state with
        {
            IsOpen = true,
            Bitmap = bitmap,
            Title = title,
            Url = url,
            ImagePixelWidth = imageWidth,
            ImagePixelHeight = imageHeight,
            ViewportWidth = Math.Max(0, viewportWidth),
            ViewportHeight = Math.Max(0, viewportHeight),
            Zoom = initialZoom,
            PanX = 0,
            PanY = 0,
            NeedsInitialFit = !hasViewport
        });
    }

    /// <summary>
    /// Updates the viewport dimensions, applying deferred initial fit if needed and re-clamping pan offsets.
    /// Invoked by ImageLightboxView when its canvas size changes.
    /// </summary>
    public void UpdateViewportSize(double viewportWidth, double viewportHeight)
    {
        double safeWidth = Math.Max(0, viewportWidth);
        double safeHeight = Math.Max(0, viewportHeight);

        UpdateState(state => ComputeUpdatedViewportState(state, safeWidth, safeHeight));
    }

    /// <summary>
    /// Zooms the image by a multiplicative factor anchored at the specified offset from the viewport center.
    /// Invoked by ImageLightboxView on mouse wheel scrolling.
    /// </summary>
    public void ZoomByFactor(double factor, double pointerOffsetX = 0, double pointerOffsetY = 0)
    {
        if (!State.IsOpen || factor <= 0)
            return;

        ApplyZoom(State.Zoom * factor, pointerOffsetX, pointerOffsetY);
    }

    /// <summary>
    /// Pans the image by the specified delta in viewport pixels, clamped so the image remains visible.
    /// Invoked by ImageLightboxView during pointer dragging and keyboard arrow navigation.
    /// </summary>
    public void PanBy(double deltaX, double deltaY)
    {
        if (!State.IsOpen)
            return;

        SetPan(State.PanX + deltaX, State.PanY + deltaY);
    }

    /// <summary>
    /// Sets the pan offset directly, clamped within the current viewport and zoom boundaries.
    /// Invoked by ImageLightboxView during pointer drag gestures.
    /// </summary>
    public void SetPan(double panX, double panY)
    {
        if (!State.IsOpen)
            return;

        (double clampedX, double clampedY) = ClampPan(
            panX,
            panY,
            State.ImagePixelWidth,
            State.ImagePixelHeight,
            State.Zoom,
            State.ViewportWidth,
            State.ViewportHeight);

        UpdateState(state => state with { PanX = clampedX, PanY = clampedY });
    }

    /// <summary>
    /// Toggles between fit-to-screen zoom and a closer inspection zoom anchored at the pointer.
    /// Invoked by ImageLightboxView on double-click.
    /// </summary>
    public void ToggleDoubleClickZoom(double pointerOffsetX, double pointerOffsetY)
    {
        if (!State.IsOpen)
            return;

        double fitZoom = ComputeInitialFitZoom(
            State.ImagePixelWidth,
            State.ImagePixelHeight,
            State.ViewportWidth,
            State.ViewportHeight);

        bool isNearFit = Math.Abs(State.Zoom - fitZoom) < 0.05 || State.Zoom < fitZoom;
        if (!isNearFit)
        {
            FitToScreen();
            return;
        }

        double targetZoom = Math.Clamp(Math.Max(fitZoom * 2.0, 1.0), MinZoom, MaxZoom);
        ApplyZoom(targetZoom, pointerOffsetX, pointerOffsetY);
    }

    [ReactiveCommand]
    private void ZoomIn()
    {
        ZoomByFactor(ZoomStepFactor);
    }

    [ReactiveCommand]
    private void ZoomOut()
    {
        ZoomByFactor(1.0 / ZoomStepFactor);
    }

    [ReactiveCommand]
    private void FitToScreen()
    {
        if (!State.IsOpen)
            return;

        double fitZoom = ComputeInitialFitZoom(
            State.ImagePixelWidth,
            State.ImagePixelHeight,
            State.ViewportWidth,
            State.ViewportHeight);

        UpdateState(state => state with
        {
            Zoom = fitZoom,
            PanX = 0,
            PanY = 0,
            NeedsInitialFit = false
        });
    }

    [ReactiveCommand]
    private void ResetActualSize()
    {
        if (!State.IsOpen)
            return;

        UpdateState(state => state with
        {
            Zoom = 1.0,
            PanX = 0,
            PanY = 0,
            NeedsInitialFit = false
        });
    }

    [ReactiveCommand]
    private void Close()
    {
        UpdateState(state => state with
        {
            IsOpen = false,
            Bitmap = null,
            Title = string.Empty,
            Url = string.Empty,
            Zoom = 1.0,
            PanX = 0,
            PanY = 0,
            NeedsInitialFit = false
        });
    }

    private void ApplyZoom(double targetZoom, double pointerOffsetX, double pointerOffsetY)
    {
        double clampedZoom = Math.Clamp(targetZoom, MinZoom, MaxZoom);
        double oldZoom = State.Zoom;
        if (oldZoom <= 0 || Math.Abs(clampedZoom - oldZoom) < 0.0001)
            return;

        double ratio = clampedZoom / oldZoom;
        double nextPanX = pointerOffsetX - ((pointerOffsetX - State.PanX) * ratio);
        double nextPanY = pointerOffsetY - ((pointerOffsetY - State.PanY) * ratio);

        (double clampedX, double clampedY) = ClampPan(
            nextPanX,
            nextPanY,
            State.ImagePixelWidth,
            State.ImagePixelHeight,
            clampedZoom,
            State.ViewportWidth,
            State.ViewportHeight);

        UpdateState(state => state with
        {
            Zoom = clampedZoom,
            PanX = clampedX,
            PanY = clampedY,
            NeedsInitialFit = false
        });
    }

    private static ImageLightboxState ComputeUpdatedViewportState(
        ImageLightboxState state,
        double viewportWidth,
        double viewportHeight)
    {
        if (state.IsOpen && state.NeedsInitialFit && viewportWidth > 1 && viewportHeight > 1)
        {
            double fitZoom = ComputeInitialFitZoom(
                state.ImagePixelWidth,
                state.ImagePixelHeight,
                viewportWidth,
                viewportHeight);

            return state with
            {
                ViewportWidth = viewportWidth,
                ViewportHeight = viewportHeight,
                Zoom = fitZoom,
                PanX = 0,
                PanY = 0,
                NeedsInitialFit = false
            };
        }

        (double clampedX, double clampedY) = ClampPan(
            state.PanX,
            state.PanY,
            state.ImagePixelWidth,
            state.ImagePixelHeight,
            state.Zoom,
            viewportWidth,
            viewportHeight);

        return state with
        {
            ViewportWidth = viewportWidth,
            ViewportHeight = viewportHeight,
            PanX = clampedX,
            PanY = clampedY
        };
    }

    private static double ComputeInitialFitZoom(
        double imageWidth,
        double imageHeight,
        double viewportWidth,
        double viewportHeight)
    {
        if (imageWidth <= 0 || imageHeight <= 0 || viewportWidth <= 1 || viewportHeight <= 1)
            return 1.0;

        double availableWidth = Math.Max(1, viewportWidth - (ViewportPadding * 2));
        double availableHeight = Math.Max(1, viewportHeight - (ViewportPadding * 2));
        double fitScale = Math.Min(availableWidth / imageWidth, availableHeight / imageHeight);

        return Math.Clamp(fitScale, MinZoom, MaxInitialFitZoom);
    }

    private static (double X, double Y) ClampPan(
        double panX,
        double panY,
        double imageWidth,
        double imageHeight,
        double zoom,
        double viewportWidth,
        double viewportHeight)
    {
        double maxOffsetX = Math.Max(0, ((imageWidth * zoom) - viewportWidth) / 2.0);
        double maxOffsetY = Math.Max(0, ((imageHeight * zoom) - viewportHeight) / 2.0);

        return (Math.Clamp(panX, -maxOffsetX, maxOffsetX), Math.Clamp(panY, -maxOffsetY, maxOffsetY));
    }
}
