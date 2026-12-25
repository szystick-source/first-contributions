using System.Text.Json.Serialization;

namespace Album.Core;

public enum MediaKind { Photo, Film }

/// <summary>Jedno zdjęcie albo filmik z folderu. Opis pliku, nigdy sam plik.</summary>
public sealed record MediaItem
{
    public required string RelPath { get; init; }
    public required long Size { get; init; }
    public required long MTimeTicks { get; init; }
    public required MediaKind Kind { get; init; }
    public required DateTime Taken { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public double Seconds { get; init; }
    public bool Broken { get; init; }

    [JsonIgnore] public string Root { get; init; } = "";
    /// <summary>Filmik doklejony do zdjęcia (Live Photo), jeśli leży obok pod tą samą nazwą.</summary>
    [JsonIgnore] public string? MotionPath { get; init; }

    [JsonIgnore] public string FullPath => Path.Combine(Root, RelPath);
    [JsonIgnore] public string Name => Path.GetFileName(RelPath);
    /// <summary>Podpisy i ulubione wiszą na nazwie i rozmiarze, więc przeżyją przeniesienie folderu.</summary>
    [JsonIgnore] public string Key => $"{Name.ToLowerInvariant()}|{Size}";
    [JsonIgnore] public double Aspect => Width > 0 && Height > 0 ? Math.Clamp((double)Width / Height, 0.4, 2.6) : 4.0 / 3;
}
