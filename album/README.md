# Album

Natywna aplikacja na Windows 11: papierowy album ze zdjęciami z iPhone'a. Założenia są w [`../BRIEF.md`](../BRIEF.md).

## Używanie

1. Uruchom `Album.exe`. Niczego nie trzeba instalować. Pierwsze uruchomienie trwa dłużej, bo program rozpakowuje się do folderu tymczasowego.
2. Kliknij „Wskaż folder” i wybierz folder, do którego wrzucasz zdjęcia. Nowe pliki same trafią na kartki.
3. Kartki przewracają strzałki, kółko myszy, przyciski „Wcześniej” i „Później”, zakładki lat oraz nazwy miesięcy.
4. Kliknij pod zdjęciem, aby je podpisać, albo serduszko, aby dodać je do ulubionych.
5. „Włącz pokaz” uruchamia pokaz na całym ekranie. Kończy go Esc, a spacja zatrzymuje.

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

Avalonia (MIT), Magick.NET (Apache 2.0), MetadataExtractor (Apache 2.0), LibVLCSharp i LibVLC (LGPL 2.1), kroje Kalam i Familjen Grotesk (OFL).
