using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Valeria.Src.Features.Editor.UI.Screens.EditorScreen.ScreenComponents.ImageLightbox;
using Xunit;

namespace Valeria.Tests.FeaturesTests.EditorTests.ViewModelsTests;

public sealed class ImageLightboxViewModelTests
{
    private const string TinyPngBase64 = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==";

    [Fact]
    public async Task Open_WithSmallImage_EnlargesToFitViewport()
    {
        await EvaluateAsync(() =>
        {
            using Bitmap bitmap = CreateBitmap(200, 100);
            ImageLightboxViewModel viewModel = new();

            viewModel.Open(bitmap, "Small", "small.png", 900, 500);

            Assert.True(viewModel.State.IsOpen);
            Assert.True(viewModel.State.Zoom > 1.0);
            Assert.False(viewModel.State.NeedsInitialFit);
            Assert.Equal("Small", viewModel.State.Title);
            Assert.Equal(0, viewModel.State.PanX);
            Assert.Equal(0, viewModel.State.PanY);
        });
    }

    [Fact]
    public async Task Open_WithLargeImage_ScalesDownToFitViewport()
    {
        await EvaluateAsync(() =>
        {
            using Bitmap bitmap = CreateBitmap(2000, 1000);
            ImageLightboxViewModel viewModel = new();

            viewModel.Open(bitmap, "Large", "large.png", 1096, 596);

            Assert.True(viewModel.State.IsOpen);
            Assert.Equal(0.5, viewModel.State.Zoom, 3);
            Assert.False(viewModel.State.CanPan);
        });
    }

    [Fact]
    public async Task Open_BeforeViewportLayout_AppliesInitialFitOnResize()
    {
        await EvaluateAsync(() =>
        {
            using Bitmap bitmap = CreateBitmap(1000, 500);
            ImageLightboxViewModel viewModel = new();

            viewModel.Open(bitmap, "Deferred", "deferred.png", 0, 0);
            Assert.True(viewModel.State.NeedsInitialFit);

            viewModel.UpdateViewportSize(596, 396);
            Assert.False(viewModel.State.NeedsInitialFit);
            Assert.Equal(0.5, viewModel.State.Zoom, 3);
        });
    }

    [Fact]
    public async Task ZoomByFactor_WhenZoomedPastViewport_EnablesPanningAndClampsBounds()
    {
        await EvaluateAsync(() =>
        {
            using Bitmap bitmap = CreateBitmap(500, 500);
            ImageLightboxViewModel viewModel = new();

            viewModel.Open(bitmap, "Square", "square.png", 600, 600);
            viewModel.ResetActualSizeCommand.Execute().Subscribe();
            viewModel.ZoomByFactor(2.0);

            Assert.True(viewModel.State.CanPan);

            viewModel.PanBy(10000, -10000);
            Assert.Equal(200, viewModel.State.PanX, 2);
            Assert.Equal(-200, viewModel.State.PanY, 2);
        });
    }

    [Fact]
    public async Task ZoomByFactor_ClampsZoomToConfiguredLimits()
    {
        await EvaluateAsync(() =>
        {
            using Bitmap bitmap = CreateBitmap(400, 400);
            ImageLightboxViewModel viewModel = new();

            viewModel.Open(bitmap, "Square", "square.png", 500, 500);
            viewModel.ZoomByFactor(1000.0);
            Assert.Equal(ImageLightboxViewModel.MaxZoom, viewModel.State.Zoom, 4);

            viewModel.ZoomByFactor(0.0001);
            Assert.Equal(ImageLightboxViewModel.MinZoom, viewModel.State.Zoom, 4);
        });
    }

    [Fact]
    public async Task ToggleDoubleClickZoom_TogglesBetweenFitAndZoomedView()
    {
        await EvaluateAsync(() =>
        {
            using Bitmap bitmap = CreateBitmap(1000, 1000);
            ImageLightboxViewModel viewModel = new();

            viewModel.Open(bitmap, "Square", "square.png", 596, 596);
            double fitZoom = viewModel.State.Zoom;

            viewModel.ToggleDoubleClickZoom(0, 0);
            Assert.True(viewModel.State.Zoom > fitZoom);

            viewModel.ToggleDoubleClickZoom(0, 0);
            Assert.Equal(fitZoom, viewModel.State.Zoom, 3);
            Assert.Equal(0, viewModel.State.PanX);
            Assert.Equal(0, viewModel.State.PanY);
        });
    }

    [Fact]
    public async Task CloseCommand_ClearsStateAndBitmap()
    {
        await EvaluateAsync(() =>
        {
            using Bitmap bitmap = CreateBitmap(200, 200);
            ImageLightboxViewModel viewModel = new();

            viewModel.Open(bitmap, "Photo", "photo.png", 800, 600);
            viewModel.CloseCommand.Execute().Subscribe();

            Assert.False(viewModel.State.IsOpen);
            Assert.Null(viewModel.State.Bitmap);
            Assert.Equal(string.Empty, viewModel.State.Title);
        });
    }

    private static Bitmap CreateBitmap(int width, int height)
    {
        byte[] bytes = Convert.FromBase64String(TinyPngBase64);
        using MemoryStream stream = new(bytes);
        Bitmap source = new(stream);
        return source.CreateScaledBitmap(new Avalonia.PixelSize(width, height));
    }

    private static Task EvaluateAsync(Action action)
    {
        HeadlessUnitTestSession session = HeadlessUnitTestSession.GetOrStartForAssembly(Assembly.GetExecutingAssembly());
        return session.Dispatch(() =>
        {
            action();
            return Task.CompletedTask;
        }, CancellationToken.None);
    }
}
