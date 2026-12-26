using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Headless;
using Avalonia.ReactiveUI;
using Avalonia.Threading;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ReactiveUI;
using Splat;
using Valeria.Src.Core.Domain.Enums;
using Valeria.Src.Features.Editor.Domain.Services;
using Valeria.Src.Features.Editor.UI.Screens.EditorScreen;
using Valeria.Src.Features.Shell.UI.Screens.Main;
using Valeria.Src.Infrastructure;
using Valeria.Src.Infrastructure.Navigation;
using Xunit;

namespace Valeria.Tests.FeaturesTests.EditorTests.ServicesTests;

public sealed class MainWindowClosingTests
{
    [Fact]
    public async Task MainWindow_ClosingWhenDirty_RespectsCancelAndDiscardChoices()
    {
        HeadlessUnitTestSession session = HeadlessUnitTestSession.GetOrStartForAssembly(Assembly.GetExecutingAssembly());
        MainWindow? mainWindow = null;

        try
        {
            (mainWindow, EditorViewModel editor) = await CreateMainWindowAsync(session);

            int promptCount = 0;
            bool isClosed = false;

            await session.Dispatch(async () =>
            {
                await editor.InitializeAsync(CancellationToken.None);
                editor.SetMarkdownText("unsaved scratch note");
                Dispatcher.UIThread.RunJobs();

                mainWindow.Closed += (_, _) => isClosed = true;
                mainWindow.SetCloseConfirmationPrompter((_, _) =>
                {
                    promptCount++;
                    return Task.FromResult(UnsavedChangesAction.Cancel);
                });

                mainWindow.Close();
                Dispatcher.UIThread.RunJobs();
            }, CancellationToken.None);

            Assert.Equal(1, promptCount);
            Assert.False(isClosed);

            await session.Dispatch(() =>
            {
                mainWindow.SetCloseConfirmationPrompter((_, _) =>
                {
                    promptCount++;
                    return Task.FromResult(UnsavedChangesAction.Discard);
                });

                mainWindow.Close();
                Dispatcher.UIThread.RunJobs();
            }, CancellationToken.None);

            Assert.Equal(2, promptCount);
            Assert.True(isClosed);
        }
        finally
        {
            await CloseSafelyAsync(session, mainWindow);
        }
    }

    [Fact]
    public async Task MainWindow_ClosingWhenDirtyOnSettingsScreen_StillPromptsUser()
    {
        HeadlessUnitTestSession session = HeadlessUnitTestSession.GetOrStartForAssembly(Assembly.GetExecutingAssembly());
        MainWindow? mainWindow = null;

        try
        {
            (mainWindow, EditorViewModel editor) = await CreateMainWindowAsync(session);

            int promptCount = 0;
            bool isClosed = false;

            await session.Dispatch(async () =>
            {
                await editor.InitializeAsync(CancellationToken.None);
                editor.SetMarkdownText("unsaved before settings");
                editor.NavigateToSettingsCommand.Execute().Subscribe();
                Dispatcher.UIThread.RunJobs();

                mainWindow.Closed += (_, _) => isClosed = true;
                mainWindow.SetCloseConfirmationPrompter((_, _) =>
                {
                    promptCount++;
                    return Task.FromResult(UnsavedChangesAction.Cancel);
                });

                mainWindow.Close();
                Dispatcher.UIThread.RunJobs();
            }, CancellationToken.None);

            Assert.Equal(1, promptCount);
            Assert.False(isClosed);
        }
        finally
        {
            await CloseSafelyAsync(session, mainWindow);
        }
    }

    private static Task<(MainWindow Window, EditorViewModel Editor)> CreateMainWindowAsync(HeadlessUnitTestSession session)
    {
        return session.Dispatch(() =>
        {
            RxApp.MainThreadScheduler = AvaloniaScheduler.Instance;
            Locator.CurrentMutable.Register(() => new AvaloniaActivationForViewFetcher(), typeof(IActivationForViewFetcher));

            IConfiguration configuration = new ConfigurationBuilder().Build();
            ServiceCollection services = new();
            services.AddValeria(configuration);
            services.RemoveAll<IFilesDockService>();
            services.AddSingleton<IFilesDockService>(new FakeFilesDockService());
            ServiceProvider provider = services.BuildServiceProvider();

            AppBootstrapper.RegisterFeatureModules();

            MainWindowViewModel shell = provider.GetRequiredService<MainWindowViewModel>();
            MainWindow window = new() { ViewModel = shell, Width = 1280, Height = 800 };
            window.Show();
            Dispatcher.UIThread.RunJobs();

            EditorViewModel? editorVm = shell.Router.GetCurrentViewModel() as EditorViewModel;
            return (window, editorVm!);
        }, CancellationToken.None);
    }

    private static async Task CloseSafelyAsync(HeadlessUnitTestSession session, MainWindow? mainWindow)
    {
        if (mainWindow is null)
            return;

        await session.Dispatch(() =>
        {
            mainWindow.SetCloseConfirmationPrompter((_, _) => Task.FromResult(UnsavedChangesAction.Discard));
            mainWindow.Close();
            Dispatcher.UIThread.RunJobs();
        }, CancellationToken.None);
    }
}
