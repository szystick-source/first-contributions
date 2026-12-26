using System.Buffers.Binary;

namespace Album.Media;

/// <summary>iPhone zapisuje w pliku HEIC także małą miniaturę. Rozpakowanie jej trwa ułamek czasu całego zdjęcia,
/// ale biblioteka umie czytać tylko obraz główny. Dlatego w kopii w pamięci wskazujemy miniaturę jako obraz główny. Plik na dysku zostaje nietknięty.</summary>
public static class HeicMini
{
    public static byte[]? Swap(byte[] d)
    {
        if (Box(d, 0, d.Length, "meta") is not { } meta) return null;
        int from = meta.At + 4, to = meta.End; // za wersją i flagami
        if (Box(d, from, to, "pitm") is not { } pitm || Box(d, from, to, "iref") is not { } iref) return null;
        var wide = d[pitm.At] > 0; var main = wide ? BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(pitm.At + 4)) : BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(pitm.At + 4));
        var big = d[iref.At] > 0; var id = big ? 4 : 2;
        for (var at = iref.At + 4; at + 8 <= iref.End;)
        {
            var size = (int)BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(at)); if (size < 8 || at + size > iref.End) return null;
            if (Is(d, at + 4, "thmb"))
            {
                uint Id(int i) => big ? BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(i)) : BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(i));
                var mini = Id(at + 8); int many = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(at + 8 + id));
                for (var k = 0; k < many; k++)
                    if (Id(at + 10 + id + k * id) == main)
                    {
                        if (wide) BinaryPrimitives.WriteUInt32BigEndian(d.AsSpan(pitm.At + 4), mini); else BinaryPrimitives.WriteUInt16BigEndian(d.AsSpan(pitm.At + 4), (ushort)mini);
                        "cdsc"u8.CopyTo(d.AsSpan(at + 4)); // przestaje być „czyjąś miniaturą”
                        return d;
                    }
            }
            at += size;
        }
        return null;
    }

    static bool Is(byte[] d, int at, string name) => d[at] == name[0] && d[at + 1] == name[1] && d[at + 2] == name[2] && d[at + 3] == name[3];

    static (int At, int End)? Box(byte[] d, int from, int to, string name)
    {
        while (from + 8 <= to)
        {
            long size = BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(from)); var head = 8;
            if (size == 1 && from + 16 <= to) { size = BinaryPrimitives.ReadInt64BigEndian(d.AsSpan(from + 8)); head = 16; } else if (size == 0) size = to - from;
            if (size < head || from + size > to) return null;
            if (Is(d, from + 4, name)) return (from + head, (int)(from + size));
            from += (int)size;
        }
        return null;
    }
}
