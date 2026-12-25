namespace Album.Core;

public static class SafeFile
{
    /// <summary>Zapis przez plik obok i podmianę: przerwa w prądzie nie zje podpisów.</summary>
    public static void Write(string path, byte[] data)
    {
        System.IO.Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = $"{path}.{Environment.CurrentManagedThreadId}.nowy";
        using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write))
        {
            f.Write(data);
            f.Flush(true);
        }
        File.Move(tmp, path, true);
    }
}
