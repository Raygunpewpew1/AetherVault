using SkiaSharp;
using System.Collections.Concurrent;

namespace AetherVault.Services;

public class ImageCacheService : IDisposable
{
    private readonly FileImageCache _fileCache;

    // L1 Cache: Map key -> (Image, Node)
    private readonly ConcurrentDictionary<string, (SKImage Image, LinkedListNode<string> Node)> _cache = new();
    private readonly LinkedList<string> _lruList = new();
    private readonly object _lruLock = new();

    // Keep enough images for ~3-4 screens of content to ensure smooth scrolling
    private const int MaxMemoryImages = 100;

    public ImageCacheService(FileImageCache fileCache)
    {
        _fileCache = fileCache;
    }

    public SKImage? GetMemoryImage(string key)
    {
        lock (_lruLock)
        {
            if (_cache.TryGetValue(key, out var entry))
            {
                TouchLru(entry.Node);
                return entry.Image;
            }
        }
        return null;
    }

    public async Task<SKImage?> GetImageAsync(string key, bool useFileCache = true)
    {
        var memory = GetMemoryImage(key);
        if (memory != null)
            return memory;

        // 2. L2 File Cache
        if (useFileCache)
        {
            var img = await _fileCache.GetImageAsync(key);
            if (img != null)
                return AddToMemoryCache(key, img);
        }

        return null;
    }

    /// <summary>
    /// Stores <paramref name="image"/> in the memory cache. If the key is already present,
    /// disposes the unused incoming image and returns the cached instance.
    /// </summary>
    public SKImage AddToMemoryCache(string key, SKImage image)
    {
        lock (_lruLock)
        {
            if (_cache.TryGetValue(key, out var existing))
            {
                TouchLru(existing.Node);
                if (!ReferenceEquals(existing.Image, image))
                    image.Dispose();
                return existing.Image;
            }

            // Evict if full
            if (_cache.Count >= MaxMemoryImages)
            {
                var first = _lruList.First;
                if (first != null)
                {
                    _lruList.RemoveFirst();
                    if (_cache.TryRemove(first.Value, out var entry))
                    {
                        entry.Image.Dispose();
                    }
                }
            }

            var node = new LinkedListNode<string>(key);
            _lruList.AddLast(node);
            _cache[key] = (image, node);
            return image;
        }
    }

    private void TouchLru(LinkedListNode<string> node)
    {
        // Quick check to avoid locking if already at end?
        // LinkedList doesn't expose "IsLast" easily without checking Next == null.
        if (node.Next == null) return;

        lock (_lruLock)
        {
            if (node.List == _lruList)
            {
                _lruList.Remove(node);
                _lruList.AddLast(node);
            }
        }
    }

    public void Dispose()
    {
        foreach (var entry in _cache.Values)
        {
            entry.Image.Dispose();
        }
        _cache.Clear();
        _lruList.Clear();
    }
}
