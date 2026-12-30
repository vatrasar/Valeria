using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;

namespace Valeria.Src.Features.Editor.Domain.Services;

/// <summary>
/// Loads images from data URIs, remote HTTP/HTTPS endpoints and local filesystem paths.
/// Keeps an in-memory cache of decoded bitmaps to prevent repeated disk and network I/O.
/// </summary>
public sealed class MarkdownImageLoader : IMarkdownImageLoader, IDisposable
{
    private const int MaxImageBytes = 25 * 1024 * 1024;
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(15);

    private readonly HttpClient _httpClient;
    private readonly ConcurrentDictionary<string, Task<Bitmap?>> _cache = new(StringComparer.Ordinal);

    public MarkdownImageLoader(HttpClient? httpClient = null)
    {
        _httpClient = httpClient ?? CreateDefaultHttpClient();
    }

    /// <summary>
    /// Asynchronously loads an image from a URL, local path or data URI.
    /// Used by MarkdownPreviewBuilder during preview rendering.
    /// </summary>
    public Task<Bitmap?> LoadImageAsync(string url, string? baseDirectory = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(url))
            return Task.FromResult<Bitmap?>(null);

        string cacheKey = BuildCacheKey(url, baseDirectory);
        bool isRemote = IsHttpUri(url.Trim());

        Task<Bitmap?> loadTask = _cache.GetOrAdd(cacheKey, _ => FetchImageAsync(url, baseDirectory));

        if (!isRemote)
            _ = RemoveCacheEntryIfFailedAsync(cacheKey, loadTask);

        return loadTask;
    }

    /// <summary>
    /// Attempts to retrieve a previously cached image synchronously.
    /// Used by MarkdownPreviewBuilder to avoid layout flicker.
    /// </summary>
    public bool TryGetCached(string url, string? baseDirectory, out Bitmap? bitmap)
    {
        bitmap = null;

        if (string.IsNullOrWhiteSpace(url))
            return false;

        string cacheKey = BuildCacheKey(url, baseDirectory);

        if (!_cache.TryGetValue(cacheKey, out Task<Bitmap?>? task) || !task.IsCompletedSuccessfully)
            return false;

        bitmap = task.Result;
        return true;
    }

    /// <summary>
    /// Clears the in-memory image cache.
    /// </summary>
    public void ClearCache()
    {
        _cache.Clear();
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        _cache.Clear();
    }

    private async Task RemoveCacheEntryIfFailedAsync(string cacheKey, Task<Bitmap?> loadTask)
    {
        Bitmap? result = null;
        try
        {
            result = await loadTask.ConfigureAwait(false);
        }
        catch (Exception)
        {
            _cache.TryRemove(new KeyValuePair<string, Task<Bitmap?>>(cacheKey, loadTask));
            return;
        }

        if (result is null)
            _cache.TryRemove(new KeyValuePair<string, Task<Bitmap?>>(cacheKey, loadTask));
    }

    private static HttpClient CreateDefaultHttpClient()
    {
        HttpClient client = new() { Timeout = DefaultTimeout };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ValeriaMarkdown/1.0");

        return client;
    }

    private static string BuildCacheKey(string url, string? baseDirectory)
    {
        if (string.IsNullOrWhiteSpace(baseDirectory))
            return url.Trim();

        return $"{baseDirectory.Trim()}::{url.Trim()}";
    }

    private async Task<Bitmap?> FetchImageAsync(string url, string? baseDirectory)
    {
        string trimmed = UnwrapAngleBrackets(url.Trim());

        if (IsDataUri(trimmed))
            return LoadDataUri(trimmed);

        if (IsHttpUri(trimmed))
            return await LoadRemoteImageAsync(trimmed).ConfigureAwait(false);

        if (IsFileUri(trimmed))
            return await Task.Run(() => LoadFileUri(trimmed, baseDirectory)).ConfigureAwait(false);

        return await Task.Run(() => ResolveAndLoadLocalFile(trimmed, baseDirectory)).ConfigureAwait(false);
    }

    private static string UnwrapAngleBrackets(string value)
    {
        if (value.Length >= 2 && value[0] == '<' && value[^1] == '>')
            return value[1..^1].Trim();

        return value;
    }

    private static bool IsDataUri(string url)
    {
        return url.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsHttpUri(string url)
    {
        return url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsFileUri(string url)
    {
        return url.StartsWith("file:", StringComparison.OrdinalIgnoreCase);
    }

    private static Bitmap? LoadDataUri(string url)
    {
        int commaIndex = url.IndexOf(',');
        if (commaIndex < 0)
            return null;

        string metadata = url[..commaIndex];
        string payload = url[(commaIndex + 1)..];

        if (!metadata.Contains(";base64", StringComparison.OrdinalIgnoreCase))
            return null;

        try
        {
            byte[] bytes = Convert.FromBase64String(payload.Trim());
            using MemoryStream stream = new(bytes);

            return new Bitmap(stream);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private async Task<Bitmap?> LoadRemoteImageAsync(string url)
    {
        try
        {
            using HttpResponseMessage response = await _httpClient.GetAsync(
                url,
                HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
                return null;

            if (response.Content.Headers.ContentLength > MaxImageBytes)
                return null;

            byte[] data = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
            if (data.Length > MaxImageBytes)
                return null;

            using MemoryStream stream = new(data);

            return new Bitmap(stream);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static Bitmap? LoadFileUri(string url, string? baseDirectory)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out Uri? parsed) && parsed.IsFile)
        {
            Bitmap? loaded = LoadLocalFile(parsed.LocalPath);
            if (loaded is not null)
                return loaded;
        }

        string stripped = StripFileScheme(url);
        return ResolveAndLoadLocalFile(stripped, baseDirectory);
    }

    private static string StripFileScheme(string url)
    {
        if (url.StartsWith("file://localhost/", StringComparison.OrdinalIgnoreCase))
            return url["file://localhost".Length..];

        if (url.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
            return url["file://".Length..];

        if (url.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            return url["file:".Length..];

        return url;
    }

    private static Bitmap? ResolveAndLoadLocalFile(string url, string? baseDirectory)
    {
        string normalized = NormalizeLocalPath(url);
        if (string.IsNullOrWhiteSpace(normalized))
            return null;

        foreach (string variant in EnumerateSeparatorVariants(normalized))
        {
            Bitmap? bitmap = TryLoadPathVariant(variant, baseDirectory);
            if (bitmap is not null)
                return bitmap;
        }

        return null;
    }

    private static string NormalizeLocalPath(string rawUrl)
    {
        string unescaped = SafeUnescapeDataString(rawUrl);
        string cleaned = CleanPath(unescaped);
        return ExpandHomeDirectory(cleaned);
    }

    private static string SafeUnescapeDataString(string value)
    {
        try
        {
            return Uri.UnescapeDataString(value);
        }
        catch (UriFormatException)
        {
            return value;
        }
    }

    private static string CleanPath(string path)
    {
        int queryIndex = path.IndexOf('?');
        int fragmentIndex = path.IndexOf('#');
        int cutIndex = ResolveCutIndex(queryIndex, fragmentIndex);

        if (cutIndex > 0)
            return path[..cutIndex];

        return path;
    }

    private static int ResolveCutIndex(int queryIndex, int fragmentIndex)
    {
        if (queryIndex > 0 && fragmentIndex > 0)
            return Math.Min(queryIndex, fragmentIndex);

        return Math.Max(queryIndex, fragmentIndex);
    }

    private static string ExpandHomeDirectory(string path)
    {
        if (path == "~")
            return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        if (!path.StartsWith("~/", StringComparison.Ordinal) && !path.StartsWith("~\\", StringComparison.Ordinal))
            return path;

        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrEmpty(home))
            return path;

        return Path.Combine(home, path[2..]);
    }

    private static IEnumerable<string> EnumerateSeparatorVariants(string path)
    {
        yield return path;

        char foreignSeparator = Path.DirectorySeparatorChar == '/' ? '\\' : '/';
        if (path.Contains(foreignSeparator))
            yield return path.Replace(foreignSeparator, Path.DirectorySeparatorChar);
    }

    private static Bitmap? TryLoadPathVariant(string path, string? baseDirectory)
    {
        if (Path.IsPathRooted(path))
            return LoadLocalFile(path);

        if (!string.IsNullOrWhiteSpace(baseDirectory))
        {
            string? combined = TryCombineFullPath(baseDirectory, path);
            Bitmap? fromBase = combined is null ? null : LoadLocalFile(combined);
            if (fromBase is not null)
                return fromBase;
        }

        string? fallback = TryGetFullPath(path);
        return fallback is null ? null : LoadLocalFile(fallback);
    }

    private static string? TryCombineFullPath(string baseDirectory, string relativePath)
    {
        try
        {
            return Path.GetFullPath(Path.Combine(baseDirectory, relativePath));
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string? TryGetFullPath(string path)
    {
        try
        {
            return Path.GetFullPath(path);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static Bitmap? LoadLocalFile(string filePath)
    {
        try
        {
            if (!File.Exists(filePath))
                return null;

            using FileStream stream = new(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

            return new Bitmap(stream);
        }
        catch (Exception)
        {
            return null;
        }
    }
}
