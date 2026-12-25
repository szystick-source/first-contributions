class_name CData
extends RefCounted
## Stałe dane kariery: kategorie wagowe, szczeble, kluby, sponsorzy, drzewko umiejętności, rywale.
## Wszystkie nazwy, osoby i organizacje są fikcyjne.

const STATS := ["striking", "power", "kicks", "wrestling", "bjj", "cardio", "chin", "defense", "speed"]
const STAT_NAMES := {"striking": "Boks", "power": "Siła ciosu", "kicks": "Kopnięcia", "wrestling": "Zapasy",
	"bjj": "BJJ", "cardio": "Kondycja", "chin": "Szczęka", "defense": "Obrona", "speed": "Szybkość"}
const WEIGHTS := [["Kogucia", 61], ["Piórkowa", 66], ["Lekka", 70], ["Półśrednia", 77], ["Średnia", 84], ["Półciężka", 93], ["Ciężka", 120]]
const STYLES := ["boks", "zapasy", "bjj", "muay thai"]
const STYLE_NAMES := {"boks": "Boks", "zapasy": "Zapasy", "bjj": "BJJ", "muay thai": "Muay thai"}

# szczeble kariery
const TIERS := [
	{"name": "Amator", "org": "Liga Amatorska Wschód", "rounds": 3, "secs": 60, "purse": 0, "win": 150, "base": 35.0, "arena": 0},
	{"name": "Lokalne gale", "org": "Gala Nocna Arena", "rounds": 3, "secs": 75, "purse": 1200, "win": 1200, "base": 50.0, "arena": 1},
	{"name": "Duża organizacja", "org": "Liga Koloseum", "rounds": 3, "secs": 90, "purse": 8000, "win": 8000, "base": 63.0, "arena": 2},
	{"name": "Walka o pas", "org": "Liga Koloseum — PAS", "rounds": 5, "secs": 90, "purse": 40000, "win": 40000, "base": 76.0, "arena": 3},
]

const ACTIVITIES := {
	"t_boks": {"name": "Trening: boks", "en": 20, "stats": {"striking": 1.0, "power": 0.4, "speed": 0.3}, "branch": "stojka"},
	"t_kopn": {"name": "Trening: kopnięcia", "en": 20, "stats": {"kicks": 1.0, "power": 0.3, "defense": 0.2}, "branch": "stojka"},
	"t_zap": {"name": "Trening: zapasy", "en": 20, "stats": {"wrestling": 1.0, "cardio": 0.3}, "branch": "zapasy"},
	"t_bjj": {"name": "Trening: BJJ", "en": 20, "stats": {"bjj": 1.0, "wrestling": 0.2}, "branch": "bjj"},
	"t_kond": {"name": "Kondycja i siła", "en": 20, "stats": {"cardio": 1.0, "chin": 0.3, "speed": 0.3}, "branch": "ogolne"},
	"sparing": {"name": "Sparing", "en": 30, "stats": {"defense": 0.8, "striking": 0.4, "wrestling": 0.4, "chin": 0.3}, "branch": "ogolne"},
	"dieta": {"name": "Dieta i waga", "en": 10, "stats": {}, "branch": ""},
	"praca": {"name": "Praca (ochrona klubu)", "en": 25, "stats": {}, "branch": ""},
	"media": {"name": "Media i social", "en": 15, "stats": {}, "branch": ""},
	"rodzina": {"name": "Czas z rodziną", "en": 15, "stats": {}, "branch": ""},
	"odpoczynek": {"name": "Odpoczynek", "en": 15, "stats": {}, "branch": ""},
}

const CLUBS := [
	{"id": "garaz", "name": "Garaż u Mietka", "coach": "Zbigniew \"Zbych\" Kos", "fee": 0, "mult": {}, "base": 1.0, "req_pop": 0, "req_tier": 0},
	{"id": "turkus", "name": "Klub Turkus", "coach": "Ewa Lis", "fee": 150, "mult": {"striking": 1.35, "kicks": 1.35, "speed": 1.2}, "base": 1.05, "req_pop": 10, "req_tier": 0},
	{"id": "kuznia", "name": "Zapaśnicza Kuźnia", "coach": "Roman Grad", "fee": 150, "mult": {"wrestling": 1.4, "cardio": 1.2}, "base": 1.05, "req_pop": 10, "req_tier": 0},
	{"id": "zuraw", "name": "Akademia Żuraw BJJ", "coach": "Tomasz Żuraw", "fee": 180, "mult": {"bjj": 1.45, "wrestling": 1.15}, "base": 1.05, "req_pop": 15, "req_tier": 1},
	{"id": "neon", "name": "Neon Fight Team", "coach": "Igor Wrzos", "fee": 450, "mult": {"striking": 1.25, "kicks": 1.25, "wrestling": 1.25, "bjj": 1.25, "cardio": 1.25}, "base": 1.25, "req_pop": 40, "req_tier": 2},
]

const SPONSORS := [
	{"id": "wulkan", "name": "Napoje Wulkan", "pay": 120, "pop": 12},
	{"id": "atlas", "name": "Siłownia Atlas", "pay": 250, "pop": 28},
	{"id": "odziez", "name": "Odzież Nocny Kot", "pay": 600, "pop": 48},
	{"id": "grom", "name": "Suplementy Grom", "pay": 1300, "pop": 70},
]

# drzewko umiejętności: id -> {name, desc, cost, req, bonus}
const PERKS := {
	"rece": {"name": "Szybkie ręce", "desc": "+5 szybkość, +3 boks", "cost": 2, "req": "", "bonus": {"speed": 5, "striking": 3}},
	"kontra": {"name": "Kontrataker", "desc": "+6 obrona, +3 boks", "cost": 3, "req": "rece", "bonus": {"defense": 6, "striking": 3}},
	"bomba": {"name": "Nokautujący cios", "desc": "+7 siła ciosu", "cost": 4, "req": "kontra", "bonus": {"power": 7}},
	"piszczele": {"name": "Twarde piszczele", "desc": "+5 kopnięcia, +3 szczęka", "cost": 2, "req": "", "bonus": {"kicks": 5, "chin": 3}},
	"watroba": {"name": "Kopnięcie na wątrobę", "desc": "+7 kopnięcia", "cost": 3, "req": "piszczele", "bonus": {"kicks": 7}},
	"lancuch": {"name": "Łańcuch obaleń", "desc": "+6 zapasy", "cost": 2, "req": "", "bonus": {"wrestling": 6}},
	"kontrola": {"name": "Kontrola z góry", "desc": "+5 zapasy, +3 kondycja", "cost": 3, "req": "lancuch", "bonus": {"wrestling": 5, "cardio": 3}},
	"gardy": {"name": "Gra z gardy", "desc": "+6 BJJ", "cost": 2, "req": "", "bonus": {"bjj": 6}},
	"duszenia": {"name": "Mistrz duszeń", "desc": "+8 BJJ", "cost": 4, "req": "gardy", "bonus": {"bjj": 8}},
	"szczeka": {"name": "Żelazna szczęka", "desc": "+8 szczęka", "cost": 3, "req": "", "bonus": {"chin": 8}},
	"pluca": {"name": "Płuca jak miech", "desc": "+7 kondycja", "cost": 3, "req": "", "bonus": {"cardio": 7}},
	"zimna": {"name": "Zimna krew", "desc": "+4 obrona, psychika nie spada poniżej 30", "cost": 3, "req": "szczeka", "bonus": {"defense": 4}},
}

const FIRST := ["Adam", "Bartosz", "Cezary", "Dawid", "Emil", "Filip", "Grzegorz", "Hubert", "Igor", "Jakub", "Kamil", "Leon",
	"Maciej", "Norbert", "Oskar", "Patryk", "Radosław", "Sebastian", "Tymon", "Wiktor", "Zenon", "Krystian", "Olaf", "Mirosław",
	"Arkadiusz", "Dominik", "Ksawery", "Marcel", "Witold", "Józef"]
const LAST := ["Zawada", "Kmita", "Rogal", "Wierzba", "Sokół", "Dąbek", "Grzmot", "Pająk", "Szczęsny", "Żbik", "Kowal", "Moczar",
	"Bystroń", "Czajka", "Gajda", "Hołub", "Jastrząb", "Kłos", "Lipa", "Mróz", "Nowina", "Orzeł", "Piątek", "Rudnik",
	"Sitko", "Tarnas", "Ulma", "Wilk", "Zięba", "Bór"]
const NICKS := ["Młot", "Cichy", "Byk", "Żyleta", "Tytan", "Wilk", "Pyton", "Grom", "Doktor", "Lis", "Taran", "Kowboj",
	"Stal", "Mnich", "Huragan", "Szakal", "Szeryf", "Kat", "Bizon", "Ogień", "Kamień", "Wąż", "Brzytwa", "Niedźwiedź",
	"Komandos", "Kret", "Sęp", "Smok", "Dzik", "Zimny"]
