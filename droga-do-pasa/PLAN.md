# Droga do pasa — plan

Gra o karierze zawodnika MMA. Godot 4.3, GDScript, renderer *Compatibility* (OpenGL 3 — działa na większości kart w Windows).
Cała gra (3D i interfejs) jest renderowana w **480×270** i skalowana całkowitą wielokrotnością (`stretch=viewport`, `scale_mode=integer`), filtr nearest, bez MSAA/FXAA.

## Architektura

```
scripts/core/     palette.gd (32 kolory), rng, game.gd (autoload: stan gry, zapis/odczyt, sceny)
scripts/fight/    fight_sim.gd    – CZYSTA logika walki (bez węzłów, 60 tików/s, deterministyczna)
                  fight_ai.gd     – sterownik AI (style, trudność, nauka nawyków gracza)
                  fight_view.gd   – scena 3D: czyta stan symulacji i tylko ją rysuje
                  fighter_model.gd– postać z brył: fryzury, brody, tatuaże, spodenki, obrażenia twarzy
                  arena.gd        – klatka, reflektory, dym, tłum, flesze
scripts/career/   career.gd (tydzień, energia, pieniądze, forma, psychika, kontuzje, waga),
                  rivals.gd (30 rywali, ranking, historia walk), story.gd (fabuła i wybory), skills.gd
scripts/ui/       menu, kreator, tydzień, drzewko, HUD walki, podsumowanie
scripts/audio/    sfx.gd – dźwięki i muzyka syntetyzowane w kodzie (własne, bez licencji zewnętrznych)
shaders/          post.gdshader – kwantyzacja do palety 32 kolorów + dithering Bayera 4×4
tests/            testy automatyczne uruchamiane z linii poleceń
```

Logika walki nie zna grafiki: `FightSim.step(inputs)` → stan; widok tylko czyta stan i zdarzenia (trafienie, nokdaun, poddanie). Dzięki temu test 1000 walk działa bez renderowania.

## Grafika
- Paleta 32 kolorów: granaty i czernie, neonowy róż, bursztyn, turkus + skóra, krew, biel.
- Post-process: każdy piksel mapowany do najbliższych 2 kolorów palety z ditheringiem Bayera.
- Kontur 1 px: „odwrócona skorupa” (inverted hull) o grubości równej 1 pikselowi kamery ortograficznej.
- Animacje: pozy kluczowe próbkowane 12 kl./s (skokowo). Kamera przyciągana do siatki pikseli.
- Gala: reflektory (SpotLight3D), dym (cząsteczki), tłum (sylwetki bujające się 12 kl./s), flesze.
- Mocny cios: stop-klatka (hit-stop) + wstrząs kamery o całe piksele. Obrażenia twarzy: opuchlizna, rozcięcia, krew.

## Walka
- Stójka: prosty, sierpowy, podbródkowy, kopnięcie niskie/na korpus/na głowę, blok, unik, klincz, obalenie, ruch.
- Parter: pozycje gardа → pół-garda → bok → dosiad → plecy; akcje: uderzenia, przejście, ucieczka/sweep, wstanie, poddanie.
- Poddanie = krótki pojedynek (naprzemienne wciskanie, pasek dociśnięcia vs ucieczki).
- Kondycja, obrażenia głowy/korpusu/nóg, nokdauny, KO/TKO, decyzje 3 sędziów (10-9).
- AI: 4 style, 3 poziomy trudności, zapamiętuje częstotliwości i sekwencje akcji gracza i je kontruje.
- Rady trenera między rundami na podstawie statystyk rundy.

## Kariera
Kreator (wygląd, pseudonim, waga, styl bazowy) → tygodnie (energia: trening, praca, odpoczynek, media) → walki.
Szczeble: Amator → Lokalne gale → Duża organizacja (fikcyjna „Liga Koloseum”) → walka o pas.
Kontuzje, zbijanie wagi, pieniądze, forma, psychika, drzewko umiejętności, kluby/trenerzy, sponsorzy,
fabuła (główny rywal, trener, rodzina, wybory), 30 fikcyjnych rywali z rankingiem i historią.
Koniec: pas, emerytura lub kontuzja → podsumowanie.

## Etapy (po każdym: uruchomienie, zrzuty, poprawki, commit)
1. Jedna grywalna walka (styl + sterowanie) 2. Parter 3. Kariera 4. Fabuła 5. Dźwięk 6. Eksport .exe

## Kryteria akceptacji (testy w `tests/`)
1. brak błędów w konsoli, 60 FPS (`tests/perf.gd`)
2. automatyczna kariera do końca (`tests/career_auto.gd` + autopilot w prawdziwych scenach)
3. 1000 walk AI: lepszy wygrywa 65–85%, KO/poddania/decyzje regularnie (`tests/balance.gd`)
4. reakcja na przycisk ≤ 100 ms (`tests/latency.gd`)
5. zapis/wczytanie (`tests/saveload.gd`)
6. zrzuty: równe piksele, jedna paleta (`tools/check_shots.py`)
7. eksport `.exe` (Windows) i uruchomienie

## Sterowanie
| Akcja | Klawiatura | Pad |
|---|---|---|
| ruch | A / D | lewa gałka / krzyżak |
| prosty / sierp | J / K | X / Y |
| podbródkowy | U | — (Y + góra) |
| kopnięcie (niskie/korpus/głowa) | L (+S / — / +W) | B |
| blok | Spacja (trzymaj) | RB |
| unik | Shift | LB |
| klincz | I | RT |
| obalenie | O | LT |
| parter: przejście / ucieczka / wstanie / poddanie | W / S / Q / E | góra / dół / Back / A |
