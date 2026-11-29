# Settings spec of Definitely Not Dev Mode 2.0 (JB Framework). ONE source for:
#   Source/DNDM/Settings/DNDMSettingsTable.g.cs   (sections, settings, presets, compat entries, pages)
#   Common/Languages/English/Keyed/DNDM_Settings.xml and Common/Languages/German/Keyed/DNDM_Settings.xml
# Run: python3 -I tools/settings/gen.py   (tools/check/static_check.py checks that the outputs are current)
#
# Row kinds: B bool | I int | F float | P percent (0..1 field) | L log-scale float | LI log-scale, int field
#            IF whole-number slider, float field | BI bool, int field (0/1) | E:<EnumType> enum dropdown
# Keys: "dndm." + camelCase of the 1.x Scribe name (the legacy field), so a 1.x settings file migrates by itself.
# Flags: global (same in every game), nerd (technical), restart, step=<s>, hard=<min>,<max>, key=<explicit key> (new settings)
# Every text: English label, one-sentence English description, German label, German description.

SECTIONS = []   # dicts: id, cls, en, en_desc, de, de_desc, icon, order, only (packageId), only_name
ROWS = []
GROUPS = {}     # English group name -> German
PRESETS = []
COMPAT = []
PAGES = []
_cur = {"sec": None, "cls": None, "grp": None}


def section(id, cls, en, en_desc, de, de_desc, icon, only=None, only_name=None, off=False, legacy=None, group=None):
    SECTIONS.append(dict(id=id, cls=cls, en=en, en_desc=en_desc, de=de, de_desc=de_desc, icon=icon, only=only,
                         only_name=only_name, off=off, legacy=legacy, group=group))
    _cur["sec"], _cur["cls"], _cur["grp"] = id, cls, None


def core(cls="DNDMSettings"):
    _cur["sec"], _cur["cls"], _cur["grp"] = "core", cls, None


def owner(cls):
    _cur["cls"] = cls


def group(en, de):
    if en in GROUPS and GROUPS[en] != de:
        raise SystemExit("group %r has two German names: %r / %r" % (en, GROUPS[en], de))
    GROUPS[en] = de
    _cur["grp"] = en


def row(kind, field, legacy, rng, en, en_desc, de, de_desc, *flags):
    ROWS.append(dict(kind=kind, field=field, legacy=legacy, rng=rng, en=en, en_desc=en_desc, de=de, de_desc=de_desc,
                     flags=list(flags), sec=_cur["sec"], cls=_cur["cls"], grp=_cur["grp"]))


def b(field, legacy, en, en_desc, de, de_desc, *flags):
    row("B", field, legacy, None, en, en_desc, de, de_desc, *flags)


def nrow(kind, field, key, rng, en, en_desc, de, de_desc, *flags):
    """A setting new in 2.x (no 1.x Scribe name): explicit key "dndm.<area><Name>"."""
    row(kind, field, None, rng, en, en_desc, de, de_desc, "key=" + key, *flags)


def nb(field, key, en, en_desc, de, de_desc, *flags):
    row("B", field, None, None, en, en_desc, de, de_desc, "key=" + key, *flags)


# Section groups of the settings window (JB Framework 1.1 KitSection.InGroup): id -> (order, English, German).
# Sections without group= get theirs from GROUP_OF at the end of this file.
SECTION_GROUPS = {
    "rules": (10, "Rules without buildings", "Regeln ohne Gebäude"),
    "devil": (20, "Devil's buildings", "Teufels-Gebäude"),
    "devildlc": (30, "Devil's: DLC areas", "Teufelskram der DLCs"),
    "devilmods": (40, "Devil's: other mods", "Teufelskram für andere Mods"),
    "angel": (50, "Angel's buildings (harder)", "Engels-Gebäude (schwerer)"),
    "angeldlc": (60, "Angel's: DLC areas", "Engelskram der DLCs"),
    "angelmods": (70, "Angel's: other mods", "Engelskram für andere Mods"),
}


R = ("I", "II", "III")

# =====================================================================================================================
# General (core)
# =====================================================================================================================
core()
group("Tier strength", "Stufenstärke")
for i in range(3):
    row("L", "tierFactor[%d]" % i, "tierFactor%d" % (i + 1), (1, 1000),
        "Mk. %s factor" % R[i],
        "Most buildings that come in three strengths multiply their vanilla numbers by this factor at Mk. %s. Reactors and the Genes & Mechs, Gravship and The Unknown areas keep their own numbers (set on their area pages)." % R[i],
        "Faktor Mk. %s" % R[i],
        "Die meisten Gebäude, die es in drei Stärken gibt, multiplizieren ihre Vanilla-Werte bei Mk. %s mit diesem Faktor. Reaktoren und die Bereiche Gene & Mechs, Gravschiff und Das Unbekannte haben eigene Werte (auf ihren Bereichsseiten)." % R[i],
        "hard=0.1,100000")
group("Angel's tier strength", "Engels-Stufenstärke")
for i in range(3):
    row("L", "angelTierFactor[%d]" % i, None, (1, 100),
        "Angel's Mk. %s factor" % R[i],
        "How much harder an Angel's building of Mk. %s makes things where its family says \"x Angel's factor\" (raid points, rates, chances); each area page can change the details." % R[i],
        "Engels-Faktor Mk. %s" % R[i],
        "Wie viel schwerer ein Engels-Gebäude Mk. %s die Dinge macht, wo seine Familie „x Engels-Faktor“ sagt (Raid-Punkte, Raten, Chancen); die Bereichsseiten können die Einzelheiten ändern." % R[i],
        "key=dndm.angelTierFactor%d" % (i + 1), "hard=1,1000")
group("Architect menu", "Architektenmenü")
b("useDevilsTab", "useDevilsTab", "Own architect tab \"Devil's\"",
  "All Devil's things sit in one tab, one entry per family; off puts them back into the vanilla tabs they came from.",
  "Eigener Architekt-Reiter „Teufelskram“",
  "Alles Teufels-Zeug steht in einem Reiter, ein Eintrag pro Familie; aus stellt es zurück in die Vanilla-Reiter, aus denen es kam.",
  "global")
b("alsoInVanillaTabs", "alsoInVanillaTabs", "Also list them in the vanilla tabs",
  "Shows the same entries a second time in Structure, Furniture, Power and the other vanilla tabs (clutter on request).",
  "Zusätzlich in den Vanilla-Reitern zeigen",
  "Zeigt dieselben Einträge ein zweites Mal unter Struktur, Möbel, Strom und den übrigen Vanilla-Reitern (Unordnung auf Wunsch).",
  "global")
group("Switched-off areas", "Ausgeschaltete Bereiche")
b("offStopsStanding", None, "Switched-off areas also stop what already stands",
  "Off (default): switching an area or family off only hides it from the architect menu and what stands keeps working; on: it also stops working until you switch it on again (power plants give 0 W, lights go dark, heaters and thermostats pause). Doors, walls, storage and batteries never stop.",
  "Ausgeschaltete Bereiche stoppen auch, was schon steht",
  "Aus (Standard): Ein ausgeschalteter Bereich oder eine Familie verschwindet nur aus dem Architektenmenü und Gebautes arbeitet weiter; an: Es hört auch auf zu arbeiten, bis du es wieder einschaltest (Kraftwerke liefern 0 W, Lichter gehen aus, Heizer und Thermostate pausieren). Türen, Wände, Lager und Batterien stoppen nie.",
  "key=dndm.offStopsStanding")
group("Wealth and texts", "Wohlstand und Texte")
owner("WealthModule")
b("countDndmThings", "Wealth_countDndmThings", "Devil's things count for wealth and raid points",
  "Off (default): everything of this mod has a market value of 0, so it never makes raids bigger; on: it is priced like anything else.",
  "Teufels-Zeug zählt für Wohlstand und Raid-Punkte",
  "Aus (Standard): Alles aus dieser Mod hat einen Marktwert von 0 und macht Raids nie größer; an: Es wird bepreist wie alles andere.")
owner("DNDMSettings")
b("showFlavor", "showFlavor", "Jokes in descriptions and messages",
  "Off gives plain, joke-free texts in the power descriptions and the short-circuit message.",
  "Witze in Beschreibungen und Meldungen",
  "Aus liefert schlichte Texte ohne Witze in den Strom-Beschreibungen und der Kurzschluss-Meldung.",
  "global")

# =====================================================================================================================
section("light", "LightModule", "Light",
        "Torches, lamps, floodlight and sun lamps without power or fuel, brighter than vanilla.",
        "Licht", "Fackeln, Lampen, Flutlicht und Sonnenlampen ohne Strom und Brennstoff, heller als Vanilla.",
        "Things/DNDM/Light/DevilStandingLamp", legacy="Light_enabled")
group("Light", "Licht")
row("F", "radiusFactor", "Light_radiusFactor", (0.25, 4), "Light radius factor",
    "Multiplies the vanilla glow radius of every lamp and the Mk. I sun lamp; the game cannot light more than 40 cells.",
    "Lichtradius-Faktor", "Multipliziert den Vanilla-Leuchtradius jeder Lampe und der Sonnenlampe Mk. I; mehr als 40 Felder kann das Spiel nicht.")
row("F", "brightness", "Light_brightness", (0.25, 4), "Brightness factor",
    "Multiplies the light intensity (also of picked colours), which lights more cells at the outer edge of the radius.",
    "Helligkeits-Faktor", "Multipliziert die Lichtstärke (auch gewählter Farben) und beleuchtet so mehr Felder am Rand des Radius.")
row("F", "sunMk2Radius", "Light_sunMk2Radius", (5, 38), "Sun lamp Mk. II: fully lit radius",
    "Cells around the Mk. II sun lamp that count as fully lit for plants; a weaker glow reaches further.",
    "Sonnenlampe Mk. II: voll beleuchteter Radius", "Felder um die Sonnenlampe Mk. II, die für Pflanzen als voll beleuchtet gelten; ein schwächerer Schein reicht weiter.", "step=1")
group("Heat", "Wärme")
b("heat", "Light_heat", "Torches and sun lamps give off heat",
  "Like vanilla torches they only warm rooms that are colder than 23 °C; the other lamps never heat.",
  "Fackeln und Sonnenlampen geben Wärme ab", "Wie Vanilla-Fackeln wärmen sie nur Räume unter 23 °C; die übrigen Lampen heizen nie.")
row("F", "heatFactor", "Light_heatFactor", (0, 10), "Heat factor",
    "Multiplies the heat of torches and sun lamps (0 = no heat at all).",
    "Wärme-Faktor", "Multipliziert die Wärme von Fackeln und Sonnenlampen (0 = gar keine).")
group("Colour and schedule", "Farbe und Zeitplan")
b("colorPicker", "Light_colorPicker", "Lamps can change colour",
  "Standing lamp, wall lamp, floodlight and both sun lamps get the colour picker; torches keep their flame colour.",
  "Lampen können die Farbe wechseln", "Stehlampe, Wandlampe, Flutlicht und beide Sonnenlampen bekommen die Farbwahl; Fackeln behalten ihre Flammenfarbe.")
b("colorPickerNoResearch", "Light_colorPickerNoResearch", "Colour picker without research",
  "Vanilla locks the colour picker behind the Coloured Lights research; this skips that.",
  "Farbwahl ohne Forschung", "Vanilla sperrt die Farbwahl hinter der Forschung „Farbige Lichter“; das hier überspringt sie.")
b("sunSchedule", "Light_sunSchedule", "Sun lamps switch off at night",
  "Vanilla sun lamps sleep outside the plant growing hours to save power; these have no power bill, so by default they never sleep.",
  "Sonnenlampen schalten nachts ab", "Vanilla-Sonnenlampen schlafen außerhalb der Wachstumszeit, um Strom zu sparen; diese hier zahlen keinen Strom und schlafen standardmäßig nie.")

# =====================================================================================================================
section("floors", "FloorsModule", "Floors",
        "Mud, Plasteel Tile, Reality-Breaking, Healing, Fertile, Light and Prison floors.",
        "Böden", "Schlamm, Plastahlfliese, Realitätsbruch-, Heil-, Frucht-, Licht- und Gefängnisboden.",
        "Things/DNDM/Floors/HealFloor_MkII_MenuIcon", legacy="Floors_enabled")
group("Strength", "Stärke")
b("followGlobalTiers", "Floors_followGlobalTiers", "Use the general tier factors",
  "Mud, healing, fertility and plasteel beauty follow the Mk. factors of the General page; off uses the three floor factors below.",
  "Allgemeine Stufenfaktoren verwenden", "Schlamm, Heilung, Fruchtbarkeit und Plastahl-Schönheit folgen den Mk.-Faktoren der Seite Allgemein; aus nimmt die drei Boden-Faktoren unten.")
for i in range(3):
    row("L", "ownTier[%d]" % i, "Floors_ownTier%d" % (i + 1), (1, 1000), "Floor factor Mk. %s" % R[i],
        "Own factor for Mk. %s floors, used only while \"Use the general tier factors\" is off." % R[i],
        "Boden-Faktor Mk. %s" % R[i], "Eigener Faktor für Böden Mk. %s, nur benutzt, solange „Allgemeine Stufenfaktoren verwenden“ aus ist." % R[i],
        "requires=dndm.floorsFollowGlobalTiers:off", "hard=0.1,100000")
group("Mud Floor", "Schlammboden")
b("mudAffectsEveryone", "Floors_mudAffectsEveryone", "Mud slows everyone, not just enemies",
  "Off (default): only pawns hostile to you bog down; on: the classic mud where everybody suffers.",
  "Schlamm bremst alle, nicht nur Feinde", "Aus (Standard): Nur Feinde bleiben stecken; an: der klassische Schlamm, unter dem alle leiden.")
group("Plasteel Tile", "Plastahlfliese")
for i in range(3):
    row("F", "plasteelSpeed[%d]" % i, "Floors_plasteelSpeed%d" % (i + 1), (1, 100), "Speed Mk. %s" % R[i],
        "Everyone walks this many times faster on Plasteel Tile Mk. %s." % R[i],
        "Tempo Mk. %s" % R[i], "Alle laufen auf der Plastahlfliese Mk. %s so viel schneller." % R[i], "step=0.5")
row("F", "plasteelBeautyBase", "Floors_plasteelBeautyBase", (0, 30), "Beauty per tier unit",
    "Beauty of the tile = this value times the tier factor (default 3 gives 9 / 30 / 300).",
    "Schönheit je Stufeneinheit", "Schönheit der Fliese = dieser Wert mal Stufenfaktor (Standard 3 ergibt 9 / 30 / 300).", "step=0.5")
row("F", "plasteelCleanBase", "Floors_plasteelCleanBase", (0, 5), "Cleanliness per tier unit",
    "Cleanliness of the tile = this value times the tier factor (default 0.5 gives 1.5 / 5 / 50).",
    "Sauberkeit je Stufeneinheit", "Sauberkeit der Fliese = dieser Wert mal Stufenfaktor (Standard 0,5 ergibt 1,5 / 5 / 50).", "step=0.05")
group("Reality-Breaking Floor", "Realitätsbruch-Boden")
row("F", "realitySpeed", "Floors_realitySpeed", (1, 100), "Speed",
    "Everyone walks this many times faster on the Reality-Breaking Floor.",
    "Tempo", "Alle laufen auf dem Realitätsbruch-Boden so viel schneller.", "step=0.5")
row("F", "realityBeauty", "Floors_realityBeauty", (0, 5000), "Beauty",
    "Beauty of every Reality-Breaking Floor tile.", "Schönheit", "Schönheit jedes Felds Realitätsbruch-Boden.", "step=10")
row("F", "realityClean", "Floors_realityClean", (0, 1000), "Cleanliness",
    "Cleanliness of every Reality-Breaking Floor tile.", "Sauberkeit", "Sauberkeit jedes Felds Realitätsbruch-Boden.", "step=5")
group("Healing Floor", "Heilboden")
row("F", "healBase", "Floors_healBase", (0.05, 5), "Healing per tier unit (HP)",
    "Hit points restored per injury and pulse = this value times the tier factor (default 0.25 gives 0.75 / 2.5 / 25).",
    "Heilung je Stufeneinheit (TP)", "Wiederhergestellte Trefferpunkte je Verletzung und Impuls = dieser Wert mal Stufenfaktor (Standard 0,25 ergibt 0,75 / 2,5 / 25).", "step=0.05")
row("I", "healInterval", "Floors_healInterval", (15, 600), "Pulse interval (ticks)",
    "How often the floor heals, in ticks (60 ticks = 1 second).",
    "Impuls-Intervall (Ticks)", "Wie oft der Boden heilt, in Ticks (60 Ticks = 1 Sekunde).", "step=5", "nerd")
b("healScars", "Floors_healScars", "Also heal permanent scars",
  "The Healing Floor also removes scars and other permanent wounds.",
  "Auch dauerhafte Narben heilen", "Der Heilboden entfernt auch Narben und andere bleibende Verletzungen.")
b("healIllness", "Floors_healIllness", "Also fight illnesses",
  "Lowers the severity of acute illnesses (flu, plague, malaria and friends); chronic conditions are left alone. Blood loss is stopped either way: the floor is not that heartless.",
  "Auch Krankheiten bekämpfen", "Senkt die Schwere akuter Krankheiten (Grippe, Pest, Malaria und Verwandte); Chronisches bleibt unangetastet. Blutverlust stillt der Boden so oder so: so herzlos ist er nicht.")
nb("healParasites", "dndm.floorsHealParasites", "Also evict parasites",
   "Gut worms, muscle parasites and their modded cousins leave the pawn now and then while it stands on the floor (needs 'Also fight illnesses').",
   "Auch Parasiten vertreiben", "Darmwürmer, Muskelparasiten und ihre Mod-Verwandten verlassen die Person hin und wieder, solange sie auf dem Boden steht (braucht 'Auch Krankheiten bekämpfen').")
nb("healModded", "dndm.floorsHealModded", "Also fight modded conditions",
   "Acute and temporary conditions from other mods (More Injuries and friends) are treated like vanilla illnesses. Anesthesia, addictions, implants and life support are never touched.",
   "Auch Mod-Leiden bekämpfen", "Akute und vorübergehende Leiden aus anderen Mods (More Injuries und Co.) werden wie Vanilla-Krankheiten behandelt. Narkose, Süchte, Implantate und Lebenserhaltung bleiben unangetastet.")
b("healAllFactions", "Floors_healAllFactions", "Heal everyone, enemies included",
  "Off (default): only your colonists, prisoners, slaves, animals and friendly guests heal; on: everybody standing on it.",
  "Alle heilen, auch Feinde", "Aus (Standard): Nur deine Kolonist:innen, Gefangene, Sklav:innen, Tiere und freundliche Gäste heilen; an: alle, die darauf stehen.")
group("Fertile Floor", "Fruchtboden")
row("F", "fertilityBase", "Floors_fertilityBase", (0.1, 5), "Fertility per tier unit",
    "Fertility = this value times the tier factor (default 1 gives 300 % / 1000 % / 10000 %).",
    "Fruchtbarkeit je Stufeneinheit", "Fruchtbarkeit = dieser Wert mal Stufenfaktor (Standard 1 ergibt 300 % / 1000 % / 10000 %).", "step=0.1")
group("Prison Floor", "Gefängnisboden")
for i in range(3):
    row("F", "prisonSlow[%d]" % i, "Floors_prisonSlow%d" % (i + 1), (1, 20), "Prisoner slowdown Mk. %s" % R[i],
        "Prisoners (escaping ones too) need this many times longer per tile on Prison Floor Mk. %s; wardens walk normally." % R[i],
        "Gefangene bremsen Mk. %s" % R[i], "Gefangene (auch flüchtende) brauchen auf Gefängnisboden Mk. %s so viel länger je Feld; Wärter:innen laufen normal." % R[i], "step=0.5")
b("prisonSlowSlaves", "Floors_prisonSlowSlaves", "Also slow down slaves",
  "Slaves on the Prison Floor are slowed down like prisoners.",
  "Auch Sklav:innen bremsen", "Sklav:innen auf dem Gefängnisboden werden wie Gefangene gebremst.")
row("F", "prisonResistBase", "Floors_prisonResistBase", (0, 20), "Resistance removed per day, per tier unit",
    "Resistance lost per day on the floor = this value times the tier factor (default 2 gives 6 / 20 / 200).",
    "Widerstand weniger pro Tag, je Stufeneinheit", "Widerstand, der pro Tag auf dem Boden verloren geht = dieser Wert mal Stufenfaktor (Standard 2 ergibt 6 / 20 / 200).", "step=0.5")
row("F", "prisonWillBase", "Floors_prisonWillBase", (0, 1), "Will removed per day, per tier unit",
    "Lower will makes enslaving easier (default 0.05 gives 0.15 / 0.5 / 5 per day).",
    "Wille weniger pro Tag, je Stufeneinheit", "Weniger Wille macht das Versklaven leichter (Standard 0,05 ergibt 0,15 / 0,5 / 5 pro Tag).", "step=0.01")
row("F", "prisonCertBase", "Floors_prisonCertBase", (0, 0.2), "Certainty removed per day, per tier unit",
    "Ideology only: lower certainty makes conversion easier (default 0.01 gives 3 % / 10 % / 100 % per day).",
    "Glauben weniger pro Tag, je Stufeneinheit", "Nur mit Ideology: Weniger Glaube macht das Bekehren leichter (Standard 0,01 ergibt 3 % / 10 % / 100 % pro Tag).", "step=0.005")
b("prisonHeal", "Floors_prisonHeal", "Prison Floor also heals",
  "Prisoners on the Prison Floor heal like on a Healing Floor of the same tier.",
  "Gefängnisboden heilt auch", "Gefangene auf dem Gefängnisboden heilen wie auf einem Heilboden derselben Stufe.")

# =====================================================================================================================
section("walls", "WallsModule", "Walls",
        "Devil's Wall Mk. I to III (1 unit of any material), Everlasting Wall and the optional Free Walls.",
        "Wände", "Teufels-Wand Mk. I bis III (1 Einheit eines beliebigen Materials), Ewige Wand und die optionalen Gratiswände.",
        "Things/DNDM/Walls/Icons/DevilWall_MkIII_Bricks_MenuIcon", legacy="Walls_enabled")
group("Buildings", "Gebäude")
b("showFreeWalls", "Walls_showFreeWalls", "Devil's Free Wall Mk. I to III",
  "Off (default): walls follow the one rule and take 1 unit of material; on adds the free walls to the wall entry (standing ones keep working either way).",
  "Teufels-Gratiswand Mk. I bis III", "Aus (Standard): Wände folgen der einen Regel und brauchen 1 Einheit Material; an fügt die Gratiswände dem Wand-Eintrag hinzu (stehende arbeiten so oder so weiter).")
group("Numbers", "Werte")
row("F", "hpBase", "Walls_hpBase", (50, 5000), "Devil's Wall: hit points at x1",
    "Hit points of a Devil's Wall at factor x1, before the material factor (vanilla wall: 300).",
    "Teufels-Wand: Trefferpunkte bei x1", "Trefferpunkte einer Teufels-Wand bei Faktor x1, vor dem Materialfaktor (Vanilla-Wand: 300).", "step=50")
row("F", "freeHpBase", "Walls_freeHpBase", (50, 5000), "Devil's Free Wall: hit points at x1",
    "Hit points of a Devil's Free Wall at factor x1 (it has no material).",
    "Teufels-Gratiswand: Trefferpunkte bei x1", "Trefferpunkte einer Teufels-Gratiswand bei Faktor x1 (sie hat kein Material).", "step=50")
row("F", "beautyBase", "Walls_beautyBase", (0, 10), "Beauty per wall at x1",
    "Beauty of every Devil's wall at factor x1; walls count for the rooms they border (vanilla wall: 0).",
    "Schönheit je Wand bei x1", "Schönheit jeder Teufels-Wand bei Faktor x1; Wände zählen für die Räume, an die sie grenzen (Vanilla-Wand: 0).", "step=0.5")

# =====================================================================================================================
section("furniture", "FurnitureModule", "Furniture",
        "Beds that heal everything, end table, dresser, noble bureau and the psychic emanator.",
        "Möbel", "Betten, die alles heilen, Nachttisch, Kommode, Adels-Büro und der Psycho-Emanator.",
        "Things/DNDM/Furniture/DevilDoubleBed_south", legacy="Furniture_enabled")
group("Beds", "Betten")
b("bedInstantRest", "Furniture_bedInstantRest", "Instant sleep",
  "Sleepers wake up fully rested a few seconds after lying down.",
  "Sofortschlaf", "Wer sich hinlegt, steht ein paar Sekunden später ausgeschlafen wieder auf.")
row("F", "bedRestEffectiveness", "Furniture_bedRestEffectiveness", (1, 100), "Rest effectiveness",
    "How fast rest refills in a Devil's bed (vanilla bed: 1).",
    "Erholungswirkung", "Wie schnell sich die Erholung in einem Teufels-Bett füllt (Vanilla-Bett: 1).")
row("F", "bedHungerFactor", "Furniture_bedHungerFactor", (0, 1), "Hunger rate in bed",
    "How fast pawns get hungry in bed (1 = normal, 0 = not at all).",
    "Hunger im Bett", "Wie schnell man im Bett hungrig wird (1 = normal, 0 = gar nicht).", "step=0.05")
b("bedFillFood", "Furniture_bedFillFood", "Bed also refills food",
  "Room service without anyone bringing anything; off by default so the cooks keep their jobs.",
  "Bett füllt auch Nahrung auf", "Zimmerservice, ohne dass jemand etwas bringt; standardmäßig aus, damit die Köche ihren Job behalten.")
row("F", "bedHealPerHour", "Furniture_bedHealPerHour", (0, 2000), "Wound healing (HP per hour)",
    "Hit points every wound of a pawn in the bed heals per hour, all wounds at once.",
    "Wundheilung (TP pro Stunde)", "Trefferpunkte, die jede Wunde einer Person im Bett pro Stunde heilt, alle Wunden gleichzeitig.", "step=10")
b("bedCureScars", "Furniture_bedCureScars", "Also heal scars and old wounds",
  "The bed also removes scars and other permanent wounds.",
  "Auch Narben und alte Wunden heilen", "Das Bett entfernt auch Narben und andere bleibende Verletzungen.")
b("bedCureDiseases", "Furniture_bedCureDiseases", "Also cure diseases and infections",
  "The bed wears down diseases, infections and acute conditions (heart attack, blood loss, shocks) at the speed set below.",
  "Auch Krankheiten und Infektionen heilen", "Das Bett baut Krankheiten, Infektionen und akute Leiden (Herzinfarkt, Blutverlust, Schocks) mit dem Tempo unten ab.")
b("bedCureChronic", "Furniture_bedCureChronic", "Also cure chronic conditions",
  "Bad back, dementia, cataracts, carcinoma and everything else a removal surgery exists for; sterilisation and contraception are respected.",
  "Auch chronische Leiden heilen", "Rückenleiden, Demenz, grauer Star, Karzinom und alles, wofür es eine Entfernungs-OP gibt; Sterilisation und Verhütung bleiben.")
nb("bedCureParasites", "dndm.furnitureBedCureParasites", "Also evict parasites",
   "Gut worms, muscle parasites and modded ones of that kind are removed outright: at once at 24 or more per day, otherwise by chance at the speed below.",
   "Auch Parasiten austreiben", "Darmwürmer, Muskelparasiten und Mod-Verwandte werden komplett entfernt: sofort ab 24 pro Tag, darunter nach Zufall im Tempo unten.")
nb("bedCureModded", "dndm.furnitureBedCureModded", "Also cure modded conditions",
   "Acute and temporary conditions from other mods (More Injuries fractures, strokes, shocks and friends) are cured like vanilla illnesses. Anesthesia, addictions, implants and life support never are.",
   "Auch Mod-Leiden heilen", "Akute und vorübergehende Leiden aus anderen Mods (More-Injuries-Brüche, Schlaganfälle, Schocks und Co.) werden wie Vanilla-Krankheiten geheilt. Narkose, Süchte, Implantate und Lebenserhaltung nie.")
nb("bedCureSubstances", "dndm.furnitureBedCureSubstances", "Also cure drug and food side effects",
   "Overdose, food poisoning, hangover and other substance leftovers. Off by default: anesthesia stays untouched either way.",
   "Auch Drogen- und Essensfolgen heilen", "Überdosis, Lebensmittelvergiftung, Kater und andere Substanzreste. Standardmäßig aus; Narkose bleibt in jedem Fall unberührt.")
row("F", "bedCurePerDay", "Furniture_bedCurePerDay", (0, 200), "Cure speed (severity per day)",
    "How much severity of a disease or condition the bed removes per day.",
    "Heiltempo (Schweregrad pro Tag)", "Wie viel Schweregrad einer Krankheit oder eines Leidens das Bett pro Tag abbaut.", "step=0.5")
b("bedRegrowLimbs", "Furniture_bedRegrowLimbs", "Regrow missing limbs and organs",
  "One missing part grows back every few seconds; prosthetics and bionics are never removed.",
  "Fehlende Gliedmaßen und Organe nachwachsen lassen", "Alle paar Sekunden wächst ein fehlendes Teil nach; Prothesen und Bionik werden nie entfernt.")
row("F", "bedImmunity", "Furniture_bedImmunity", (1, 100), "Immunity gain factor",
    "Multiplies how fast immunity builds up in the bed (vanilla bed: 1.07).",
    "Faktor Immunitätsaufbau", "Multipliziert, wie schnell sich im Bett Immunität aufbaut (Vanilla-Bett: 1,07).")
row("F", "bedSurgery", "Furniture_bedSurgery", (1, 20), "Surgery success factor",
    "Multiplies the surgery success chance in the bed (vanilla bed: 1).",
    "Faktor OP-Erfolg", "Multipliziert die OP-Erfolgschance im Bett (Vanilla-Bett: 1).")
row("F", "bedTend", "Furniture_bedTend", (0, 5), "Tend quality bonus",
    "Added to the tend quality of treatments in the bed (vanilla hospital bed: 0.1).",
    "Bonus Behandlungsqualität", "Wird zur Behandlungsqualität im Bett addiert (Vanilla-Krankenbett: 0,1).", "step=0.05")
row("F", "bedPsyfocusPctPerDay", "Furniture_bedPsyfocusPctPerDay", (0, 2400), "Psyfocus in bed (% per day)",
    "Psyfocus a psycaster regains per day while in the bed (Royalty).",
    "Psyfokus im Bett (% pro Tag)", "Psyfokus, den Psywirker pro Tag im Bett zurückgewinnen (Royalty).", "step=10")
row("F", "bedHeatPerSecond", "Furniture_bedHeatPerSecond", (0, 50), "Neural heat removed in bed (per second)",
    "Neural heat a psycaster loses per second while in the bed (Royalty).",
    "Neuralhitze im Bett (pro Sekunde)", "Neuralhitze, die Psywirker pro Sekunde im Bett verlieren (Royalty).", "step=0.5")
group("Room furniture", "Raummöbel")
row("F", "tableImpressiveness", "Furniture_tableImpressiveness", (0, 300), "Impressiveness per Devil's End Table",
    "Room impressiveness added by every Devil's End Table (up to the count limit below).",
    "Eindruck je Teufels-Nachttisch", "Raumeindruck, den jeder Teufels-Nachttisch hinzufügt (bis zur Zählgrenze unten).", "step=5")
row("F", "dresserImpressiveness", "Furniture_dresserImpressiveness", (0, 300), "Impressiveness per Devil's Dresser",
    "Room impressiveness added by every Devil's Dresser (up to the count limit below).",
    "Eindruck je Teufels-Kommode", "Raumeindruck, den jede Teufels-Kommode hinzufügt (bis zur Zählgrenze unten).", "step=5")
row("I", "maxCountedPerRoom", "Furniture_maxCountedPerRoom", (1, 10), "Counted per room and kind",
    "This many end tables and dressers count per room; more do nothing.",
    "Zählen pro Raum und Sorte", "So viele Nachttische und Kommoden zählen je Raum; mehr bringen nichts.")
b("linkToOtherBeds", "Furniture_linkToOtherBeds", "Also link to all other beds",
  "Vanilla and modded beds that accept an end table or dresser get the Devil's bonus too (switching needs a restart).",
  "Auch mit allen anderen Betten verbinden", "Vanilla- und Mod-Betten, die einen Nachttisch oder eine Kommode annehmen, bekommen den Teufels-Bonus auch (Umschalten braucht einen Neustart).",
  "restart")
group("Noble Bureau", "Adels-Büro")
b("bureauBedroom", "Furniture_bureauBedroom", "Bureau waives royal bedroom requirements",
  "Size, floor, impressiveness, furniture and forbidden buildings all count as met when the bureau stands in the bedroom.",
  "Büro erlässt die Anforderungen an königliche Schlafräume", "Größe, Boden, Eindruck, Möbel und verbotene Gebäude gelten als erfüllt, wenn das Büro im Schlafraum steht.")
b("bureauThrone", "Furniture_bureauThrone", "Bureau waives throne room requirements",
  "Put it next to an assigned throne; the throne itself is still required.",
  "Büro erlässt die Anforderungen an Thronsäle", "Neben einen zugewiesenen Thron stellen; den Thron selbst braucht es weiterhin.")
b("bureauOther", "Furniture_bureauOther", "Bureau waives all other room requirements",
  "Also covers Ideology altars and every other building that asks for a certain room.",
  "Büro erlässt alle übrigen Raumanforderungen", "Gilt auch für Ideologie-Altäre und jedes andere Gebäude, das einen bestimmten Raum verlangt.")
b("substitutes", "Furniture_substitutes", "Devil's furniture counts as its vanilla original",
  "Even without a bureau, the Devil's beds, end table and dresser count as their vanilla originals in every room requirement.",
  "Teufels-Möbel zählen als ihr Vanilla-Original", "Auch ohne Büro zählen die Teufels-Betten, der Nachttisch und die Kommode in jeder Raumanforderung als ihr Vanilla-Original.")
row("F", "bureauImpressiveness", "Furniture_bureauImpressiveness", (0, 1000), "Bureau rooms are at least this impressive",
    "A room with the bureau reaches at least this impressiveness, whatever is (not) in it; 0 = off.",
    "Räume mit Büro sind mindestens so beeindruckend", "Ein Raum mit dem Büro erreicht mindestens diesen Eindruck, egal was (nicht) darin steht; 0 = aus.", "step=10")
group("Psychic Emanator", "Psychischer Emanator")
b("emColonyOnly", "Furniture_emColonyOnly", "Only colonists, slaves and prisoners benefit",
  "The vanilla emanator also cheers up raiders; this one has standards.",
  "Nur Kolonist:innen, Sklav:innen und Gefangene profitieren", "Der Vanilla-Emanator muntert auch Angreifer auf; dieser hier hat Ansprüche.")
for i in range(3):
    row("F", "emMood[%d]" % i, "Furniture_emMood%d" % (i + 1), (0, 100), "Mk. %s: mood bonus" % R[i],
        "Mood bonus of the Psychic Emanator Mk. %s, scaled by psychic sensitivity." % R[i],
        "Mk. %s: Stimmungsbonus" % R[i], "Stimmungsbonus des psychischen Emanators Mk. %s, skaliert mit psychischer Empfindlichkeit." % R[i], "step=1")
for i in range(3):
    row("F", "emPsyfocusPctPerDay[%d]" % i, "Furniture_emPsyfocus%d" % (i + 1), (0, 2400), "Mk. %s: psyfocus (%% per day)" % R[i],
        "Psyfocus psycasters in range of the Mk. %s emanator regain per day (Royalty)." % R[i],
        "Mk. %s: Psyfokus (%% pro Tag)" % R[i], "Psyfokus, den Psywirker in Reichweite des Emanators Mk. %s pro Tag zurückgewinnen (Royalty)." % R[i], "step=10")
for i in range(3):
    row("F", "emHeatPerSecond[%d]" % i, "Furniture_emHeat%d" % (i + 1), (0, 50), "Mk. %s: neural heat removed (per second)" % R[i],
        "Neural heat psycasters in range of the Mk. %s emanator lose per second (Royalty)." % R[i],
        "Mk. %s: neurale Hitze weniger (pro Sekunde)" % R[i], "Neuralhitze, die Psywirker in Reichweite des Emanators Mk. %s pro Sekunde verlieren (Royalty)." % R[i], "step=0.5")

# =====================================================================================================================
section("power", "PowerModule", "Power",
        "Reactors without fuel, wind turbine and solar panel at x10, batteries that never explode.",
        "Strom", "Reaktoren ohne Brennstoff, Windturbine und Solargenerator mal 10, Batterien, die nie explodieren.",
        "Things/DNDM/Power/DevilReactor_MkIII", legacy="Power_enabled")
group("Generators", "Erzeuger")
for i in range(3):
    row("LI", "reactorWatts[%d]" % i, "Power_reactorW%d" % (i + 1), (100, 100000000), "Reactor Mk. %s output (W)" % R[i],
        "Constant power output of the Devil's Reactor Mk. %s in watts." % R[i],
        "Reaktor Mk. %s Leistung (W)" % R[i], "Konstante Leistung des Teufels-Reaktors Mk. %s in Watt." % R[i])
row("F", "windFactor", "Power_windFactor", (0.1, 1000), "Wind turbine output factor",
    "Multiplies the output of the Devil's Wind Turbine (vanilla 2,300 W).",
    "Windturbinen-Faktor", "Multipliziert die Leistung der Teufels-Windturbine (Vanilla 2.300 W).")
row("F", "solarFactor", "Power_solarFactor", (0.1, 1000), "Solar panel output factor",
    "Multiplies the output of the Devil's Solar Panel (vanilla 1,700 W).",
    "Solargenerator-Faktor", "Multipliziert die Leistung des Teufels-Solargenerators (Vanilla 1.700 W).")
group("Batteries", "Batterien")
b("batteryUseTierFactors", "Power_batteryUseTierFactors", "Battery capacity from the tier factors",
  "On: capacity = vanilla battery (600 Wd) times the Mk. factor; off: the three capacities below.",
  "Batteriekapazität aus den Stufenfaktoren", "An: Kapazität = Vanilla-Batterie (600 Wd) mal Mk.-Faktor; aus: die drei Kapazitäten unten.")
for i in range(3):
    row("LI", "batteryCapWd[%d]" % i, "Power_batteryCap%d" % (i + 1), (10, 5000000), "Battery Mk. %s capacity (Wd)" % R[i],
        "Capacity of the Devil's Battery Mk. %s in watt-days, used only while the tier factors are off." % R[i],
        "Batterie Mk. %s Kapazität (Wd)" % R[i], "Kapazität der Teufels-Batterie Mk. %s in Wattagen, nur benutzt, solange die Stufenfaktoren aus sind." % R[i],
        "requires=dndm.powerBatteryUseTierFactors:off")
row("P", "batteryEfficiency", "Power_batteryEfficiency", (0.05, 1), "Battery charge efficiency",
    "Share of incoming energy that ends up stored (vanilla 50 %; 100 % = no losses).",
    "Lade-Wirkungsgrad", "Anteil der ankommenden Energie, der gespeichert wird (Vanilla 50 %; 100 % = keine Verluste).")
b("noShortCircuit", "Power_noShortCircuit", "Short circuits fizzle on Devil's grids",
  "The vanilla short-circuit event does nothing on grids that hold at least one Devil's generator or battery.",
  "Kurzschlüsse verpuffen in Teufels-Netzen", "Das Vanilla-Kurzschluss-Ereignis bewirkt nichts in Netzen mit mindestens einem Teufels-Erzeuger oder einer Teufels-Batterie.")

# =====================================================================================================================
section("temperature", "TemperatureModule", "Temperature",
        "Campfire, coolers, Hellfire, Space Freezer and the Ultimate unit: they set the room temperature instead of heating or cooling.",
        "Temperatur", "Lagerfeuer, Kühlung, Höllenfeuer, Weltraum-Tiefkühler und die Ultimative Einheit: Sie setzen die Raumtemperatur, statt zu heizen oder zu kühlen.",
        "Things/DNDM/Temperature/DevilCooler_MkII", legacy="Temperature_enabled")
group("Target temperatures (°C)", "Zieltemperaturen (°C)")
for f, leg, en, de in [("campfire", "campfire", "Devil's Campfire", "Teufels-Lagerfeuer"),
                       ("cooler1", "cooler1", "Devil's Cooler Mk. I", "Teufels-Kühlung Mk. I"),
                       ("cooler2", "cooler2", "Devil's Cooler Mk. II", "Teufels-Kühlung Mk. II"),
                       ("cooler3", "cooler3", "Devil's Cooler Mk. III", "Teufels-Kühlung Mk. III"),
                       ("hellfire", "hellfire", "Devil's Hellfire", "Teufels-Höllenfeuer"),
                       ("freezer", "freezer", "Devil's Space Freezer", "Teufels-Weltraum-Tiefkühler")]:
    row("F", f, "Temperature_" + leg, (-273, 1000), en,
        "Temperature in °C that the %s holds in its room." % en,
        de, "Temperatur in °C, die %s in %s Raum hält." % (("die " + de, "ihrem") if "Kühlung" in de else ("das " + de, "seinem") if de.endswith("feuer") else ("der " + de, "seinem")), "step=1")
row("F", "ultimateDefault", "Temperature_ultimateDefault", (-273, 1000), "Ultimate Temperature Unit: starting target",
    "Target temperature in °C of newly built Ultimate units; built ones are adjusted on the unit itself.",
    "Ultimative Einheit: Startwert", "Zieltemperatur in °C neu gebauter Ultimativer Einheiten; gebaute stellst du am Gerät selbst ein.", "step=1")
group("Behaviour", "Verhalten")
b("strict", "Temperature_strict", "Strict thermostats",
  "On: every device forces its exact temperature, so the campfire also cools a hot room; off: heaters only heat and coolers only cool.",
  "Strenge Thermostate", "An: Jedes Gerät erzwingt seine genaue Temperatur, das Lagerfeuer kühlt also auch einen heißen Raum; aus: Heizer heizen nur, Kühlungen kühlen nur.")
row("BI", "reach", "Temperature_reach", None, "Also set the rooms behind the doors",
    "Off: only the device's own room; on: also every room directly behind its doors (up to 32 rooms).",
    "Auch die Räume hinter den Türen einstellen", "Aus: nur der eigene Raum des Geräts; an: auch jeder Raum direkt hinter seinen Türen (bis zu 32 Räume).")
b("requirePower", "Temperature_requirePower", "Devices need power",
  "Off (default): no power, no cable, no excuses; on: coolers, Hellfire, Space Freezer and Ultimate units only work on a powered grid.",
  "Geräte brauchen Strom", "Aus (Standard): kein Strom, kein Kabel, keine Ausreden; an: Kühlung, Höllenfeuer, Tiefkühler und Ultimative Einheit arbeiten nur an einem versorgten Netz.")
row("F", "watts", "Temperature_watts", (0, 5000), "Power per device (W)",
    "Power a device draws while \"Devices need power\" is on (Cooler Mk. I = 1x, Mk. II = 2x, Mk. III = 4x, Hellfire and Freezer 8x, Ultimate 12x).",
    "Strom pro Gerät (W)", "Strom, den ein Gerät zieht, solange „Geräte brauchen Strom“ an ist (Kühlung Mk. I = 1x, Mk. II = 2x, Mk. III = 4x, Höllenfeuer und Tiefkühler 8x, Ultimative 12x).",
    "step=10", "requires=dndm.temperatureRequirePower")
row("I", "interval", "Temperature_interval", (30, 600), "Thermostat interval (ticks)",
    "How often the devices set the temperature; 120 ticks matches the game's own room equalisation.",
    "Thermostat-Intervall (Ticks)", "Wie oft die Geräte die Temperatur setzen; 120 Ticks entsprechen dem Temperaturausgleich des Spiels.", "step=10", "nerd")
group("Devices add up", "Geräte addieren sich")
nb("stack", "dndm.temperatureStack", "Devices add up",
   "On (default): every device in a room adds its target minus the neutral temperature, so two Hellfires make the room twice as hot (21 + 979 + 979 °C, up to the highest room temperature) and a cooler takes its share off again. A single device behaves exactly as before. Off: the last device to run wins.",
   "Geräte addieren sich",
   "An (Standard): Jedes Gerät im Raum trägt sein Ziel minus die neutrale Temperatur bei, zwei Höllenfeuer machen den Raum also doppelt so heiß (21 + 979 + 979 °C, bis zur höchsten Raumtemperatur), und eine Kühlung nimmt ihren Teil wieder weg. Ein einzelnes Gerät verhält sich wie bisher. Aus: Das Gerät, das zuletzt läuft, gewinnt.")
row("F", "neutral", None, (-50, 100), "Neutral temperature (°C)",
    "A device adds its target minus this to the room: a campfire at 23 adds +2, a Hellfire at 1000 adds +979, a cooler at -18 adds -39. Default 21.",
    "Neutrale Temperatur (°C)",
    "Ein Gerät trägt sein Ziel minus diesen Wert zum Raum bei: Ein Lagerfeuer auf 23 gibt +2, ein Höllenfeuer auf 1000 gibt +979, eine Kühlung auf -18 gibt -39. Standard 21.",
    "key=dndm.temperatureNeutral", "step=1", "requires=dndm.temperatureStack:on")
row("F", "capHot", None, (1000, 10000), "Highest room temperature (°C)",
    "The safety cap for summed devices. The game itself stops at 1000; above that this mod lifts the limit for rooms (floors, walls and colonists have opinions about it). 1000 = vanilla limit. Default 2000.",
    "Höchste Raumtemperatur (°C)",
    "Die Sicherheitsgrenze für addierte Geräte. Das Spiel selbst hört bei 1000 auf; darüber hebt diese Mod die Grenze für Räume an (Böden, Wände und Kolonisten haben dazu eine Meinung). 1000 = Grenze von Vanilla. Standard 2000.",
    "key=dndm.temperatureCapHot", "step=100", "requires=dndm.temperatureStack:on")

# =====================================================================================================================
section("defense", "DefenseModule", "Defense",
        "Turrets without ammo or power, spike traps that re-arm themselves, and cover that protects only your side.",
        "Verteidigung", "Geschütze ohne Munition und Strom, Stachelfallen, die sich selbst spannen, und Deckung, die nur deine Seite schützt.",
        "Things/DNDM/Defense/DevilTurret_MkIII_MenuIcon", legacy="Defense_enabled")
group("Buildings", "Gebäude")
b("turrets", "Defense_turrets", "Devil's Turret Mk. I to III",
  "Shown in the architect menu; off hides them (built ones keep shooting unless switched-off areas also stop).",
  "Teufels-Geschütz Mk. I bis III", "Im Architektenmenü sichtbar; aus blendet sie aus (gebaute schießen weiter, außer ausgeschaltete Bereiche stoppen auch).")
b("traps", "Defense_traps", "Devil's Spike Trap Mk. I to III",
  "Shown in the architect menu; off hides them (built ones stay armed unless switched-off areas also stop).",
  "Teufels-Stachelfalle Mk. I bis III", "Im Architektenmenü sichtbar; aus blendet sie aus (gebaute bleiben scharf, außer ausgeschaltete Bereiche stoppen auch).")
b("cover", "Defense_cover", "Devil's Barricade and Sandbags",
  "Shown in the architect menu; off hides them (built ones keep protecting unless switched-off areas also stop).",
  "Teufels-Barrikade und Sandsäcke", "Im Architektenmenü sichtbar; aus blendet sie aus (gebaute schützen weiter, außer ausgeschaltete Bereiche stoppen auch).")
group("Turrets", "Geschütze")
for i in range(3):
    row("F", "range[%d]" % i, "Defense_range%d" % (i + 1), (10, 150), "Range Mk. %s (tiles)" % R[i],
        "Shooting range of the Devil's Turret Mk. %s; above 46 tiles raiders stop pathing around it (performance)." % R[i],
        "Reichweite Mk. %s (Felder)" % R[i], "Schussweite des Teufels-Geschützes Mk. %s; über 46 Feldern weichen Angreifer ihm nicht mehr aus (Leistung)." % R[i], "step=1")
for i in range(3):
    row("P", "precision[%d]" % i, "Defense_precision%d" % (i + 1), (0, 1), "Miss correction Mk. %s" % R[i],
        "Chance that a missed shot of the Mk. %s turret still hits its target." % R[i],
        "Fehlschuss-Korrektur Mk. %s" % R[i], "Chance, dass ein Fehlschuss des Geschützes Mk. %s doch sein Ziel trifft." % R[i], "step=0.05")
row("F", "damageScale", "Defense_damageScale", (0.1, 10), "Turret damage scale",
    "Damage per bullet = 12 (vanilla mini-turret) times the tier factor times this; armor penetration follows.",
    "Geschütz-Schadensfaktor", "Schaden pro Kugel = 12 (Vanilla-Mini-Geschütz) mal Stufenfaktor mal dieser Wert; die Panzerungsdurchdringung wächst mit.")
row("F", "fireRateScale", "Defense_fireRateScale", (0.1, 10), "Turret fire rate scale",
    "Burst cooldown = 4.8 s divided by (tier factor times this), never below the minimum cooldown.",
    "Geschütz-Feuerratenfaktor", "Salvenpause = 4,8 s geteilt durch (Stufenfaktor mal dieser Wert), nie unter der Mindestpause.")
row("F", "minCooldown", "Defense_minCooldown", (0.1, 5), "Minimum burst cooldown (s)",
    "Performance brake: fewer bullets in the air at once; 0.25 s is plenty.",
    "Mindestpause zwischen Salven (s)", "Leistungsbremse: weniger Kugeln gleichzeitig in der Luft; 0,25 s reichen völlig.", "nerd")
group("Spike traps", "Stachelfallen")
row("F", "trapDamageScale", "Defense_trapDamageScale", (0.1, 10), "Trap damage scale",
    "Damage per spring = 100 (vanilla spike trap) times the tier factor times this, split over five stabs.",
    "Fallen-Schadensfaktor", "Schaden pro Auslösung = 100 (Vanilla-Stachelfalle) mal Stufenfaktor mal dieser Wert, verteilt auf fünf Stiche.")
b("trapSingleUse", "Defense_trapSingleUse", "Single use, vanilla style",
  "Off: the trap re-arms itself at once; on: it breaks like a vanilla trap and a free blueprint takes its place.",
  "Einmalgebrauch wie in Vanilla", "Aus: Die Falle ist sofort wieder scharf; an: Sie geht kaputt wie in Vanilla, und eine kostenlose Blaupause nimmt ihren Platz ein.")
group("Cover", "Deckung")
row("P", "coverBlock", "Defense_coverBlock", (0.5, 0.99), "Block chance for allies behind cover",
    "Chance that a shot at an ally behind a Devil's Barricade or Sandbags misses; enemies behind it only get vanilla cover.",
    "Blockchance für Verbündete dahinter", "Chance, dass ein Schuss auf Verbündete hinter Teufels-Barrikade oder -Sandsäcken danebengeht; Feinde dahinter bekommen nur Vanilla-Deckung.", "step=0.01")

# =====================================================================================================================
section("extras", "ExtrasModule", "Extras",
        "Infinite shelf, research bank, growth lamp, mood aura, healing station and instant doors.",
        "Extras", "Endlos-Regal, Forschungsbank, Wachstumslampe, Stimmungsaura, Heilstation und Sofort-Türen.",
        "Things/DNDM/Extras/DevilShelf_MkIII_south", legacy="Extras_enabled")
group("Buildings", "Gebäude")
for i, (fam, en, de) in enumerate([("InfiniteShelf", "Devil's Infinite Shelf", "Teufels-Endlos-Regal"),
                                   ("ResearchBank", "Devil's Research Bank", "Teufels-Forschungsbank"),
                                   ("GrowthLamp", "Devil's Growth Lamp", "Teufels-Wachstumslampe"),
                                   ("MoodAura", "Devil's Mood Aura", "Teufels-Stimmungsaura"),
                                   ("HealingStation", "Devil's Healing Station", "Teufels-Heilstation"),
                                   ("InstantDoor", "Devil's Instant Door", "Teufels-Sofort-Tür")]):
    b("on[%d]" % i, "Extras_on_" + fam, en,
      "Shown in the architect menu; off hides all three tiers (built ones keep working).",
      de, "Im Architektenmenü sichtbar; aus blendet alle drei Stufen aus (gebaute arbeiten weiter).")
group("Infinite Shelf", "Endlos-Regal")
row("IF", "shelfBase", "Extras_shelfBase", (1, 10), "Stacks per cell at x1",
    "Item stacks one shelf cell holds at factor x1 (vanilla shelf: 3).",
    "Stapel pro Feld bei x1", "Gegenstandsstapel pro Regalfeld bei Faktor x1 (Vanilla-Regal: 3).")
row("IF", "shelfMax", "Extras_shelfMax", (3, 1000), "Hard cap per cell",
    "Most stacks one cell may hold, whatever the tier says (performance valve).",
    "Harte Obergrenze pro Feld", "Höchstens so viele Stapel pro Feld, egal was die Stufe sagt (Leistungsventil).", "nerd")
group("Research Bank", "Forschungsbank")
row("F", "bankBase", "Extras_bankBase", (0.25, 5), "Research speed at x1",
    "Research speed factor of the bank at factor x1 (hi-tech bench: 1.0).",
    "Forschungstempo bei x1", "Forschungstempo-Faktor der Bank bei Faktor x1 (Hightech-Bank: 1,0).", "step=0.05")
b("bankAnyProject", "Extras_bankAnyProject", "Counts as any bench and analyzer",
  "The bank meets the hi-tech bench and multi-analyzer requirement of every project and replaces both.",
  "Zählt als jede Bank und jeder Analysator", "Die Bank erfüllt bei jedem Projekt die Anforderung Hightech-Bank und Multianalysator und ersetzt beide.")
group("Growth Lamp", "Wachstumslampe")
for i in range(3):
    row("F", "lampRadius[%d]" % i, "Extras_lampRadius" + R[i], (2, 20), "Growth radius Mk. %s" % R[i],
        "Cells around the Growth Lamp Mk. %s whose plants grow faster." % R[i],
        "Wachstumsradius Mk. %s" % R[i], "Felder um die Wachstumslampe Mk. %s, deren Pflanzen schneller wachsen." % R[i], "step=0.5")
b("lampNight", "Extras_lampNight", "Grow around the clock",
  "Plants in range also grow through the night rest; the lamp's own glow supplies the light.",
  "Rund um die Uhr wachsen", "Pflanzen in Reichweite wachsen auch in der Nachtruhe; das Licht liefert die Lampe selbst.")
b("lampCropsOnly", "Extras_lampCropsOnly", "Crops only",
  "Leaves wild plants and trees alone and speeds up only sown crops.",
  "Nur Nutzpflanzen", "Lässt wilde Pflanzen und Bäume in Ruhe und beschleunigt nur gesäte Pflanzen.")
group("Mood Aura", "Stimmungsaura")
for i in range(3):
    row("F", "auraRadius[%d]" % i, "Extras_auraRadius" + R[i], (2, 30), "Aura radius Mk. %s" % R[i],
        "Cells around the Mood Aura Mk. %s in which pawns get the mood bonus." % R[i],
        "Aura-Radius Mk. %s" % R[i], "Felder um die Stimmungsaura Mk. %s, in denen der Stimmungsbonus wirkt." % R[i], "step=0.5")
row("F", "auraBase", "Extras_auraBase", (0.5, 10), "Mood points at x1",
    "Mood bonus at factor x1 (times the tier factor, at most 100).",
    "Stimmungspunkte bei x1", "Stimmungsbonus bei Faktor x1 (mal Stufenfaktor, höchstens 100).", "step=0.5")
b("auraGuests", "Extras_auraGuests", "Also guests, prisoners and slaves",
  "Off: only your colonists get the mood bonus.",
  "Auch Gäste, Gefangene und Sklav:innen", "Aus: Nur deine Kolonist:innen bekommen den Stimmungsbonus.")
group("Healing Station", "Heilstation")
for i in range(3):
    row("F", "healRadius[%d]" % i, "Extras_healRadius" + R[i], (2, 20), "Healing radius Mk. %s" % R[i],
        "Cells around the Healing Station Mk. %s in which pawns heal." % R[i],
        "Heilradius Mk. %s" % R[i], "Felder um die Heilstation Mk. %s, in denen geheilt wird." % R[i], "step=0.5")
row("F", "healBase", "Extras_healBase", (1, 2000), "Wound HP healed per day at x1",
    "Hit points of wounds healed per day at factor x1, times the tier factor (default 240 gives 720 / 2,400 / 24,000 HP a day, i.e. 30 / 100 / 1,000 an hour).",
    "Geheilte Wund-TP pro Tag bei x1", "Trefferpunkte von Wunden, die pro Tag bei Faktor x1 heilen, mal Stufenfaktor (Standard 240 ergibt 720 / 2.400 / 24.000 TP am Tag, also 30 / 100 / 1.000 pro Stunde).", "step=10")
row("F", "healDiseaseBase", "Extras_healDiseaseBase", (0.05, 5), "Illness severity removed per day at x1",
    "Severity of illnesses removed per day at factor x1 (times the tier factor).",
    "Krankheitsgrad weniger pro Tag bei x1", "Schweregrad von Krankheiten, der pro Tag bei Faktor x1 abgebaut wird (mal Stufenfaktor).", "step=0.05")
row("IF", "healScarsFromTier", "Extras_healScarsFromTier", (1, 4), "Also scars and chronic conditions from Mk.",
    "From this Mk. on the station also fixes scars and chronic conditions (4 = never).",
    "Auch Narben und chronische Leiden ab Mk.", "Ab dieser Mk. behebt die Station auch Narben und chronische Leiden (4 = nie).")
nb("healDiseases", "dndm.extrasHealDiseases", "Also cure diseases and acute conditions",
   "Flu, plague, infections, heart attacks, blood loss and the like get worn down at the speed above.",
   "Auch Krankheiten und akute Leiden heilen", "Grippe, Pest, Infektionen, Herzinfarkte, Blutverlust und Ähnliches werden im Tempo oben abgebaut.")
nb("healParasites", "dndm.extrasHealParasites", "Also evict parasites",
   "Gut worms, muscle parasites and modded ones of that kind are removed outright, by chance at the same speed.",
   "Auch Parasiten austreiben", "Darmwürmer, Muskelparasiten und Mod-Verwandte werden komplett entfernt, nach Zufall im selben Tempo.")
nb("healModded", "dndm.extrasHealModded", "Also cure modded conditions",
   "Acute and temporary conditions from other mods (More Injuries and friends) are cured like vanilla illnesses. Anesthesia, addictions, implants and life support never are.",
   "Auch Mod-Leiden heilen", "Akute und vorübergehende Leiden aus anderen Mods (More Injuries und Co.) werden wie Vanilla-Krankheiten geheilt. Narkose, Süchte, Implantate und Lebenserhaltung nie.")
nb("healSubstances", "dndm.extrasHealSubstances", "Also cure drug and food side effects",
   "Overdose, food poisoning, hangover and other substance leftovers. Off by default: anesthesia stays untouched either way.",
   "Auch Drogen- und Essensfolgen heilen", "Überdosis, Lebensmittelvergiftung, Kater und andere Substanzreste. Standardmäßig aus; Narkose bleibt in jedem Fall unberührt.")
b("healGuests", "Extras_healGuests", "Also guests, prisoners and slaves",
  "Off: only your colonists are healed by the station.",
  "Auch Gäste, Gefangene und Sklav:innen", "Aus: Die Station heilt nur deine Kolonist:innen.", "key=dndm.extrasHealGuests")
b("healAnimals", "Extras_healAnimals", "Also pets and livestock",
  "The station also heals your animals.",
  "Auch Haus- und Nutztiere", "Die Station heilt auch deine Tiere.")
group("Instant Door", "Sofort-Tür")
row("IF", "doorBaseTicks", "Extras_doorBaseTicks", (5, 90), "Opening time at x1 (ticks)",
    "Opening time at factor x1, divided by the tier factor, the same for every material (vanilla door: 45).",
    "Öffnungszeit bei x1 (Ticks)", "Öffnungszeit bei Faktor x1, geteilt durch den Stufenfaktor, für jedes Material gleich (Vanilla-Tür: 45).")
row("F", "doorCloseFactor", "Extras_doorCloseFactor", (0.1, 2), "Stay-open time factor",
    "Multiplies how long the door stays open after someone passed (1 = vanilla 110 ticks).",
    "Faktor Offenhaltezeit", "Multipliziert, wie lange die Tür nach dem Durchgehen offen bleibt (1 = Vanilla 110 Ticks).", "step=0.05")
row("F", "doorHpBase", "Extras_doorHpBase", (50, 5000), "Hit points at x1",
    "Hit points at factor x1, before the material factor (vanilla door: 160).",
    "Trefferpunkte bei x1", "Trefferpunkte bei Faktor x1, vor dem Materialfaktor (Vanilla-Tür: 160).", "step=50")

# =====================================================================================================================
section("replicator", "ReplicatorModule", "Creator",
        "The Devil's Creator: any item from search or one of the presets, on demand.",
        "Schöpfer", "Der Teufels-Schöpfer: jeder Gegenstand per Suche oder aus einem der Presets, auf Bestellung.",
        "Things/DNDM/Production/DevilCreator_MkIII_south", legacy="Replicator_enabled")
group("Limits", "Grenzen")
row("I", "maxAmount", "Replicator_maxAmount", (1, 10000), "Max amount per bill run",
    "Upper limit of the amount field in the Creator window.",
    "Höchstmenge pro Durchlauf", "Obergrenze des Mengenfelds im Schöpfer-Fenster.", "hard=1,10000")
row("I", "maxSeparate", "Replicator_maxSeparate", (1, 10000), "Max non-stackable things per run",
    "Things that cannot stack (guns, armor, furniture) spawn one by one; 10,000 rifles is possible and a slideshow.",
    "Höchstzahl nicht stapelbarer Dinge pro Durchlauf", "Was nicht stapelt (Waffen, Rüstung, Möbel), erscheint Stück für Stück; 10.000 Gewehre gehen, werden aber zur Diashow.", "hard=1,10000")
row("I", "maxBills", "Replicator_maxBills", (15, 250), "Max bills per Creator",
    "Presets add one bill per thing, so the Creator allows more than the vanilla 15 (every bill is checked when a pawn looks for work).",
    "Höchstzahl Aufträge pro Schöpfer", "Presets legen pro Ding einen Auftrag an, deshalb erlaubt der Schöpfer mehr als die Vanilla-15 (jeder Auftrag wird bei der Arbeitssuche geprüft).", "hard=1,250")
group("Work and power", "Arbeit und Strom")
row("F", "workPerSilver", "Replicator_workPerSilver", (0, 5), "Work per silver of value",
    "Work = this times the market value of the order, divided by the Mk. factor; 0 = instant (default).",
    "Arbeit pro Silber Wert", "Arbeit = dieser Wert mal Marktwert des Auftrags, geteilt durch den Mk.-Faktor; 0 = sofort (Standard).", "step=0.01")
row("F", "powerDraw", "Replicator_powerDraw", (0, 5000), "Power draw (W)",
    "0 = no power and no conduit needed (default); above 0 the Creator works only while powered.",
    "Strombedarf (W)", "0 = kein Strom und keine Leitung nötig (Standard); über 0 arbeitet der Schöpfer nur mit Strom.", "step=10")
group("Quality and catalogue", "Qualität und Katalog")
row("E:QualityCategory", "defaultQuality", "Replicator_defaultQuality", None, "Default quality",
    "Quality of created things when the bill does not choose one.",
    "Standardqualität", "Qualität geschaffener Dinge, wenn der Auftrag keine wählt.")
b("allowQualityChoice", "Replicator_allowQualityChoice", "Choose quality per bill",
  "Off: everything comes out in the default quality.",
  "Qualität pro Auftrag wählbar", "Aus: Alles kommt in der Standardqualität heraus.")
b("includeMinified", "Replicator_includeMinified", "Include minifiable buildings",
  "Furniture, sculptures and other buildings that can be packed arrive packed, ready to install.",
  "Verpackbare Gebäude aufnehmen", "Möbel, Skulpturen und andere verpackbare Gebäude kommen verpackt und aufstellbereit.")
b("allowModItems", "Replicator_allowModItems", "Include things from other mods",
  "Off: only Core and DLC things are listed, presets included.",
  "Dinge aus anderen Mods aufnehmen", "Aus: Nur Dinge aus dem Grundspiel und den DLCs stehen in der Liste, auch in Presets.")

# =====================================================================================================================
section("production", "ProductionModule", "Production",
        "Sledgehammer for every workbench recipe of the game: fewer ingredients, less work, more output. Off by default.",
        "Produktion", "Vorschlaghammer für jedes Werkbank-Rezept des Spiels: weniger Zutaten, weniger Arbeit, mehr Ertrag. Standardmäßig aus.",
        "Things/DNDM/Production/DevilCreator_MkI_south", off=True)
group("Recipes", "Rezepte")
row("E:DNDMIngredientMode", "ingredientMode", "Production_ingredientMode", None, "Ingredients",
    "Leave them alone, keep one unit of one ingredient, or none at all (recipes that need a material keep one unit).",
    "Zutaten", "Unverändert, eine Einheit einer Zutat oder gar keine (Rezepte, die ein Material brauchen, behalten eine Einheit).")
b("zeroSkills", "Production_zeroSkills", "Skill requirements: 0",
  "Every crafting recipe can be done by every colonist; quality still follows the real skill.",
  "Fertigkeitsanforderungen: 0", "Jedes Herstellungsrezept kann jede:r machen; die Qualität folgt weiter dem echten Können.")
row("F", "workFactor", "Production_workFactor", (0, 3), "Work amount factor",
    "1.00 is vanilla, 0 is as fast as the game allows (minimum 1 work unit).",
    "Arbeitsaufwand-Faktor", "1,00 ist Vanilla, 0 so schnell, wie das Spiel erlaubt (mindestens 1 Arbeitseinheit).", "step=0.05")
row("L", "outputFactor", "Production_outputFactor", (0.1, 100), "Output factor",
    "Product counts are multiplied and rounded, never below 1.",
    "Ertrags-Faktor", "Produktmengen werden multipliziert und gerundet, nie unter 1.")
nb("outputSingles", "dndm.productionOutputSingles", "Output factor also for single items",
   "On (default): products that cannot stack (weapons, apparel, art, packed buildings) are made several times instead of being left alone: x3 gives three of them, each with its own quality. The extras are dropped next to the workbench. Off: only stackable products are multiplied, as before. Factors below 1 never reduce a single item below 1.",
   "Ertrags-Faktor auch für Einzelstücke",
   "An (Standard): Produkte, die sich nicht stapeln lassen (Waffen, Kleidung, Kunst, verpackte Gebäude), werden mehrfach hergestellt statt übergangen: x3 gibt drei Stück, jedes mit eigener Qualität. Die zusätzlichen landen neben der Werkbank. Aus: Nur stapelbare Produkte werden vervielfacht, wie bisher. Faktoren unter 1 drücken ein Einzelstück nie unter 1.")
row("I", "outputMaxExtra", None, (1, 50), "Most extra copies of a single item",
    "Caps the extra copies per finished bill (factor x100 on a rifle would otherwise make 99 of them). Default 20.",
    "Höchstens so viele zusätzliche Einzelstücke",
    "Deckelt die zusätzlichen Stücke je fertigem Auftrag (Faktor x100 auf ein Gewehr würde sonst 99 davon machen). Standard 20.",
    "key=dndm.productionOutputMaxExtra", "requires=dndm.productionOutputSingles:on")

# =====================================================================================================================
section("zerobuild", "ZeroBuildModule", "Zero Build",
        "Sledgehammer for every building of the game: no materials, no skill, almost no work. Off by default.",
        "Zero Build", "Vorschlaghammer für jedes Gebäude des Spiels: kein Material, kein Können, fast keine Arbeit. Standardmäßig aus.",
        "Things/DNDM/Walls/Icons/DevilEverlastingWall_MenuIcon", off=True)
group("Rules", "Regeln")
b("freeMaterials", "ZeroBuild_freeMaterials", "Buildings cost no materials",
  "Buildings and floors need no materials; beds keep one unit so nobody complains about sleeping on the ground.",
  "Gebäude kosten kein Material", "Gebäude und Böden brauchen kein Material; Betten behalten eine Einheit, damit niemand über den Boden klagt.")
b("everyoneCanBuild", "ZeroBuild_everyoneCanBuild", "Anyone can build anything",
  "Construction and artistic skill requirements of all buildings are set to 0.",
  "Jede:r kann alles bauen", "Bau- und Kunst-Anforderungen aller Gebäude sind 0.")
b("guaranteedSuccess", "ZeroBuild_guaranteedSuccess", "Construction always succeeds",
  "The construct success chance is pinned to 100 %; keep it on when you lower the work.",
  "Bauen gelingt immer", "Die Bau-Erfolgschance ist auf 100 % festgenagelt; lass das an, wenn du den Aufwand senkst.")
b("includeTerrain", "ZeroBuild_includeTerrain", "Floors and terrain too",
  "Floors, bridges and other buildable terrain are treated like buildings.",
  "Auch Böden und Gelände", "Böden, Brücken und anderes baubares Gelände werden wie Gebäude behandelt.")
row("F", "workPercent", "ZeroBuild_workPercent", (0, 100), "Build work in % of vanilla",
    "0 % means the minimum of 1 work unit; tearing down uses the same value with a floor of 20 work.",
    "Bauaufwand in % von Vanilla", "0 % heißt das Minimum von 1 Arbeitseinheit; Abreißen nutzt denselben Wert mit mindestens 20 Arbeit.", "step=1", "hard=0,100")
b("researchedOnly", "ZeroBuild_researchedOnly", "Only already researched buildings",
  "Only buildings whose research is finished are free; this decides what the info cards claim.",
  "Nur bereits erforschte Gebäude", "Nur Gebäude mit abgeschlossener Forschung sind gratis; das entscheidet, was die Infokarten zeigen.")
b("devalue", "ZeroBuild_devalue", "Also strip the price tag",
  "Also empties the stored cost list, so buildings lose their market value: lower wealth, fewer raid points.",
  "Auch das Preisschild entfernen", "Leert auch die gespeicherte Kostenliste, Gebäude verlieren so ihren Marktwert: weniger Wohlstand, weniger Raid-Punkte.")

# =====================================================================================================================
section("hospitality", "HospitalityModule", "Hospitality",
        "Devil's Concierge, ATM, Croupier and Critic for Hearth & Harbor.",
        "Gastlichkeit", "Teufels-Concierge, -Geldautomat, -Croupier und -Kritiker für Hearth & Harbor.",
        "Things/DNDM/Hospitality/DevilConcierge_MkIII_south", only="juliusberger00.hearthharbor", only_name="Hearth & Harbor",
        legacy="Hospitality_enabled")
SECTIONS[-1]["requires"] = ("Needs Hearth & Harbor.", "Braucht Hearth & Harbor.")
group("Buildings", "Gebäude")
for i, (fam, en, de) in enumerate([("Concierge", "Devil's Concierge", "Teufels-Concierge"), ("Atm", "Devil's ATM", "Teufels-Geldautomat"),
                                   ("Croupier", "Devil's Croupier", "Teufels-Croupier"), ("Critic", "Devil's Critic", "Teufels-Kritiker")]):
    b("on[%d]" % i, "Hospitality_on_" + fam, en,
      "Shown in the architect menu; off hides it (built ones keep working).",
      de, "Im Architektenmenü sichtbar; aus blendet es aus (gebaute arbeiten weiter).")
group("Numbers", "Werte")
row("IF", "guestsBase", "Hospitality_guestsBase", (1, 10), "Guests a day at x1",
    "Guests a Concierge sends per day at factor x1 (times the Mk. factor).",
    "Gäste pro Tag bei x1", "Gäste, die ein Concierge pro Tag bei Faktor x1 schickt (mal Mk.-Faktor).")
row("IF", "guestsCap", "Hospitality_guestsCap", (1, 100), "Most guests a day per Concierge",
    "Every guest is a real pawn, so this cap protects your frame rate.",
    "Höchstens Gäste pro Tag und Concierge", "Jeder Gast ist eine echte Person, die Grenze schützt deine Bildrate.")
row("F", "atmBase", "Hospitality_atmBase", (10, 1000), "Silver a day at x1",
    "Silver the ATM pays per day at factor x1 (times the Mk. factor).",
    "Silber pro Tag bei x1", "Silber, das der Geldautomat pro Tag bei Faktor x1 auszahlt (mal Mk.-Faktor).", "step=10")
row("F", "croupierLoseFactor", "Hospitality_croupierLoseFactor", (1, 20), "\"House always loses\" factor",
    "At the Croupier's tables every round pays your colonists at least this many stakes.",
    "Faktor „Haus verliert immer“", "An den Tischen des Croupiers zahlt jede Runde deinen Leuten mindestens so viele Einsätze.", "step=0.5")

# =====================================================================================================================
section("console", "ConsoleModule", "Console",
        "The Devil's Console and Pocket Console: stand on it and edit pawns (skills, passions, traits, needs, healing, genes, faith).",
        "Konsole", "Die Teufels-Konsole und die Taschenkonsole: draufstellen und Personen bearbeiten (Fertigkeiten, Hingaben, Merkmale, Bedürfnisse, Heilung, Gene, Glaube).",
        "Things/DNDM/Console/DevilConsole", legacy="Console_enabled")
group("Pages", "Seiten")
for i, (sub, en, de, en_d, de_d) in enumerate([
        ("Status", "Status page", "Seite Status", "Needs, mood, skills and the other status edits.", "Bedürfnisse, Stimmung, Fertigkeiten und die übrigen Status-Änderungen."),
        ("Resurrect", "Resurrection", "Wiederbelebung", "Bringing the dead back from the console.", "Tote an der Konsole zurückholen."),
        ("Genes", "Genes page (Biotech)", "Seite Gene (Biotech)", "Genes and xenotype edits.", "Gene und Xenotyp bearbeiten."),
        ("Faith", "Faith page (Ideology)", "Seite Glaube (Ideology)", "Ideoligion and certainty edits.", "Ideologie und Glauben bearbeiten."),
        ("Royalty", "Royalty page (Royalty)", "Seite Adel (Royalty)", "Titles, honor, psylink and psycasts.", "Titel, Ehre, Psylink und Psy-Fähigkeiten."),
        ("Anomaly", "Anomaly page (Anomaly)", "Seite Anomaly (Anomaly)", "Mutants, ghouls and the other Anomaly edits.", "Mutanten, Ghule und die übrigen Anomaly-Änderungen.")]):
    b("on[%d]" % i, "Console_on_" + sub, en, "On: the console window shows this page. " + en_d,
      de, "An: Das Konsolenfenster zeigt diese Seite. " + de_d)
group("Reach", "Reichweite")
row("F", "radius", "Console_radius", (0, 60), "Console reach (cells)",
    "Pawns within this many cells of the Devil's Console are listed (0 = only pawns standing on it).",
    "Reichweite der Konsole (Felder)", "Personen bis zu so vielen Feldern um die Teufels-Konsole stehen in der Liste (0 = nur wer darauf steht).", "step=1")
row("F", "pocketRadius", "Console_pocketRadius", (0, 30), "Pocket Console reach (cells)",
    "The same for the Pocket Console.", "Reichweite der Taschenkonsole (Felder)", "Dasselbe für die Taschenkonsole.", "step=1")
b("mapWide", "Console_mapWide", "List every pawn of the map",
  "Ignores the reach and lists every pawn on the map.",
  "Jede Person der Karte listen", "Ignoriert die Reichweite und listet jede Person auf der Karte.")
b("allowStrangers", "Console_allowStrangers", "Strangers can be edited too",
  "Visitors, traders, raiders and wild animals can be edited; off = colonists, prisoners, slaves and colony animals and mechs only.",
  "Fremde lassen sich auch bearbeiten", "Besucher, Händler, Angreifer und wilde Tiere lassen sich bearbeiten; aus = nur Kolonist:innen, Gefangene, Sklav:innen und Tiere und Mechs der Kolonie.")
group("Window", "Fenster")
b("pauseWhileOpen", "Console_pauseWhileOpen", "Pause while the console is open",
  "The game pauses while the console window is open.",
  "Pause, solange die Konsole offen ist", "Das Spiel pausiert, solange das Konsolenfenster offen ist.", "global")
b("confirmFinal", "Console_confirmFinal", "Ask before steps that cannot be undone",
  "Recruiting, changing a faction, resurrecting, mutants and training ask once more.",
  "Vor endgültigen Schritten fragen", "Rekrutieren, Fraktion ändern, Wiederbeleben, Mutanten und Training fragen noch einmal nach.", "global")
row("I", "undoDepth", "Console_undoDepth", (1, 500), "Undo steps",
    "Undo steps kept while the window is open.", "Rückgängig-Schritte", "Rückgängig-Schritte, solange das Fenster offen ist.", "global", "nerd")
row("I", "ledgerMax", "Console_ledgerMax", (20, 5000), "Ledger lines per game",
    "Lines the console ledger keeps per game (oldest go first).", "Protokollzeilen pro Spiel", "Zeilen, die das Konsolen-Protokoll pro Spiel behält (die ältesten gehen zuerst).", "nerd", "step=10")

# =====================================================================================================================
section("genes", "GenesModule", "Genes & Mechs",
        "Gene printer, gene bank, xenogerm implanter, growth vat, band node, gestator, recharger and Devil's mechs without mechanitor (Biotech).",
        "Gene & Mechs", "Gendrucker, Genbank, Xenokeim-Implantierer, Wachstumskapsel, Bandknoten, Mech-Gestator, Mech-Ladestation und Teufels-Mechs ohne Mechanitor (Biotech).",
        "DNDM/Genes/Buildings/DevilGenePrinter", only="ludeon.rimworld.biotech", only_name="Biotech", legacy="Genes_enabled")
group("Buildings", "Gebäude")
for i, (fam, en, de) in enumerate([("GenePrinter", "Devil's Gene Printer", "Teufels-Gendrucker"), ("GeneBank", "Devil's Gene Bank", "Teufels-Genbank"),
                                   ("Implanter", "Devil's Xenogerm Implanter", "Teufels-Xenokeim-Implantierer"), ("GrowthVat", "Devil's Growth Vat", "Teufels-Wachstumskapsel"),
                                   ("BandNode", "Devil's Band Node", "Teufels-Bandknoten"), ("Gestator", "Devil's Gestator", "Teufels-Mech-Gestator"),
                                   ("Recharger", "Devil's Recharger", "Teufels-Ladestation")]):
    b("on[%d]" % i, "Genes_on_" + fam, en, "Shown in the architect menu; off hides it (built ones keep working).",
      de, "Im Architektenmenü sichtbar; aus blendet es aus (gebaute arbeiten weiter).")
group("Gene Printer", "Gendrucker")
b("printerArchite", "Genes_printerArchite", "Printer lists archite genes",
  "The printer can print archite genes as well.", "Drucker zeigt Archit-Gene", "Der Drucker kann auch Archit-Gene drucken.")
b("printerDevils", "Genes_printerDevils", "Printer lists Devil's genes",
  "The printer offers this mod's own cheat genes; they never appear on NPCs.",
  "Drucker zeigt Teufels-Gene", "Der Drucker bietet die eigenen Schummel-Gene dieser Mod an; sie tauchen nie bei NPCs auf.")
b("printerIntoBank", "Genes_printerIntoBank", "Printed packs go into a gene bank",
  "A printed genepack goes into a Devil's Gene Bank with room nearby instead of onto the floor.",
  "Gedruckte Packs kommen in eine Genbank", "Ein gedrucktes Genpaket kommt in eine Teufels-Genbank mit Platz in der Nähe statt auf den Boden.")
row("F", "printerBankRange", "Genes_printerBankRange", (1, 200), "Gene bank search radius (cells)",
    "How far the printer looks for a gene bank with room.", "Suchradius Genbank (Felder)", "Wie weit der Drucker nach einer Genbank mit Platz sucht.", "step=1")
group("Gene Bank", "Genbank")
for i in range(3):
    row("I", "bankCapacity[%d]" % i, "Genes_bankCapacity" + R[i], (1, 10000), "Packs per bank Mk. %s" % R[i],
        "Genepacks the Devil's Gene Bank Mk. %s holds." % R[i], "Pakete pro Bank Mk. %s" % R[i], "Genpakete, die die Teufels-Genbank Mk. %s fasst." % R[i], "hard=1,100000")
for i in range(3):
    row("I", "bankComplexity[%d]" % i, "Genes_bankComplexity" + R[i], (0, 1000), "Complexity per bank Mk. %s" % R[i],
        "Gene complexity a linked Devil's Gene Bank Mk. %s adds to a gene assembler." % R[i],
        "Komplexität pro Bank Mk. %s" % R[i], "Genkomplexität, die eine verbundene Teufels-Genbank Mk. %s einem Genkombinator hinzufügt." % R[i], "hard=0,100000")
b("bankWaiveArchite", "Genes_bankWaiveArchite", "Mk. III banks waive archite capsules",
  "Gene assemblers linked to a Mk. III bank need no archite capsules.",
  "Bank Mk. III erlässt Architkapseln", "Genkombinatoren mit einer verbundenen Bank Mk. III brauchen keine Architkapseln.")
group("Implanter and vat", "Implantierer und Tank")
row("F", "implanterRadius", "Genes_implanterRadius", (1, 50), "Implanter aura radius (cells)",
    "Range of the implanter's aura.", "Aura-Radius des Implantierers (Felder)", "Reichweite der Aura des Implantierers.", "step=1")
b("implanterAura", "Genes_implanterAura", "Implanter aura clears gene coma and regrowing",
  "Pawns in range lose xenogermination coma and gene regrowing at once.",
  "Implantierer-Aura beendet Genkoma und nachwachsende Gene", "Personen in Reichweite verlieren Xenokeimungskoma und nachwachsende Gene sofort.")
b("vatNoUpkeep", "Genes_vatNoUpkeep", "Growth vat needs no power or food",
  "The Devil's Growth Vat runs without power and nutrition.",
  "Wachstumskapsel braucht weder Strom noch Nahrung", "Die Teufels-Wachstumskapsel läuft ohne Strom und Nährstoffe.")
group("Mechs", "Mechs")
for i in range(3):
    row("I", "bandBonus[%d]" % i, "Genes_bandBonus" + R[i], (0, 1000), "Bandwidth per node Mk. %s" % R[i],
        "Mech bandwidth a Devil's Band Node Mk. %s adds." % R[i], "Bandbreite pro Knoten Mk. %s" % R[i], "Mech-Bandbreite, die ein Teufels-Bandknoten Mk. %s hinzufügt." % R[i], "hard=0,100000")
b("bandUnlimitedRange", "Genes_bandUnlimitedRange", "Map-wide mech command range",
  "A mechanitor with a Devil's Band Node can command mechs anywhere on the map.",
  "Mech-Befehle kartenweit", "Wer einen Teufels-Bandknoten hat, kann Mechs überall auf der Karte befehligen.")
b("gestatorAnyResearch", "Genes_gestatorAnyResearch", "Gestator makes every mech",
  "The Devil's Gestator builds every mech, researched or not.",
  "Mech-Gestator baut jeden Mech", "Der Teufels-Mech-Gestator baut jeden Mech, erforscht oder nicht.")
for i in range(3):
    row("F", "rechargerRadius[%d]" % i, "Genes_rechargerRadius" + R[i], (1, 999), "Recharger radius Mk. %s (999 = map)" % R[i],
        "Mechs within this many cells of the Devil's Recharger Mk. %s are recharged." % R[i],
        "Ladestation-Radius Mk. %s (999 = Karte)" % R[i], "Mechs bis zu so vielen Feldern um die Teufels-Ladestation Mk. %s werden geladen." % R[i], "step=1")
group("NPCs", "NPCs")
b("npcGenes", "Genes_npcGenes", "NPCs may get custom xenotypes with Devil's genes",
  "Off (default): NPC factions never generate pawns with this mod's cheat genes.",
  "NPCs dürfen Xenotypen mit Teufels-Genen bekommen", "Aus (Standard): NPC-Fraktionen erzeugen nie Personen mit den Schummel-Genen dieser Mod.")

# =====================================================================================================================
section("ideology", "IdeologyModule", "Faith",
        "Altar, lectern, scriptorium, reliquary, overseer post and hourglass (Ideology).",
        "Glaube", "Altar, Rednerpult, Skriptorium, Reliquienschrein, Aufseherposten und Sanduhr (Ideology).",
        "DNDM/Ideology/DevilAltar_MkIII", only="ludeon.rimworld.ideology", only_name="Ideology", legacy="Ideology_enabled")
group("Buildings", "Gebäude")
for i, (fam, en, de) in enumerate([("Altar", "Devil's Altar", "Teufels-Altar"), ("Lectern", "Devil's Lectern", "Teufels-Rednerpult"),
                                   ("Scriptorium", "Devil's Scriptorium", "Teufels-Skriptorium"), ("Reliquary", "Devil's Reliquary", "Teufels-Reliquienschrein"),
                                   ("Overseer", "Devil's Overseer Post", "Teufels-Aufseherposten"), ("Hourglass", "Devil's Hourglass", "Teufels-Sanduhr")]):
    b("on[%d]" % i, "Ideology_on_" + fam, en, "Shown in the architect menu; off hides it (built ones keep working).",
      de, "Im Architektenmenü sichtbar; aus blendet es aus (gebaute arbeiten weiter).")
group("Strength", "Stärke")
for i in range(3):
    row("F", "radius[%d]" % i, "Ideology_radius_Mk" + R[i], (0, 200), "Range Mk. %s (cells, 0 = map)" % R[i],
        "Range of the Mk. %s altar, overseer post and hourglass (0 = the whole map)." % R[i],
        "Reichweite Mk. %s (Felder, 0 = Karte)" % R[i], "Reichweite von Altar, Aufseherposten und Sanduhr Mk. %s (0 = die ganze Karte)." % R[i], "step=0.1")
for i in range(3):
    row("P", "certaintyPerDay[%d]" % i, "Ideology_certaintyPerDay_Mk" + R[i], (0, 1), "Altar Mk. %s: certainty per day" % R[i],
        "Certainty in your ideoligion the Mk. %s altar gives per day to pawns in range." % R[i],
        "Altar Mk. %s: Glaube pro Tag" % R[i], "Glauben an die eigene Ideologie, den der Altar Mk. %s Personen in Reichweite pro Tag gibt." % R[i], "step=0.01")
for i in range(3):
    row("P", "ritualBonus[%d]" % i, "Ideology_ritualBonus_Mk" + R[i], (0, 1), "Lectern Mk. %s: ritual quality bonus" % R[i],
        "Quality bonus of rituals held at the Mk. %s lectern." % R[i],
        "Rednerpult Mk. %s: Ritualqualität" % R[i], "Qualitätsbonus für Rituale am Rednerpult Mk. %s." % R[i], "step=0.01")
b("bestOutcomeAtMkIII", "Ideology_bestOutcomeAtMkIII", "Lectern Mk. III forces the best outcome",
  "Rituals at the Mk. III lectern always end with the best outcome.",
  "Rednerpult Mk. III erzwingt das beste Ergebnis", "Rituale am Rednerpult Mk. III enden immer mit dem besten Ergebnis.")
b("reformNoLimit", "Ideology_reformNoLimit", "Scriptorium: unlimited changes per reform",
  "With a Devil's Scriptorium a reform may change as many memes and precepts as you like.",
  "Skriptorium: unbegrenzte Änderungen pro Reform", "Mit einem Teufels-Skriptorium darf eine Reform beliebig viele Meme und Gebote ändern.")

# =====================================================================================================================
section("royalty", "RoyaltyModule", "Crown",
        "Notary, psylink font, majordomo and anima stone (Royalty).",
        "Krone", "Notar, Psylink-Quelle, Haushofmeister und Animastein (Royalty).",
        "DNDM/Royalty/DevilFont_MkIII", only="ludeon.rimworld.royalty", only_name="Royalty", legacy="Royalty_enabled")
group("Buildings", "Gebäude")
for i, (fam, en, de) in enumerate([("Notary", "Devil's Notary", "Teufels-Notar"), ("Font", "Devil's Psylink Font", "Teufels-Psylink-Quelle"),
                                   ("Majordomo", "Devil's Majordomo", "Teufels-Haushofmeister"), ("AnimaStone", "Devil's Anima Stone", "Teufels-Animastein")]):
    b("on[%d]" % i, "Royalty_on_" + fam, en, "Shown in the architect menu; off hides it (built ones keep working).",
      de, "Im Architektenmenü sichtbar; aus blendet es aus (gebaute arbeiten weiter).")
group("Strength", "Stärke")
for i in range(3):
    row("F", "radius[%d]" % i, "Royalty_radius_Mk" + R[i], (0, 200), "Range Mk. %s (cells, 0 = map)" % R[i],
        "Range of the Mk. %s font and majordomo (0 = the whole map)." % R[i],
        "Reichweite Mk. %s (Felder, 0 = Karte)" % R[i], "Reichweite von Quelle und Haushofmeister Mk. %s (0 = die ganze Karte)." % R[i], "step=0.1")
for i in range(3):
    row("P", "fontPerHour[%d]" % i, "Royalty_fontPerHour_Mk" + R[i], (0, 1), "Font Mk. %s: per hour" % R[i],
        "Share of neural heat removed and psyfocus added per hour by the Mk. %s font." % R[i],
        "Quelle Mk. %s: pro Stunde" % R[i], "Anteil neuraler Hitze, den die Quelle Mk. %s pro Stunde abbaut, und Psyfokus, den sie hinzufügt." % R[i], "step=0.01")
group("Notary", "Notar")
b("titleGrantsRewards", "Royalty_titleGrantsRewards", "Granting a title hands out its rewards",
  "A title granted at the Notary also gives the rewards the Empire would give.",
  "Titel verleihen gibt auch die Belohnungen", "Ein beim Notar verliehener Titel gibt auch die Belohnungen, die das Imperium geben würde.")
b("waiveApparelFood", "Royalty_waiveApparelFood", "Notary waives apparel and food demands",
  "While a Devil's Notary stands, your own nobles ask for no special apparel or food.",
  "Notar erlässt Kleidungs- und Essenswünsche", "Solange ein Teufels-Notar steht, verlangen deine eigenen Adligen keine besondere Kleidung und kein besonderes Essen.")
for i in range(3):
    row("I", "honorSteps[%d]" % i, "Royalty_honorStep%d" % (i + 1), (1, 1000), "Honor button %d" % (i + 1),
        "Honor one click of the Notary's honor button number %d gives." % (i + 1),
        "Ehre-Knopf %d" % (i + 1), "Ehre, die ein Klick auf den Ehre-Knopf %d des Notars gibt." % (i + 1), "hard=1,10000")

# =====================================================================================================================
section("gravship", "GravshipModule", "Gravship",
        "Thruster, fuel tank, field extender, flight computer, life support and grav anchor (Odyssey).",
        "Gravschiff", "Schubdüse, Treibstofftank, Gravfeld-Extender, Flugrechner, Lebenserhaltung und Gravanker (Odyssey).",
        "DNDM/Gravship/DevilFlightComputer", only="ludeon.rimworld.odyssey", only_name="Odyssey", legacy="Gravship_enabled")
group("Buildings", "Gebäude")
for i, (fam, en, de) in enumerate([("Thruster", "Devil's Thruster", "Teufels-Schubdüse"), ("FuelTank", "Devil's Fuel Tank", "Teufels-Treibstofftank"),
                                   ("FieldExtender", "Devil's Field Extender", "Teufels-Gravfeld-Extender"), ("FlightComputer", "Devil's Flight Computer", "Teufels-Flugrechner"),
                                   ("LifeSupport", "Devil's Life Support", "Teufels-Lebenserhaltung"), ("GravAnchor", "Devil's Grav Anchor", "Teufels-Gravanker")]):
    b("on[%d]" % i, "Gravship_on_" + fam, en, "Shown in the architect menu; off hides it (built ones keep working).",
      de, "Im Architektenmenü sichtbar; aus blendet es aus (gebaute arbeiten weiter).")
group("Flight", "Flug")
b("noCooldown", "Gravship_noCooldown", "Flight computer clears the launch cooldown",
  "A gravship with a Devil's Flight Computer can launch again at once.",
  "Flugrechner beendet die Startsperre", "Ein Gravschiff mit Teufels-Flugrechner kann sofort wieder starten.")
b("perfectFlight", "Gravship_perfectFlight", "Perfect flights",
  "Launch quality is always perfect and landings never go badly.",
  "Perfekte Flüge", "Die Startqualität ist immer perfekt, und Landungen gehen nie schief.")
group("Life support", "Lebenserhaltung")
b("breachProof", "Gravship_breachProof", "Life Support Mk. III ignores hull breaches",
  "Rooms with a Mk. III life support keep their air and temperature even with a hole in the hull.",
  "Lebenserhaltung Mk. III ignoriert Hüllenbrüche", "Räume mit Lebenserhaltung Mk. III behalten Luft und Temperatur, auch mit einem Loch in der Hülle.")
row("F", "tempMin", "Gravship_tempMin", (-50, 50), "Lowest temperature (°C)",
    "Life support keeps its rooms at least this warm.", "Niedrigste Temperatur (°C)", "Die Lebenserhaltung hält ihre Räume mindestens so warm.", "step=1", "hard=-50,50")
row("F", "tempMax", "Gravship_tempMax", (-50, 60), "Highest temperature (°C)",
    "Life support keeps its rooms at most this warm (never below the lowest temperature).", "Höchste Temperatur (°C)", "Die Lebenserhaltung hält ihre Räume höchstens so warm (nie unter der niedrigsten Temperatur).", "step=1", "hard=-50,60")

# =====================================================================================================================
section("anomaly", "AnomalyModule", "The Unknown",
        "Holding platform, warden, bioferrite and electro harvesters, research lectern, monolith dial, ritual focus and ghoul trough (Anomaly).",
        "Das Unbekannte", "Halteplattform, Wärter, Bioferrit- und Elektroernter, Forschungspult, Monolithregler, Ritualfokus und Ghultrog (Anomaly).",
        "DNDM/Anomaly/DevilHoldingPlatform_MkIII", only="ludeon.rimworld.anomaly", only_name="Anomaly", legacy="Anomaly_enabled")
group("Buildings", "Gebäude")
for i, (fam, en, de) in enumerate([("HoldingPlatform", "Devil's Holding Platform", "Teufels-Halteplattform"), ("Warden", "Devil's Warden", "Teufels-Wärter"),
                                   ("BioferriteHarvester", "Devil's Bioferrite Harvester", "Teufels-Bioferritkollektor"), ("Electroharvester", "Devil's Electroharvester", "Teufels-Elektrokollektor"),
                                   ("ResearchLectern", "Devil's Research Lectern", "Teufels-Forschungspult"), ("MonolithDial", "Devil's Monolith Dial", "Teufels-Monolithregler"),
                                   ("RitualFocus", "Devil's Ritual Focus", "Teufels-Ritualfokus"), ("GhoulTrough", "Devil's Ghoul Trough", "Teufels-Ghultrog")]):
    b("on[%d]" % i, "Anomaly_on_" + fam, en, "Shown in the architect menu; off hides it (built ones keep working).",
      de, "Im Architektenmenü sichtbar; aus blendet es aus (gebaute arbeiten weiter).")
group("Strength", "Stärke")
b("mk3Absolute", "Anomaly_mk3Absolute", "Mk. III platform holds absolutely",
  "Nothing ever escapes a Devil's Holding Platform Mk. III.",
  "Plattform Mk. III hält absolut", "Von einer Teufels-Halteplattform Mk. III entkommt nie etwas.")
b("noRitualCooldown", "Anomaly_noRitualCooldown", "Ritual focus clears psychic ritual cooldowns",
  "Psychic rituals at a Devil's Ritual Focus can be repeated at once.",
  "Ritualfokus beendet Ritual-Abklingzeiten", "Psyrituale an einem Teufels-Ritualfokus lassen sich sofort wiederholen.")
row("F", "electroWattsPerBodySize", "Anomaly_electroWattsPerBodySize", (0, 2000), "Electroharvester: W per body size",
    "Power per body size of a held entity, before the tier factor.",
    "Elektroernter: W je Körpergröße", "Leistung je Körpergröße eines gehaltenen Wesens, vor dem Stufenfaktor.", "step=10", "hard=0,100000")

# =====================================================================================================================
section("vef", "VEFModule", "Vanilla Expanded",
        "Devil's Tap for every VE pipe network and the War Totem (Vanilla Expanded Framework).",
        "Vanilla Expanded", "Teufels-Zapfhahn für jedes VE-Rohrnetz und das Kriegstotem (Vanilla Expanded Framework).",
        "DNDM/VEF/DevilTap", only="oskarpotocki.vanillafactionsexpanded.core", only_name="Vanilla Expanded Framework", legacy="VEF_enabled")
group("Buildings", "Gebäude")
b("tapOn", "VEF_on_Tap", "Devil's Tap", "Shown in the architect menu; off hides it (built ones keep working).",
  "Teufels-Zapfhahn", "Im Architektenmenü sichtbar; aus blendet ihn aus (gebaute arbeiten weiter).")
b("totemOn", "VEF_on_Totem", "Devil's War Totem", "Shown in the architect menu; off hides it (built ones keep working).",
  "Teufels-Kriegstotem", "Im Architektenmenü sichtbar; aus blendet es aus (gebaute arbeiten weiter).")
group("Tap", "Zapfhahn")
row("F", "tapSurplusPerDay", "VEF_tapSurplusPerDay", (0, 100000), "Surplus per day",
    "Units a tap adds per day on top of what its network uses.",
    "Überschuss pro Tag", "Einheiten, die ein Zapfhahn pro Tag zusätzlich zum Verbrauch seines Netzes liefert.", "step=100", "hard=0,1000000")
b("tapFeedsConverters", "VEF_tapFeedsConverters", "Also fill converters",
  "The tap also fills resource-to-item converters of its network.",
  "Auch Umwandler füllen", "Der Zapfhahn füllt auch die Ressource-zu-Gegenstand-Umwandler seines Netzes.")

section("miscrobots", "MiscRobotsModule", "Misc. Robots",
        "Devil's Robot Station: warranty for every bot of yours; Devil's Bots: ten invincible kinds, Mk. I to III, with free stations (Misc. Robots).",
        "Misc. Robots", "Teufels-Roboterstation: Garantie für jeden deiner Bots; Teufels-Bots: zehn unverwüstliche Arten, Mk. I bis III, mit Gratis-Stationen (Misc. Robots).",
        "DNDM/MiscRobots/DevilRobotStation", only="haplo.miscellaneous.robots", only_name="Misc. Robots", legacy="MiscRobots_enabled")
group("Robot Station", "Roboterstation")
b("topUpBattery", "MiscRobots_topUpBattery", "Bot battery stays full",
  "Every bot of yours is topped up to 100 % at each pulse.",
  "Bot-Batterie bleibt voll", "Jeder deiner Bots wird bei jedem Impuls auf 100 % geladen.")
row("F", "healPerPulse", "MiscRobots_healPerPulse", (0, 100), "Repair per pulse",
    "Wound severity healed per bot every 250 ticks.", "Reparatur pro Impuls", "Wundschwere, die pro Bot alle 250 Ticks heilt.", "step=0.5", "hard=0,1000")

section("dbh", "DBHModule", "Dubs Bad Hygiene",
        "Devil's Water Tower and Hygiene Aura (Dubs Bad Hygiene).",
        "Dubs Bad Hygiene", "Teufels-Wasserturm und Hygieneaura (Dubs Bad Hygiene).",
        "DNDM/DBH/DevilWaterTower", only="dubwise.dubsbadhygiene", only_name="Dubs Bad Hygiene", legacy="DBH_enabled")
group("Buildings", "Gebäude")
b("towerOn", "DBH_on_Tower", "Devil's Water Tower", "Shown in the architect menu; off hides it (built ones keep working).",
  "Teufels-Wasserturm", "Im Architektenmenü sichtbar; aus blendet ihn aus (gebaute arbeiten weiter).")
b("auraOn", "DBH_on_Aura", "Devil's Hygiene Aura", "Shown in the architect menu; off hides it (built ones keep working).",
  "Teufels-Hygieneaura", "Im Architektenmenü sichtbar; aus blendet sie aus (gebaute arbeiten weiter).")
group("Water Tower", "Wasserturm")
b("towerHotWater", "DBH_towerHotWater", "Hot water tanks stay full",
  "Hot water tanks on the tower's network stay at 100 %.", "Warmwassertanks bleiben voll", "Warmwassertanks im Netz des Turms bleiben bei 100 %.")
b("towerCleanNet", "DBH_towerCleanNet", "Clean water for the whole network",
  "All water towers of the network count as treated at once.", "Sauberes Wasser fürs ganze Netz", "Alle Wassertürme des Netzes gelten sofort als aufbereitet.")
group("Hygiene Aura", "Hygieneaura")
b("auraHygiene", "DBH_auraHygiene", "Fills hygiene", "The aura fills the hygiene need.", "Füllt Hygiene", "Die Aura füllt das Bedürfnis Hygiene.")
b("auraBladder", "DBH_auraBladder", "Fills bladder", "The aura empties the bladder need.", "Füllt Blase", "Die Aura leert das Bedürfnis Blase.")
b("auraThirst", "DBH_auraThirst", "Fills thirst", "The aura fills thirst (only with DBH's thirst option on).", "Füllt Durst", "Die Aura stillt Durst (nur mit eingeschalteter Durst-Option von DBH).")
b("auraPrisoners", "DBH_auraPrisoners", "Also prisoners", "Prisoners in range are covered too.", "Auch Gefangene", "Gefangene in Reichweite werden auch versorgt.")

section("vpe", "VPEModule", "Psycasts Expanded",
        "Devil's Psycaster Shrine: levels, points and paths for Vanilla Psycasts Expanded.",
        "Psycasts Expanded", "Teufels-Psycasterschrein: Stufen, Punkte und Pfade für Vanilla Psycasts Expanded.",
        "DNDM/VPE/DevilPsycasterShrine_MkIII", only="vanillaexpanded.vpsycastse", only_name="Vanilla Psycasts Expanded", legacy="VPE_enabled")
group("Psycaster Shrine", "Psycasterschrein")
b("xpAura", "VPE_xpAura", "Experience aura",
  "Psycasters near the shrine gain psycast experience every hour.", "Erfahrungsaura", "Psywirker am Schrein gewinnen jede Stunde Psycast-Erfahrung.")
b("pathsIgnoreRequirements", "VPE_pathsIgnoreRequirements", "\"Unlock paths\" ignores requirements",
  "Off (default): paths locked by their own requirements stay locked; on: every path can be unlocked.",
  "„Pfade freischalten“ ignoriert Voraussetzungen", "Aus (Standard): Pfade mit eigenen Voraussetzungen bleiben gesperrt; an: Jeder Pfad lässt sich freischalten.")
b("levelLetters", "VPE_levelLetters", "Letters for shrine levels",
  "Shows VPE's level-up letters for levels the shrine grants.", "Briefe bei Schrein-Stufen", "Zeigt die Stufen-Briefe von VPE für Stufen, die der Schrein gibt.", "global")

section("rimefeller", "RimefellerModule", "Rimefeller",
        "Devil's Wellhead and Fuel Tank that never run dry (Rimefeller).",
        "Rimefeller", "Teufels-Bohrkopf und -Treibstofftank, die nie leer werden (Rimefeller).",
        "DNDM/Rimefeller/DevilWellhead", only="dubwise.rimefeller", only_name="Rimefeller", legacy="Rimefeller_enabled")
group("Oil rig", "Ölanlage")
row("I", "refillTicks", "Rimefeller_refillTicks", (1, 2500), "Refill interval (ticks)",
    "How often the wellhead and the tank are refilled.", "Nachfüll-Intervall (Ticks)", "Wie oft Bohrkopf und Tank aufgefüllt werden.", "nerd")

section("rimatomics", "RimatomicsModule", "Rimatomics",
        "Devil's Reactor Warden: no meltdown, endless fuel, self-repairing cores (Rimatomics).",
        "Rimatomics", "Teufels-Reaktorwächter: keine Kernschmelze, endloser Brennstoff, sich selbst reparierende Kerne (Rimatomics).",
        "DNDM/Rimatomics/DevilReactorWarden", only="dubwise.rimatomics", only_name="Rimatomics", legacy="Rimatomics_enabled")
group("Reactor Warden", "Reaktorwächter")
b("capTemperature", "Rimatomics_capTemperature", "Cap the reactor temperature",
  "Reactors watched by the warden never overheat.", "Reaktortemperatur deckeln", "Reaktoren unter dem Wächter überhitzen nie.")
b("endlessFuel", "Rimatomics_endlessFuel", "Endless fuel", "Fuel rods stay at 100 %.", "Endloser Brennstoff", "Brennstäbe bleiben bei 100 %.")
b("repairCores", "Rimatomics_repairCores", "Repair damaged cores", "Damaged reactor cores are back to full hit points within seconds.", "Beschädigte Kerne reparieren", "Beschädigte Reaktorkerne sind in Sekunden wieder heil.")

section("vehicles", "VehiclesModule", "Vehicles",
        "Devil's Motor Pool: refuels and repairs your vehicles (Vehicle Framework).",
        "Fahrzeuge", "Teufels-Fuhrpark: tankt und repariert deine Fahrzeuge (Vehicle Framework).",
        "DNDM/Vehicles/DevilMotorPool", only="smashphil.vehicleframework", only_name="Vehicle Framework", legacy="Vehicles_enabled")
group("Motor Pool", "Fuhrpark")
b("refuel", "Vehicles_refuel", "Refuel vehicles", "Vehicles on the map get a full tank.", "Fahrzeuge betanken", "Fahrzeuge auf der Karte bekommen einen vollen Tank.")
b("repair", "Vehicles_repair", "Repair vehicles", "Vehicle parts on the map are repaired to 100 %.", "Fahrzeuge reparieren", "Fahrzeugteile auf der Karte werden auf 100 % repariert.")

section("androids", "AndroidsModule", "Androids",
        "Devil's Android Bay: power, memory and repairs for your androids (Vanilla Races Expanded - Android).",
        "Androiden", "Teufels-Androidenbucht: Energie, Speicher und Reparaturen für deine Androiden (Vanilla Races Expanded - Android).",
        "DNDM/Androids/DevilAndroidBay", only="vanillaracesexpanded.android", only_name="VRE - Android", legacy="Androids_enabled")
group("Android Bay", "Androidenbucht")
b("fillMemory", "Androids_fillMemory", "Fill memory space", "Androids get their memory space back to 100 %.", "Speicher füllen", "Androiden bekommen ihren Speicherplatz auf 100 % zurück.")
b("cureNeutroloss", "Androids_cureNeutroloss", "Cure neutroloss", "Neutroloss is removed.", "Neutroverlust heilen", "Neutroverlust wird entfernt.")
row("F", "healPerPulse", "Androids_healPerPulse", (0, 100), "Repair per pulse",
    "Wound severity healed per android every 250 ticks.", "Reparatur pro Impuls", "Wundschwere, die pro Android alle 250 Ticks heilt.", "step=0.5", "hard=0,1000")

# =====================================================================================================================
# Presets (only the Mk. factors: they decide how strong the mod feels; everything else is a choice per area)
PRESETS = [
    dict(id="subtle", en="Subtle", de="Dezent",
         en_desc="Mk. I / II / III at x1.5 / x3 / x10: still cheating, but you can look people in the eye.",
         de_desc="Mk. I / II / III mal 1,5 / 3 / 10: immer noch geschummelt, aber man kann den Leuten in die Augen sehen.",
         values={"dndm.tierFactor1": 1.5, "dndm.tierFactor2": 3, "dndm.tierFactor3": 10}),
    dict(id="generous", en="Generous", de="Großzügig",
         en_desc="Mk. I / II / III at x3 / x10 / x100: the default.",
         de_desc="Mk. I / II / III mal 3 / 10 / 100: der Standard.",
         values={"dndm.tierFactor1": 3, "dndm.tierFactor2": 10, "dndm.tierFactor3": 100}),
    dict(id="absurd", en="Absurd", de="Absurd",
         en_desc="Mk. I / II / III at x10 / x100 / x1000: physics files a complaint.",
         de_desc="Mk. I / II / III mal 10 / 100 / 1000: Die Physik reicht Beschwerde ein.",
         values={"dndm.tierFactor1": 10, "dndm.tierFactor2": 100, "dndm.tierFactor3": 1000}),
]

COMPAT = [
    dict(name="Hearth & Harbor", pid="juliusberger00.hearthharbor",
         en="Adds the Hospitality area: Devil's Concierge, ATM, Croupier and Critic.",
         de="Fügt den Bereich Gastlichkeit hinzu: Teufels-Concierge, -Geldautomat, -Croupier und -Kritiker."),
    dict(name="Vanilla Expanded Framework", pid="oskarpotocki.vanillafactionsexpanded.core",
         en="Adds the Devil's Tap (every VE pipe network) and the War Totem.",
         de="Fügt den Teufels-Zapfhahn (jedes VE-Rohrnetz) und das Kriegstotem hinzu."),
    dict(name="Misc. Robots", pid="haplo.miscellaneous.robots",
         en="Adds the Devil's Robot Station (Misc. Robots++ bots included).",
         de="Fügt die Teufels-Roboterstation hinzu (auch für Bots aus Misc. Robots++)."),
    dict(name="Dubs Bad Hygiene", pid="dubwise.dubsbadhygiene",
         en="Adds the Devil's Water Tower and Hygiene Aura.",
         de="Fügt den Teufels-Wasserturm und die Hygieneaura hinzu."),
    dict(name="Vanilla Psycasts Expanded", pid="vanillaexpanded.vpsycastse",
         en="Adds the Devil's Psycaster Shrine (levels, points, paths, experience aura).",
         de="Fügt den Teufels-Psycasterschrein hinzu (Stufen, Punkte, Pfade, Erfahrungsaura)."),
    dict(name="Rimefeller", pid="dubwise.rimefeller",
         en="Adds the Devil's Wellhead and Fuel Tank.",
         de="Fügt den Teufels-Bohrkopf und -Treibstofftank hinzu."),
    dict(name="Rimatomics", pid="dubwise.rimatomics",
         en="Adds the Devil's Reactor Warden.",
         de="Fügt den Teufels-Reaktorwächter hinzu."),
    dict(name="Vehicle Framework", pid="smashphil.vehicleframework",
         en="Adds the Devil's Motor Pool.",
         de="Fügt den Teufels-Fuhrpark hinzu."),
    dict(name="Vanilla Races Expanded - Android", pid="vanillaracesexpanded.android",
         en="Adds the Devil's Android Bay.",
         de="Fügt die Teufels-Androidenbucht hinzu."),
    dict(name="Nice Bill Tab", pid="andromeda.nicebilltab",
         en="The Creator's bill tab keeps its own fixed size, so Nice Bill Tab cannot stretch it.",
         de="Der Auftrags-Reiter des Schöpfers behält seine feste Größe, Nice Bill Tab kann ihn also nicht strecken."),
]

PAGES = [
    dict(id="creatormods", en="Creator: mods", de="Schöpfer: Mods", draw="DNDMPages.DrawCreatorMods", section="replicator", order=200,
         icon="Things/DNDM/Production/DevilCreator_MkIII_south", globalpage=True),
    dict(id="productionmods", en="Production: mods", de="Produktion: Mods", draw="DNDMPages.DrawProductionMods", section="production", order=210,
         icon="Things/DNDM/Production/DevilCreator_MkI_south", globalpage=True),
    dict(id="zerobuildmods", en="Zero Build: mods", de="Zero Build: Mods", draw="DNDMPages.DrawZeroBuildMods", section="zerobuild", order=220,
         icon="Things/DNDM/Walls/Icons/DevilEverlastingWall_MenuIcon", globalpage=True),
]

ENUMS = {
    "QualityCategory": [("Awful", "Awful", "Schrecklich"), ("Poor", "Poor", "Schlecht"), ("Normal", "Normal", "Normal"),
                        ("Good", "Good", "Gut"), ("Excellent", "Excellent", "Exzellent"), ("Masterwork", "Masterwork", "Meisterwerk"),
                        ("Legendary", "Legendary", "Legendär")],
    "DNDMIngredientMode": [("Vanilla", "Leave them alone", "Unverändert lassen"), ("OneUnit", "One unit of one ingredient", "Eine Einheit einer Zutat"),
                           ("None", "No ingredients at all", "Gar keine Zutaten")],
}

# keys of registrations made in code (DNDMSettingsSetup / KitInfo), so the generated files hold every key kit.defs asks for
EXTRA_KEYS = [
    ("FirstStartPitch",
     "Cheat buildings in their own \"Devil's\" architect tab. Pick how strong Mk. I / II / III are; every area can be switched off later in Mod settings.",
     "Cheat-Gebäude in einem eigenen Architekt-Reiter „Teufelskram“. Wähle, wie stark Mk. I / II / III sind; jeder Bereich lässt sich später in den Mod-Einstellungen ausschalten."),
    ("Page.removal", "Remove the mod", "Mod entfernen"),
]

# =====================================================================================================================
# 2.x areas, one file each: tools/settings/parts/<area>.py (sections, rows, presets, compat entries, extra keys). They run here,
# in name order, with this module's globals (section, group, row, nrow, nb, b, PRESETS, COMPAT, EXTRA_KEYS, ENUMS, R ...).
import glob as _glob, os as _os
for _f in sorted(_glob.glob(_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), "parts", "*.py"))):
    exec(compile(open(_f, encoding="utf-8").read(), _f, "exec"), globals())

GROUP_OF = {
    "production": "rules", "zerobuild": "rules",
    "light": "devil", "floors": "devil", "walls": "devil", "furniture": "devil", "power": "devil", "temperature": "devil",
    "defense": "devil", "extras": "devil", "replicator": "devil", "console": "devil",
    "genes": "devildlc", "ideology": "devildlc", "royalty": "devildlc", "gravship": "devildlc", "anomaly": "devildlc",
    "hospitality": "devilmods", "vef": "devilmods", "miscrobots": "devilmods", "dbh": "devilmods", "vpe": "devilmods",
    "rimefeller": "devilmods", "rimatomics": "devilmods", "vehicles": "devilmods", "androids": "devilmods",
}
for _sec in SECTIONS:
    if not _sec.get("group"): _sec["group"] = GROUP_OF.get(_sec["id"])
    if _sec["group"] not in SECTION_GROUPS:
        raise SystemExit("section %s has no known group (%r)" % (_sec["id"], _sec["group"]))
