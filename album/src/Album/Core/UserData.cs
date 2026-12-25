using System.Text.Json;

namespace Album.Core;

/// <summary>Podpisy, ulubione i ustawienia. Leżą w danych programu, nigdy w folderze ze zdjęciami.</summary>
public sealed class UserData
{
    sealed class Stored
    {
        public string? Folder { get; set; }
        public string? LastSeen { get; set; }
        public string? Theme { get; set; }
        public bool Still { get; set; }
        public Dictionary<string, string> Captions { get; set; } = [];
        public HashSet<string> Favorites { get; set; } = [];
    }

    readonly string _file;
    readonly Lock _lock = new();
    Stored _data;
    bool _dirty;
    readonly Timer _timer;

    public UserData(string dir)
    {
        Dir = dir;
        _file = Path.Combine(dir, "album.json");
        _data = Load(_file) ?? Load(_file + ".kopia") ?? new Stored();
        _timer = new Timer(_ => Flush());
    }

    public string Dir { get; }

    /// <summary>Nie udał się zapis na dysk (np. brak miejsca).</summary>
    public event Action<string>? SaveFailed;

    public static string DefaultDir =>
        Environment.GetEnvironmentVariable("ALBUM_DANE") is { Length: > 0 } d ? d
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Album");

    public string? Folder { get => _data.Folder; set { lock (_lock) _data.Folder = value; Touch(); } }
    public string? LastSeen { get => _data.LastSeen; set { if (_data.LastSeen == value) return; lock (_lock) _data.LastSeen = value; Touch(); } }

    /// <summary>„jasny”, „ciemny” albo nic, czyli tak jak Windows.</summary>
    public string? Theme { get => _data.Theme; set { lock (_lock) _data.Theme = value; Touch(); } }
    public bool Still { get => _data.Still; set { lock (_lock) _data.Still = value; Touch(); } }

    public string Caption(MediaItem i) => _data.Captions.GetValueOrDefault(i.Key, "");

    public void SetCaption(MediaItem i, string text)
    {
        text = text.Trim();
        if (text == Caption(i)) return;
        lock (_lock) { if (text.Length == 0) _data.Captions.Remove(i.Key); else _data.Captions[i.Key] = text; }
        Touch();
    }

    public bool IsFavorite(MediaItem i) => _data.Favorites.Contains(i.Key);

    public bool ToggleFavorite(MediaItem i)
    {
        bool now;
        lock (_lock) { now = _data.Favorites.Add(i.Key); if (!now) _data.Favorites.Remove(i.Key); }
        Touch();
        return now;
    }

    void Touch() { _dirty = true; _timer.Change(400, Timeout.Infinite); }

    public void Flush()
    {
        lock (_lock)
        {
            if (!_dirty) return;
            try
            {
                if (File.Exists(_file) && Load(_file) is not null) File.Copy(_file, _file + ".kopia", true);
                SafeFile.Write(_file, JsonSerializer.SerializeToUtf8Bytes(_data, new JsonSerializerOptions
                {
                    WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                }));
                _dirty = false;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { SaveFailed?.Invoke(e.Message); }
        }
    }

    static Stored? Load(string file)
    {
        try { return JsonSerializer.Deserialize<Stored>(File.ReadAllBytes(file)); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }
}
