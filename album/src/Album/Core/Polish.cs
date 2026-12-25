namespace Album.Core;

public static class Polish
{
    public static readonly string[] Months = ["styczeń", "luty", "marzec", "kwiecień", "maj", "czerwiec", "lipiec", "sierpień", "wrzesień", "październik", "listopad", "grudzień"];
    static readonly string[] Of = ["stycznia", "lutego", "marca", "kwietnia", "maja", "czerwca", "lipca", "sierpnia", "września", "października", "listopada", "grudnia"];

    public static string MonthTitle(int year, int month) => char.ToUpper(Months[month - 1][0]) + Months[month - 1][1..] + " " + year;
    public static string Day(DateTime d) => $"{d.Day} {Of[d.Month - 1]} {d.Year}";

    public static string Count(int n, string one, string few, string many)
    {
        var form = n == 1 ? one : n % 10 is >= 2 and <= 4 && n % 100 is < 12 or > 14 ? few : many;
        return $"{n} {form}";
    }

    public static string Contents(int photos, int films)
    {
        var p = Count(photos, "zdjęcie", "zdjęcia", "zdjęć");
        var f = Count(films, "filmik", "filmiki", "filmików");
        return films == 0 ? p : photos == 0 ? f : $"{p} i {f}";
    }
}
