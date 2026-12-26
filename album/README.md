# Album

Natywna aplikacja na Windows 11: album ze zdjęciami z iPhone'a, domyślnie ciemny. Założenia są w [`../BRIEF.md`](../BRIEF.md), uwagi i przebieg prac w [`UWAGI.md`](UWAGI.md).

## Używanie

1. Uruchom `Album.exe`. Niczego nie trzeba instalować. Pierwsze uruchomienie trwa dłużej, bo program rozpakowuje się do folderu tymczasowego.
2. Kliknij „Wskaż folder” i wybierz folder, do którego wrzucasz zdjęcia. Nowe pliki pojawią się same.
3. Strony zmieniają: kółko myszy, strzałki po bokach i na klawiaturze, przeciągnięcie myszą. Oś czasu na dole ma kolory Twoich zdjęć; najedź, żeby zobaczyć podgląd, kliknij, żeby tam przejść.
4. Kliknij zdjęcie, żeby je powiększyć. Kółko przybliża, Esc cofa, „Podobne” (klawisz P) pokazuje podobne zdjęcia z innych dni, „Miniatury” (klawisz M) pokazują pasek sąsiednich zdjęć.
5. Kliknij „Dodaj podpis” na zdjęciu, żeby je podpisać, albo serduszko, żeby dodać je do ulubionych.
6. „Pokaz” uruchamia pokaz na całym ekranie. Kończy go Esc, a spacja zatrzymuje.
7. „Dawno niewidziane” przynosi zdjęcia, których najdłużej nikt nie oglądał. Kolejny klik losuje inne.
8. „Ustawienia” na dole po lewej: folder, wygląd (ciemny, jasny, jak w Windows) i animacje.

Zdjęcie i filmik o tej samej nazwie (Live Photo) to jedno wspomnienie; ruch włącza przycisk „Pokaż ruch”.

Podpisy, ulubione i miniatury leżą w `%LOCALAPPDATA%\Album`. Oryginały są otwierane wyłącznie do odczytu. Program nie łączy się z internetem.
Jeśli okno jest czarne (kłopot ze sterownikiem karty graficznej), ustaw zmienną `ALBUM_BEZ_KARTY=1`.

## Budowanie

Potrzebny jest .NET SDK 10.

```bash
dotnet test
dotnet publish src/Album -c Release -r win-x64 -o wydanie
```

Powstaje jeden plik `wydanie/Album.exe` z wbudowanym .NET. Sztuczne zdjęcia do prób tworzy `narzedzia/generuj_zdjecia.py`.

## Użyte biblioteki

Avalonia (MIT), Magick.NET (Apache 2.0), MetadataExtractor (Apache 2.0), LibVLCSharp i LibVLC (LGPL 2.1), krój Familjen Grotesk (OFL), ikony Fluent UI System Icons (MIT).
