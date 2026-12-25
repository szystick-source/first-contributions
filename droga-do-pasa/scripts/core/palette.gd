class_name Pal
extends RefCounted
## Jedyna paleta gry: 32 kolory. Granaty i czernie + neonowy róż, bursztyn, turkus.

const HEX := [
	"07060d", "0e0d1a", "151530", "1d1f45", "26305c", "334373", "44598c", "5c74a6",
	"8399bf", "b4c3dc", "e8eef5", "3a1030", "7a1a5a", "d4207f", "ff5fb4", "4a2a10",
	"8a4e1c", "d98a1e", "ffc23d", "fff0a8", "0b3a3d", "0f6e6e", "12b5a8", "5ff0dc",
	"3b1f1a", "6e3b2a", "a8644a", "d4946e", "f0c4a0", "5a0e14", "a8202a", "e8584a",
]
const BLACK := 0
const INK := 1
const NAVY0 := 2
const NAVY1 := 3
const NAVY2 := 4
const NAVY3 := 5
const BLUE := 6
const BLUE_L := 7
const GREY := 8
const GREY_L := 9
const WHITE := 10
const PINK_D := 11
const PINK_M := 12
const PINK := 13
const PINK_L := 14
const BROWN_D := 15
const BROWN := 16
const AMBER := 17
const AMBER_L := 18
const CREAM := 19
const TEAL_D := 20
const TEAL_M := 21
const TEAL := 22
const TEAL_L := 23
const SKIN0 := 24
const SKIN1 := 25
const SKIN2 := 26
const SKIN3 := 27
const SKIN4 := 28
const BLOOD_D := 29
const RED := 30
const RED_L := 31

static func c(i: int) -> Color:
	return Color.html("#" + HEX[i])

static func colors() -> PackedColorArray:
	var a := PackedColorArray()
	for h in HEX:
		a.append(Color.html("#" + h))
	return a
