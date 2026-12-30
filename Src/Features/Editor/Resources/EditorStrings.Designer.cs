using System.Globalization;
using System.Resources;

#nullable enable

namespace Valeria.Src.Features.Editor.Resources;

/// <summary>
/// Strongly-typed access to Editor/Resources/EditorStrings.resx.
/// Mirrors the output of PublicResXFileCodeGenerator.
/// </summary>
public static class EditorStrings
{
    private static ResourceManager? _resourceManager;
    private static CultureInfo? _resourceCulture;

    public static ResourceManager ResourceManager
    {
        get
        {
            _resourceManager ??= new ResourceManager(
                "Valeria.Src.Features.Editor.Resources.EditorStrings",
                typeof(EditorStrings).Assembly);

            return _resourceManager;
        }
    }

    public static CultureInfo? Culture
    {
        get => _resourceCulture;
        set => _resourceCulture = value;
    }

    public static string OpenFile => ResourceManager.GetString("OpenFile", _resourceCulture)!;

    public static string NewNote => ResourceManager.GetString("NewNote", _resourceCulture)!;

    public static string UnsavedChangesTitle => ResourceManager.GetString("UnsavedChangesTitle", _resourceCulture)!;

    public static string UnsavedChangesMessage => ResourceManager.GetString("UnsavedChangesMessage", _resourceCulture)!;

    public static string UnsavedChangesCloseMessage => ResourceManager.GetString("UnsavedChangesCloseMessage", _resourceCulture)!;

    public static string DiscardChanges => ResourceManager.GetString("DiscardChanges", _resourceCulture)!;

    public static string SaveFile => ResourceManager.GetString("SaveFile", _resourceCulture)!;

    public static string SaveFileAs => ResourceManager.GetString("SaveFileAs", _resourceCulture)!;

    public static string TogglePreview => ResourceManager.GetString("TogglePreview", _resourceCulture)!;

    public static string ToggleEditor => ResourceManager.GetString("ToggleEditor", _resourceCulture)!;

    public static string Bold => ResourceManager.GetString("Bold", _resourceCulture)!;

    public static string Italic => ResourceManager.GetString("Italic", _resourceCulture)!;

    public static string Strikethrough => ResourceManager.GetString("Strikethrough", _resourceCulture)!;

    public static string InlineCode => ResourceManager.GetString("InlineCode", _resourceCulture)!;

    public static string InsertLink => ResourceManager.GetString("InsertLink", _resourceCulture)!;

    public static string Heading1 => ResourceManager.GetString("Heading1", _resourceCulture)!;

    public static string Heading2 => ResourceManager.GetString("Heading2", _resourceCulture)!;

    public static string Heading3 => ResourceManager.GetString("Heading3", _resourceCulture)!;

    public static string BulletList => ResourceManager.GetString("BulletList", _resourceCulture)!;

    public static string NumberedList => ResourceManager.GetString("NumberedList", _resourceCulture)!;

    public static string Quote => ResourceManager.GetString("Quote", _resourceCulture)!;

    public static string CodeBlock => ResourceManager.GetString("CodeBlock", _resourceCulture)!;

    public static string InsertTable => ResourceManager.GetString("InsertTable", _resourceCulture)!;

    public static string CopyCode => ResourceManager.GetString("CopyCode", _resourceCulture)!;
    public static string Copy => ResourceManager.GetString("Copy", _resourceCulture)!;

    public static string PlainText => ResourceManager.GetString("PlainText", _resourceCulture)!;

    public static string Words => ResourceManager.GetString("Words", _resourceCulture)!;

    public static string StartTypingHint => ResourceManager.GetString("StartTypingHint", _resourceCulture)!;

    public static string ImagePlaceholder => ResourceManager.GetString("ImagePlaceholder", _resourceCulture)!;

    public static string PreviewUpdating => ResourceManager.GetString("PreviewUpdating", _resourceCulture)!;

    public static string StatusCaret => ResourceManager.GetString("StatusCaret", _resourceCulture)!;

    public static string PlaceholderBoldText => ResourceManager.GetString("PlaceholderBoldText", _resourceCulture)!;

    public static string PlaceholderItalicText => ResourceManager.GetString("PlaceholderItalicText", _resourceCulture)!;

    public static string PlaceholderStrikeText => ResourceManager.GetString("PlaceholderStrikeText", _resourceCulture)!;

    public static string PlaceholderCodeText => ResourceManager.GetString("PlaceholderCodeText", _resourceCulture)!;

    public static string PlaceholderLinkText => ResourceManager.GetString("PlaceholderLinkText", _resourceCulture)!;
 
    public static string FindInPreview => ResourceManager.GetString("FindInPreview", _resourceCulture)!;

    public static string FindPlaceholder => ResourceManager.GetString("FindPlaceholder", _resourceCulture)!;

    public static string PreviousMatch => ResourceManager.GetString("PreviousMatch", _resourceCulture)!;

    public static string NextMatch => ResourceManager.GetString("NextMatch", _resourceCulture)!;

    public static string CloseSearch => ResourceManager.GetString("CloseSearch", _resourceCulture)!;

    public static string MatchCase => ResourceManager.GetString("MatchCase", _resourceCulture)!;

    public static string NoMatches => ResourceManager.GetString("NoMatches", _resourceCulture)!;

    public static string MatchCountFormat => ResourceManager.GetString("MatchCountFormat", _resourceCulture)!;

    public static string Settings => ResourceManager.GetString("Settings", _resourceCulture)!;
 
    public static string FilesDockTitle => ResourceManager.GetString("FilesDockTitle", _resourceCulture)!;

    public static string FavoritesMode => ResourceManager.GetString("FavoritesMode", _resourceCulture)!;

    public static string RecentMode => ResourceManager.GetString("RecentMode", _resourceCulture)!;

    public static string AddCurrentToFavorites => ResourceManager.GetString("AddCurrentToFavorites", _resourceCulture)!;

    public static string AlreadyInFavorites => ResourceManager.GetString("AlreadyInFavorites", _resourceCulture)!;

    public static string CannotAddUnsavedFile => ResourceManager.GetString("CannotAddUnsavedFile", _resourceCulture)!;

    public static string CustomNamePlaceholder => ResourceManager.GetString("CustomNamePlaceholder", _resourceCulture)!;

    public static string Confirm => ResourceManager.GetString("Confirm", _resourceCulture)!;

    public static string Cancel => ResourceManager.GetString("Cancel", _resourceCulture)!;

    public static string RemoveFavorite => ResourceManager.GetString("RemoveFavorite", _resourceCulture)!;

    public static string LastOpenedNonFavorite => ResourceManager.GetString("LastOpenedNonFavorite", _resourceCulture)!;

    public static string NoFavoritesYet => ResourceManager.GetString("NoFavoritesYet", _resourceCulture)!;

    public static string NoRecentFilesYet => ResourceManager.GetString("NoRecentFilesYet", _resourceCulture)!;

    public static string ToggleDock => ResourceManager.GetString("ToggleDock", _resourceCulture)!;

    public static string CollapseDock => ResourceManager.GetString("CollapseDock", _resourceCulture)!;

    public static string TocDockTitle => ResourceManager.GetString("TocDockTitle", _resourceCulture)!;

    public static string ToggleTocDock => ResourceManager.GetString("ToggleTocDock", _resourceCulture)!;

    public static string NoHeadingsYet => ResourceManager.GetString("NoHeadingsYet", _resourceCulture)!;

    public static string ExpandSection => ResourceManager.GetString("ExpandSection", _resourceCulture)!;

    public static string CollapseSection => ResourceManager.GetString("CollapseSection", _resourceCulture)!;
 
    public static string CopySkillName => ResourceManager.GetString("CopySkillName", _resourceCulture)!;

    public static string Copied => ResourceManager.GetString("Copied", _resourceCulture)!;

    public static string SkillMetadata => ResourceManager.GetString("SkillMetadata", _resourceCulture)!;

    public static string Metadata => ResourceManager.GetString("Metadata", _resourceCulture)!;

    public static string AdditionalProperties => ResourceManager.GetString("AdditionalProperties", _resourceCulture)!;

    public static string ImageZoomIn => ResourceManager.GetString("ImageZoomIn", _resourceCulture)!;

    public static string ImageZoomOut => ResourceManager.GetString("ImageZoomOut", _resourceCulture)!;

    public static string ImageFitToScreen => ResourceManager.GetString("ImageFitToScreen", _resourceCulture)!;

    public static string ImageActualSize => ResourceManager.GetString("ImageActualSize", _resourceCulture)!;

    public static string ImageCloseViewer => ResourceManager.GetString("ImageCloseViewer", _resourceCulture)!;

    public static string ImageZoomHint => ResourceManager.GetString("ImageZoomHint", _resourceCulture)!;
}
