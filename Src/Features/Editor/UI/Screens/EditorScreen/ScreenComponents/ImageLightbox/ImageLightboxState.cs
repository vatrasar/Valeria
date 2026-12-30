using System;
using Avalonia.Media.Imaging;

namespace Valeria.Src.Features.Editor.UI.Screens.EditorScreen.ScreenComponents.ImageLightbox;

/// <summary>
/// Immutable state of the enlarged image viewer overlay component.
/// </summary>
public sealed record ImageLightboxState
{
    public bool IsOpen { get; init; }

    public Bitmap? Bitmap { get; init; }

    public string Title { get; init; } = string.Empty;

    public string Url { get; init; } = string.Empty;

    public double Zoom { get; init; } = 1.0;

    public double PanX { get; init; }

    public double PanY { get; init; }

    public double ImagePixelWidth { get; init; }

    public double ImagePixelHeight { get; init; }

    public double ViewportWidth { get; init; }

    public double ViewportHeight { get; init; }

    public bool NeedsInitialFit { get; init; }

    public bool CanPan =>
        IsOpen
        && (ImagePixelWidth * Zoom > ViewportWidth + 0.5
            || ImagePixelHeight * Zoom > ViewportHeight + 0.5);

    public string DimensionsLabel =>
        ImagePixelWidth > 0 && ImagePixelHeight > 0
            ? $"{(int)Math.Round(ImagePixelWidth)} × {(int)Math.Round(ImagePixelHeight)}"
            : string.Empty;

    public string ZoomPercentLabel => $"{(int)Math.Round(Zoom * 100)}%";
}
