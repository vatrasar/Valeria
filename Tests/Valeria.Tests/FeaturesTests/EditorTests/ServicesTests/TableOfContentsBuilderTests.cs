using System.Collections.Immutable;
using Valeria.Src.Core.Markdown;
using Valeria.Src.Features.Editor.Domain.Models;
using Valeria.Src.Features.Editor.Domain.Services;
using Xunit;

namespace Valeria.Tests.FeaturesTests.EditorTests.ServicesTests;

public sealed class TableOfContentsBuilderTests
{
    [Fact]
    public void BuildFromBlocks_EmptyDocument_ReturnsEmptyList()
    {
        ImmutableList<TableOfContentsItem> result = TableOfContentsBuilder.BuildFromBlocks(ImmutableList<MarkdownBlock>.Empty);

        Assert.Empty(result);
    }

    [Fact]
    public void BuildFromBlocks_NestedHeadings_BuildsHierarchyWithExpectedDepths()
    {
        string markdown = "# Chapter 1\n\n## Section 1.1\n\n### Detail 1.1.1\n\n## Section 1.2\n\n# Chapter 2\n";
        MarkdownContent content = MarkdownParser.Parse(markdown);

        ImmutableList<TableOfContentsItem> result = TableOfContentsBuilder.BuildFromBlocks(content.Blocks);

        Assert.Equal(2, result.Count);
        Assert.Equal("Chapter 1", result[0].Title);
        Assert.Equal(0, result[0].Depth);
        Assert.Equal(1, result[0].Level);
        Assert.Equal(2, result[0].Children.Count);

        TableOfContentsItem section11 = result[0].Children[0];
        Assert.Equal("Section 1.1", section11.Title);
        Assert.Equal(1, section11.Depth);
        Assert.Equal(2, section11.Level);
        Assert.Single(section11.Children);

        TableOfContentsItem detail111 = section11.Children[0];
        Assert.Equal("Detail 1.1.1", detail111.Title);
        Assert.Equal(2, detail111.Depth);
        Assert.Equal(3, detail111.Level);
        Assert.False(detail111.HasChildren);

        Assert.Equal("Section 1.2", result[0].Children[1].Title);
        Assert.Equal(1, result[0].Children[1].Depth);

        Assert.Equal("Chapter 2", result[1].Title);
        Assert.Equal(0, result[1].Depth);
        Assert.Empty(result[1].Children);
    }

    [Fact]
    public void BuildFromBlocks_SkippedHeadingLevels_AssignsRelativeDepthWithoutEmptyLevels()
    {
        string markdown = "## Intro\n\n#### Deep\n\n### Normal\n";
        MarkdownContent content = MarkdownParser.Parse(markdown);

        ImmutableList<TableOfContentsItem> result = TableOfContentsBuilder.BuildFromBlocks(content.Blocks);

        Assert.Single(result);
        Assert.Equal("Intro", result[0].Title);
        Assert.Equal(0, result[0].Depth);
        Assert.Equal(2, result[0].Children.Count);
        Assert.Equal("Deep", result[0].Children[0].Title);
        Assert.Equal(1, result[0].Children[0].Depth);
        Assert.Equal("Normal", result[0].Children[1].Title);
        Assert.Equal(1, result[0].Children[1].Depth);
    }

    [Fact]
    public void BuildFromBlocks_DuplicateTitles_ProducesUniqueIdsAndDistinctOffsets()
    {
        string markdown = "# One\n\n## Examples\n\n# Two\n\n## Examples\n";
        MarkdownContent content = MarkdownParser.Parse(markdown);

        ImmutableList<TableOfContentsItem> result = TableOfContentsBuilder.BuildFromBlocks(content.Blocks);

        TableOfContentsItem first = result[0].Children[0];
        TableOfContentsItem second = result[1].Children[0];

        Assert.NotEqual(first.Id, second.Id);
        Assert.True(second.SourceSpan.StartOffset > first.SourceSpan.StartOffset);
    }

    [Fact]
    public void BuildFromBlocks_FormattedHeadingText_ExtractsPlainTextTitleAndSectionNumber()
    {
        string markdown = "# Title\n\n## **Bold** and `code` [link](https://example.com)\n";
        MarkdownContent content = MarkdownParser.Parse(markdown);

        ImmutableList<TableOfContentsItem> result = TableOfContentsBuilder.BuildFromBlocks(content.Blocks);

        TableOfContentsItem section = result[0].Children[0];
        Assert.Equal("Bold and code link", section.Title);
        Assert.Equal("1.", section.SectionNumber);
    }

    [Fact]
    public void BuildFromBlocks_HeadingsInsideQuote_IncludesNestedHeading()
    {
        string markdown = "# Root\n\n> ## Quoted Heading\n";
        MarkdownContent content = MarkdownParser.Parse(markdown);

        ImmutableList<TableOfContentsItem> result = TableOfContentsBuilder.BuildFromBlocks(content.Blocks);

        Assert.Single(result);
        Assert.Single(result[0].Children);
        Assert.Equal("Quoted Heading", result[0].Children[0].Title);
    }

    [Fact]
    public void BuildFromBlocks_EmptyHeading_SkipsBlankEntry()
    {
        string markdown = "# \n\n# Real Heading\n";
        MarkdownContent content = MarkdownParser.Parse(markdown);

        ImmutableList<TableOfContentsItem> result = TableOfContentsBuilder.BuildFromBlocks(content.Blocks);

        Assert.Single(result);
        Assert.Equal("Real Heading", result[0].Title);
    }

    [Fact]
    public void AreStructurallyEqual_IdenticalTrees_ReturnsTrue()
    {
        string markdown = "# A\n\n## B\n";
        ImmutableList<TableOfContentsItem> first = TableOfContentsBuilder.BuildFromBlocks(MarkdownParser.Parse(markdown).Blocks);
        ImmutableList<TableOfContentsItem> second = TableOfContentsBuilder.BuildFromBlocks(MarkdownParser.Parse(markdown).Blocks);

        Assert.True(TableOfContentsBuilder.AreStructurallyEqual(first, second));
    }

    [Fact]
    public void AreStructurallyEqual_ChangedTitle_ReturnsFalse()
    {
        ImmutableList<TableOfContentsItem> first = TableOfContentsBuilder.BuildFromBlocks(MarkdownParser.Parse("# A\n").Blocks);
        ImmutableList<TableOfContentsItem> second = TableOfContentsBuilder.BuildFromBlocks(MarkdownParser.Parse("# B\n").Blocks);

        Assert.False(TableOfContentsBuilder.AreStructurallyEqual(first, second));
    }
}
