# Droga do pasa

Kariera zawodnika MMA w stylizowanym pixel arcie (Godot 4.3, GDScript, po polsku, Windows).
Scena 3D renderowana w 480×270, skalowana całkowicie (×3 w oknie 1440×810), jedna paleta 32 kolorów z ditheringiem.

## Uruchomienie
- Windows: `build/DrogaDoPasa.exe` (powstaje z eksportu, patrz niżej).
- Edytor: otwórz folder w Godot 4.3 i uruchom (F5).

## Sterowanie
| | Klawiatura | Pad |
|---|---|---|
| ruch | A / D | gałka / krzyżak |
| prosty (+W: prosty tylną) | J | X |
| sierpowy (+W: podbródkowy) | K | Y |
| kopnięcie (+S niskie, +W na głowę) | L | B |
| blok / unik | Spacja / Shift | RB / LB |
| klincz / obalenie | I / O | RT / LT |
| parter: przejście / ucieczka / wstanie / poddanie | W / S / Q / E | góra / dół / Back / A |
| poddanie (pojedynek) | J i K na zmianę | X i Y na zmianę |
| pauza | Esc | Start |
| licznik FPS | F3 | — |

## Testy (z linii poleceń)
```
godot --headless -s tests/balance.gd -- --n=1000         # 1000 walk AI: balans i rozkład zakończeń
godot --headless -s tests/career_auto.gd -- --n=10       # pełne kariery + zapis/odczyt co 25 tygodni
godot -- --scene=autocareer --speed=20                   # cała kariera przez prawdziwe sceny (autopilot)
godot -- --scene=latency                                 # opóźnienie klawisz -> klatka z nową pozą
godot -- --scene=perf --n=1200                           # czasy klatek w walce na gali
godot -- --scene=fight --auto --shot=out.png --frames=300  # zrzut ekranu (+ out_win.png: zrzut okna)
python3 tools/check_shots.py out.png out_win.png         # paleta i równe piksele
```

## Eksport Windows
```
godot --headless --export-release "Windows Desktop" build/DrogaDoPasa.exe
```

Źródła i licencje: `CREDITS.md`. Plan i architektura: `PLAN.md`.
