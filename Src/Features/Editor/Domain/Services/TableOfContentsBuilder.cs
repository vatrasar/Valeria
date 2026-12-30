using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Valeria.Src.Core.Markdown;
using Valeria.Src.Features.Editor.Domain.Models;

namespace Valeria.Src.Features.Editor.Domain.Services;

/// <summary>
/// Builds a hierarchical table of contents tree from parsed markdown headings.
/// </summary>
public static class TableOfContentsBuilder
{
    private sealed class NodeBuilder
    {
        public string Id { get; }
        public string Title { get; }
        public string? SectionNumber { get; }
        public string? AnchorId { get; }
        public int Level { get; }
        public int Depth { get; }
        public BlockSourceSpan SourceSpan { get; }
        public List<NodeBuilder> Children { get; } = [];

        public NodeBuilder(
            string id,
            string title,
            string? sectionNumber,
            string? anchorId,
            int level,
            int depth,
            BlockSourceSpan sourceSpan)
        {
            Id = id;
            Title = title;
            SectionNumber = sectionNumber;
            AnchorId = anchorId;
            Level = level;
            Depth = depth;
            SourceSpan = sourceSpan;
        }

        public TableOfContentsItem Build()
        {
            ImmutableList<TableOfContentsItem>.Builder builder = ImmutableList.CreateBuilder<TableOfContentsItem>();
            foreach (NodeBuilder child in Children)
                builder.Add(child.Build());

            return new TableOfContentsItem(
                Id,
                Title,
                SectionNumber,
                AnchorId,
                Level,
                Depth,
                SourceSpan,
                builder.ToImmutable());
        }
    }

    /// <summary>
    /// Builds a hierarchical table of contents tree from virtualized markdown chunks.
    /// Invoked by EditorPreviewCoordinator after background parsing completes.
    /// </summary>
    public static ImmutableList<TableOfContentsItem> BuildFromChunks(IReadOnlyList<MarkdownChunk> chunks)
    {
        List<HeadingBlock> headings = [];
        for (int i = 0; i < chunks.Count; i++)
            CollectHeadings(chunks[i].Blocks, headings);

        return BuildTree(headings);
    }

    /// <summary>
    /// Builds a hierarchical table of contents tree from a sequence of markdown blocks.
    /// Used by unit tests and direct markdown inspection.
    /// </summary>
    public static ImmutableList<TableOfContentsItem> BuildFromBlocks(IEnumerable<MarkdownBlock> blocks)
    {
        List<HeadingBlock> headings = [];
        CollectHeadings(blocks, headings);

        return BuildTree(headings);
    }

    /// <summary>
    /// Checks whether two table of contents trees have identical visible structure, titles, numbers, and spans.
    /// Invoked by TableOfContentsDockViewModel to avoid redundant UI rebuilds during typing.
    /// </summary>
    public static bool AreStructurallyEqual(
        IReadOnlyList<TableOfContentsItem> first,
        IReadOnlyList<TableOfContentsItem> second)
    {
        if (first.Count != second.Count)
            return false;

        for (int i = 0; i < first.Count; i++)
        {
            if (!AreNodesEqual(first[i], second[i]))
                return false;
        }

        return true;
    }

    private static bool AreNodesEqual(TableOfContentsItem first, TableOfContentsItem second)
    {
        if (first.Id != second.Id ||
            first.Title != second.Title ||
            first.SectionNumber != second.SectionNumber ||
            first.AnchorId != second.AnchorId ||
            first.Level != second.Level ||
            first.Depth != second.Depth ||
            first.SourceSpan != second.SourceSpan)
        {
            return false;
        }

        return AreStructurallyEqual(first.Children, second.Children);
    }

    private static void CollectHeadings(IEnumerable<MarkdownBlock> blocks, List<HeadingBlock> headings)
    {
        foreach (MarkdownBlock block in blocks)
            ExtractHeadings(block, headings);
    }

    private static void ExtractHeadings(MarkdownBlock block, List<HeadingBlock> headings)
    {
        switch (block)
        {
            case HeadingBlock heading:
                headings.Add(heading);
                break;
            case QuoteBlock quote:
                CollectHeadings(quote.Blocks, headings);
                break;
            case BulletListBlock bullet:
                CollectListItemHeadings(bullet.Items, headings);
                break;
            case OrderedListBlock ordered:
                CollectListItemHeadings(ordered.Items, headings);
                break;
        }
    }

    private static void CollectListItemHeadings(ImmutableList<ListItemBlock> items, List<HeadingBlock> headings)
    {
        for (int i = 0; i < items.Count; i++)
            CollectHeadings(items[i].Blocks, headings);
    }

    private static ImmutableList<TableOfContentsItem> BuildTree(List<HeadingBlock> headings)
    {
        if (headings.Count == 0)
            return ImmutableList<TableOfContentsItem>.Empty;

        List<NodeBuilder> roots = [];
        Stack<NodeBuilder> openParents = new();
        Dictionary<string, int> keyCounts = new(StringComparer.Ordinal);

        for (int i = 0; i < headings.Count; i++)
            AppendHeadingNode(headings[i], roots, openParents, keyCounts);

        ImmutableList<TableOfContentsItem>.Builder result = ImmutableList.CreateBuilder<TableOfContentsItem>();
        foreach (NodeBuilder root in roots)
            result.Add(root.Build());

        return result.ToImmutable();
    }

    private static void AppendHeadingNode(
        HeadingBlock heading,
        List<NodeBuilder> roots,
        Stack<NodeBuilder> openParents,
        Dictionary<string, int> keyCounts)
    {
        string title = HeadingAnchorHelper.ExtractPlainText(heading.Inlines).Trim();
        if (string.IsNullOrEmpty(title))
            return;

        while (openParents.Count > 0 && openParents.Peek().Level >= heading.Level)
            openParents.Pop();

        int depth = openParents.Count;
        string nodeId = BuildStableNodeId(heading, title, keyCounts);

        NodeBuilder node = new(
            nodeId,
            title,
            heading.SectionNumber,
            heading.AnchorId,
            heading.Level,
            depth,
            heading.SourceSpan);

        if (openParents.Count > 0)
            openParents.Peek().Children.Add(node);
        else
            roots.Add(node);

        openParents.Push(node);
    }

    private static string BuildStableNodeId(
        HeadingBlock heading,
        string title,
        Dictionary<string, int> keyCounts)
    {
        string slug = !string.IsNullOrEmpty(heading.AnchorId)
            ? heading.AnchorId
            : HeadingAnchorHelper.GenerateSlug(title);

        if (string.IsNullOrEmpty(slug))
            slug = "heading";

        string scopedKey = $"h{heading.Level}:{slug}";
        int occurrence = keyCounts.TryGetValue(scopedKey, out int existing) ? existing + 1 : 1;
        keyCounts[scopedKey] = occurrence;

        return occurrence == 1 ? scopedKey : $"{scopedKey}#{occurrence}";
    }
}
