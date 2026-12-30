using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ReactiveUI;
using Valeria.Src.Features.Editor.UI.Screens.EditorScreen;
using Valeria.Src.Features.Editor.UI.Screens.EditorScreen.ScreenComponents.TableOfContentsDock;
using Xunit;

namespace Valeria.Tests.FeaturesTests.EditorTests.ServicesTests;

public sealed class TableOfContentsDockIntegrationTests
{
    [Fact]
    public async Task ToggleTocDock_WhenFilesDockIsOpen_ClosesFilesDockAndOpensTocDock()
    {
        HeadlessUnitTestSession session = HeadlessUnitTestSession.GetOrStartForAssembly(Assembly.GetExecutingAssembly());
        Window? window = null;

        try
        {
            (window, EditorViewModel editor) = await EditorScreenTestHelpers.SetupEditorAsync(session);

            (bool tocExpanded, bool filesExpanded) = await session.Dispatch(() =>
            {
                editor.TableOfContentsDock.ToggleDockExpansionCommand.Execute().Subscribe();
                Dispatcher.UIThread.RunJobs();
                return (editor.TableOfContentsDock.State.IsDockExpanded, editor.FilesDock.State.IsDockExpanded);
            }, CancellationToken.None);

            Assert.True(tocExpanded);
            Assert.False(filesExpanded);

            (tocExpanded, filesExpanded) = await session.Dispatch(() =>
            {
                editor.FilesDock.ToggleDockExpansionCommand.Execute().Subscribe();
                Dispatcher.UIThread.RunJobs();
                return (editor.TableOfContentsDock.State.IsDockExpanded, editor.FilesDock.State.IsDockExpanded);
            }, CancellationToken.None);

            Assert.False(tocExpanded);
            Assert.True(filesExpanded);
        }
        finally
        {
            if (window is not null)
            {
                await session.Dispatch(() =>
                {
                    window.Close();
                    Dispatcher.UIThread.RunJobs();
                }, CancellationToken.None);
            }
        }
    }

    [Fact]
    public async Task TocDockView_ExpandsTopLevelHeadingsByDefault_AndKeepsDeeperSubsectionsCollapsed()
    {
        HeadlessUnitTestSession session = HeadlessUnitTestSession.GetOrStartForAssembly(Assembly.GetExecutingAssembly());
        Window? window = null;

        try
        {
            (window, EditorViewModel editor) = await EditorScreenTestHelpers.SetupEditorAsync(session);

            string markdown = "# Chapter 1\n\n## Section 1.1\n\n### Subsection 1.1.1\n\n# Chapter 2\n";

            await session.Dispatch(() =>
            {
                editor.SetMarkdownText(markdown);
                editor.TableOfContentsDock.ToggleDockExpansionCommand.Execute().Subscribe();
                Dispatcher.UIThread.RunJobs();
            }, CancellationToken.None);

            await Task.Delay(EditorScreenTestHelpers.PreviewWaitMilliseconds);
            await EditorScreenTestHelpers.WaitForPreviewAsync(session, editor);

            (int defaultRowCount, int expandedSectionRowCount) = await session.Dispatch(() =>
            {
                EditorView view = EditorScreenTestHelpers.RequireView(window);
                TableOfContentsDockView tocView = view.FindControl<TableOfContentsDockView>("TocDockControl")
                    ?? throw new InvalidOperationException("TocDockControl not found.");
                StackPanel itemsPanel = tocView.FindControl<StackPanel>("TocItemsPanel")
                    ?? throw new InvalidOperationException("TocItemsPanel not found.");

                Dispatcher.UIThread.RunJobs();
                int initialRows = itemsPanel.Children.Count;

                string section11Id = editor.TableOfContentsDock.State.Items[0].Children[0].Id;
                editor.TableOfContentsDock.ToggleItemExpansionCommand.Execute(section11Id).Subscribe();
                Dispatcher.UIThread.RunJobs();
                int afterExpandRows = itemsPanel.Children.Count;

                return (initialRows, afterExpandRows);
            }, CancellationToken.None);

            Assert.Equal(3, defaultRowCount);
            Assert.Equal(4, expandedSectionRowCount);
        }
        finally
        {
            if (window is not null)
            {
                await session.Dispatch(() =>
                {
                    window.Close();
                    Dispatcher.UIThread.RunJobs();
                }, CancellationToken.None);
            }
        }
    }
}
