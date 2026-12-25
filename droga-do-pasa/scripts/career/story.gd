class_name Story
extends RefCounted
## Fabuła: wydarzenia z wyborami. Postaci fikcyjne: trener Zbigniew "Zbych" Kos, siostra Ola, mama Halina,
## główny rywal Damian "Kruk" Wolski.

const EVENTS := {
	"zbych_start": {"title": "Garaż u Mietka",
		"text": "Zbych Kos, stary trener w znoszonym dresie, rzuca Ci rękawice.\n„Talent widzę. Ale talent bez roboty to nic. Jak chcesz to robić?”",
		"choices": [
			{"text": "Na serio. Codziennie, do upadłego.", "fx": {"form": 10, "loyalty": 10}, "res": "Zbych kiwa głową. „To jutro o szóstej.”"},
			{"text": "Chcę szybko walczyć i zarabiać.", "fx": {"money": 300, "loyalty": -5, "fight_sooner": true}, "res": "„Pośpiech jest dobry przy łapaniu much” — mruczy Zbych, ale załatwia walkę."},
		]},
	"kruk_intro": {"title": "Kruk",
		"text": "Na gali komentuje Damian \"Kruk\" Wolski — mistrz Ligi Koloseum. Po Twojej walce rzuca do mikrofonu:\n„Ładnie się bawicie w piaskownicy.”",
		"choices": [
			{"text": "„Zapamiętaj moją twarz. Kiedyś zabiorę ci pas.”", "fx": {"pop": 6, "rivalry": 20, "psyche": 4}, "res": "Sala szaleje. Klip krąży po sieci."},
			{"text": "Zignoruj go i zejdź z klatki.", "fx": {"psyche": 6, "loyalty": 5}, "res": "Zbych: „Dobrze. Gadać to on umie. Ty masz bić.”"},
		]},
	"ola_kasa": {"title": "Siostra",
		"text": "Dzwoni Ola. Potrzebuje 1500 zł na kurs, bez którego nie zda egzaminu. Mama nie da rady.",
		"choices": [
			{"text": "Wyślij pieniądze.", "fx": {"money": -1500, "family": 20, "psyche": 6}, "res": "„Jesteś najlepszym bratem na świecie.”"},
			{"text": "Nie mogę, sam ledwo wiążę koniec z końcem.", "fx": {"family": -20, "psyche": -6}, "res": "Ola się rozłącza. Długo nie odpisuje."},
		]},
	"ustawka": {"title": "Propozycja",
		"text": "Po treningu podchodzi facet w skórzanej kurtce. „Następną walkę przegrasz. 6000 zł do ręki. Nikt się nie dowie.”",
		"choices": [
			{"text": "Odmów i powiedz Zbychowi.", "fx": {"psyche": 8, "loyalty": 10, "flag": "uczciwy"}, "res": "Zbych zgłasza sprawę organizatorom. Szacunek w szatni rośnie."},
			{"text": "Weź pieniądze.", "fx": {"psyche": -15, "flag": "ustawka_now", "flag2": "ustawka"}, "res": "Koperta pali w kieszeni. Jeśli przegrasz następną walkę — dostaniesz 6000 zł."},
		]},
	"skandal": {"title": "Afera",
		"text": "Dziennikarz śledczy ujawnia nagranie z ustawionych walk. Twoja twarz jest na zdjęciach.",
		"choices": [
			{"text": "Przyznaj się i przeproś.", "fx": {"pop": -20, "psyche": -10, "ban": 6, "loyalty": 5}, "res": "6 tygodni zawieszenia. Część fanów docenia szczerość."},
			{"text": "Idź w zaparte.", "fx": {"pop": -35, "psyche": -5, "ban": 10}, "res": "Nikt nie wierzy. 10 tygodni zawieszenia."},
		]},
	"neon_oferta": {"title": "Neon Fight Team",
		"text": "Igor Wrzos z Neon Fight Team: „Nasza sala, nasi sparingpartnerzy, nasza dietetyczka. Garaż to przeszłość. Wchodzisz?”",
		"choices": [
			{"text": "Wchodzę. Czas na wyższy poziom.", "fx": {"club": "neon", "loyalty": -30, "flag": "left_zbych"}, "res": "Zbych nie odbiera telefonu przez tydzień."},
			{"text": "Zostaję ze Zbychem.", "fx": {"loyalty": 25, "psyche": 8, "flag": "wierny"}, "res": "Zbych udaje, że ma coś w oku. „Głupi jesteś… dzięki.”"},
		]},
	"kruk_face": {"title": "Konferencja prasowa",
		"text": "Liga Koloseum. Kruk staje z Tobą twarzą w twarz: „Pamiętam cię. Dzieciak z garażu. Zostań tam, gdzie twoje miejsce.”",
		"choices": [
			{"text": "Popchnij go. Niech kamery mają show.", "fx": {"pop": 10, "rivalry": 25, "money": -1000}, "res": "Kara 1000 zł od ligi, ale bilety na galę wyprzedane."},
			{"text": "„Do zobaczenia w klatce.”", "fx": {"psyche": 8, "pop": 4}, "res": "Spokój robi wrażenie. Kruk traci pewność siebie."},
		]},
	"zbych_chory": {"title": "Szpital",
		"text": "Zbych trafia do szpitala z sercem. Przed Tobą ważny obóz przygotowawczy.",
		"choices": [
			{"text": "Jadę do niego. Trening poczeka.", "fx": {"loyalty": 20, "form": -8, "psyche": 10, "family": 5}, "res": "„Wracaj do roboty, łobuzie” — szepcze, ale uśmiecha się."},
			{"text": "Wyślę kwiaty. Muszę trenować.", "fx": {"form": 8, "loyalty": -15, "psyche": -5}, "res": "Obóz idzie świetnie. W głowie jednak siedzi szpital."},
		]},
	"mama_po_ko": {"title": "Mama",
		"text": "Mama Halina widziała nokaut w telewizji. Płacze do słuchawki: „Synku, rzuć to. Proszę.”",
		"choices": [
			{"text": "„Mamo, nie mogę teraz odpuścić.”", "fx": {"family": -10, "psyche": 4}, "res": "Cisza w słuchawce. „Uważaj na siebie.”"},
			{"text": "Obiecaj, że będziesz ostrożniejszy.", "fx": {"family": 12, "psyche": 6, "health": 3}, "res": "Więcej odpoczynku, mniej ostrych sparingów."},
			{"text": "Zakończ karierę.", "fx": {"retire": true}, "res": "Zdejmujesz rękawice na dobre."},
		]},
	"emerytura": {"title": "Ciało mówi dość",
		"text": "Cztery porażki z rzędu. Kolana bolą rano, ciosy dochodzą wolniej. Zbych pyta cicho: „Może czas?”",
		"choices": [
			{"text": "Jeszcze jedna próba.", "fx": {"psyche": -5}, "res": "„Dobra. Ale ostatnia.”"},
			{"text": "Kończę karierę.", "fx": {"retire": true}, "res": "Wiesz, że to dobra decyzja."},
		]},
	"rocznica": {"title": "Rodzina",
		"text": "Urodziny Oli. Wszyscy czekają na Ciebie przy stole, a Ty masz zaplanowany ciężki sparing.",
		"choices": [
			{"text": "Jadę na urodziny.", "fx": {"family": 15, "psyche": 8, "form": -3}, "res": "Ola rzuca Ci się na szyję."},
			{"text": "Sparing ważniejszy.", "fx": {"form": 6, "family": -15}, "res": "Dostajesz zdjęcie tortu z dopiskiem „szkoda”."},
		]},
}


static func check(c: Career) -> void:
	var d := c.d
	if d.pending != "" or d.ending != "":
		return
	var f: Dictionary = d.flags
	var w: int = d.week
	if d.record[0] >= 1 and not f.has("ev_kruk_intro"):
		_trigger(c, "kruk_intro")
	elif w >= 8 and not f.has("ev_ola_kasa"):
		_trigger(c, "ola_kasa")
	elif d.tier >= 1 and d.tier_wins >= 1 and not f.has("ev_ustawka") and not d.fight.has("title"):
		_trigger(c, "ustawka")
	elif f.has("ustawka") and not f.has("ev_skandal") and w >= int(f.get("ustawka_week", 0)) + 6:
		_trigger(c, "skandal")
	elif d.tier >= 2 and not f.has("ev_kruk_face"):
		_trigger(c, "kruk_face")
	elif d.tier >= 2 and d.pop >= 25 and not f.has("ev_neon_oferta") and d.club == "garaz":
		_trigger(c, "neon_oferta")
	elif d.tier >= 2 and d.tier_wins >= 1 and not f.has("ev_zbych_chory") and not f.has("left_zbych"):
		_trigger(c, "zbych_chory")
	elif w >= 30 and not f.has("ev_rocznica"):
		_trigger(c, "rocznica")
	elif f.has("retire_offer") and not f.has("ev_emerytura"):
		_trigger(c, "emerytura")


static func after_fight(c: Career, won: bool, r: Dictionary) -> void:
	if not won and r.method in ["KO", "TKO"] and not c.d.flags.has("ev_mama_po_ko"):
		_trigger(c, "mama_po_ko")


static func _trigger(c: Career, id: String) -> void:
	c.d.pending = id
	c.d.flags["ev_" + id] = true


static func current(c: Career) -> Dictionary:
	return EVENTS.get(c.d.pending, {})


static func choose(c: Career, idx: int) -> String:
	var ev := current(c)
	if ev.is_empty():
		return ""
	var ch: Dictionary = ev.choices[clampi(idx, 0, ev.choices.size() - 1)]
	var d := c.d
	var fx: Dictionary = ch.fx
	for k in fx:
		var v = fx[k]
		match k:
			"money":
				d.money += int(v)
			"form", "psyche", "pop", "family", "loyalty", "rivalry", "health":
				d[k] = clampf(float(d[k]) + float(v), 0.0, 100.0)
			"flag", "flag2":
				d.flags[v] = true
				if v == "ustawka":
					d.flags["ustawka_week"] = d.week
			"club":
				d.club = v
			"ban":
				d.weeks_banned = int(v)
				d.fight = {}
				d.offers = []
			"retire":
				d.ending = "emerytura"
			"fight_sooner":
				for o in d.offers:
					o.weeks = 2
	c.news(ev.title + ": " + ch.res)
	d.pending = ""
	return ch.res
