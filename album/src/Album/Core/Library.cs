using System.Collections.Concurrent;
using System.Text.Json;

namespace Album.Core;

public sealed record ScanResult(IReadOnlyList<MediaItem> Items, bool Unfinished);

/// <summary>Czyta folder i pamięta wynik, żeby następne otwarcie było natychmiastowe.</summary>
public sealed class Library(string folder, string indexFile)
{
    static readonly EnumerationOptions Walk = new()
    {
        RecurseSubdirectories = true, IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
    };

    ConcurrentDictionary<string, MediaItem>? _known;

    public string Folder => folder;

    public ScanResult Scan(Action<int, int>? progress = null, CancellationToken stop = default)
    {
        _known ??= LoadIndex();
        // EnumerateFiles rzuci DirectoryNotFoundException, gdy dysk jest odłączony.
        var files = new DirectoryInfo(folder).EnumerateFiles("*", Walk)
            .Where(f => MetadataReader.KindOf(f.Name) is not null && !f.Name.StartsWith("._")).ToList();

        var found = new ConcurrentBag<MediaItem>();
        int done = 0, unfinished = 0, fresh = 0;
        Parallel.ForEach(files, new ParallelOptions { CancellationToken = stop, MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount) }, f =>
        {
            try
            {
                var rel = Path.GetRelativePath(folder, f.FullName);
                if (!_known.TryGetValue(rel, out var item) || item.Size != f.Length || item.MTimeTicks != f.LastWriteTimeUtc.Ticks)
                {
                    item = MetadataReader.Read(folder, f);
                    _known[rel] = item;
                    Interlocked.Increment(ref fresh);
                }
                found.Add(item.Root == folder ? item : item with { Root = folder });
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Interlocked.Exchange(ref unfinished, 1); }
            progress?.Invoke(Interlocked.Increment(ref done), files.Count);
        });

        var gone = _known.Keys.Except(found.Select(i => i.RelPath)).ToList();
        if (unfinished == 0) foreach (var k in gone) _known.TryRemove(k, out _);
        if (fresh > 0 || gone.Count > 0) SaveIndex();
        return new ScanResult(PairLivePhotos(found).OrderBy(i => i.Taken).ThenBy(i => i.RelPath, StringComparer.OrdinalIgnoreCase).ToList(), unfinished == 1);
    }

    /// <summary>IMG_1.HEIC + IMG_1.MOV to jedno żywe zdjęcie z iPhone'a, a nie dwa wspomnienia.</summary>
    static IEnumerable<MediaItem> PairLivePhotos(IEnumerable<MediaItem> items)
    {
        foreach (var g in items.GroupBy(i => Path.ChangeExtension(i.RelPath, null), StringComparer.OrdinalIgnoreCase))
        {
            var photos = g.Where(i => i.Kind == MediaKind.Photo).ToList();
            var film = g.FirstOrDefault(i => i.Kind == MediaKind.Film && i.Seconds is > 0 and < 5 && i.Name.EndsWith(".mov", StringComparison.OrdinalIgnoreCase));
            if (photos.Count == 1 && film is not null)
            {
                yield return photos[0] with { MotionPath = film.FullPath };
                foreach (var other in g.Where(i => i.Kind == MediaKind.Film && i != film)) yield return other;
            }
            else foreach (var i in g) yield return i;
        }
    }

    ConcurrentDictionary<string, MediaItem> LoadIndex()
    {
        try
        {
            var list = JsonSerializer.Deserialize<List<MediaItem>>(File.ReadAllBytes(indexFile));
            return new(list!.Select(i => KeyValuePair.Create(i.RelPath, i)));
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException or ArgumentException) { return new(); }
    }

    void SaveIndex()
    {
        try { SafeFile.Write(indexFile, JsonSerializer.SerializeToUtf8Bytes(_known!.Values)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* to tylko przyspieszenie */ }
    }
}
