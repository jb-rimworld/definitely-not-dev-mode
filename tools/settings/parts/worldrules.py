# Settings of the area WorldRules (Definitely Not Dev Mode 2.1). Runs inside tools/settings/spec.py (see the end of that file).
# Section first, then one group(...) per family with its rows. New keys: "dndm.worldrules<Name>" (nrow / nb set the key).
section('worldrules', 'WorldRulesModule', 'World rules',
        'Global factors without any building: work, yields, research, learning, damage, healing, needs, mood, raids and prices. Each one goes both ways, so the game gets easier or harder.',
        'Weltregeln', 'Globale Faktoren ganz ohne Gebäude: Arbeit, Erträge, Forschung, Lernen, Schaden, Heilung, Bedürfnisse, Stimmung, Raids und Preise. Jeder geht in beide Richtungen, das Spiel wird also leichter oder schwerer.',
        'Things/DNDM/WorldRules/AreaIcon', off=True, group='rules')


def _wr(field, name, rng, en, en_desc, de, de_desc, kind="L", *flags):
    nrow(kind, field, "dndm.worldrules" + name, rng, en, en_desc, de, de_desc, *flags)


_FACTOR = (0.05, 20)
_BOTH_EN = " 1 = vanilla, above 1 more, below 1 less."
_BOTH_DE = " 1 = Vanilla, über 1 mehr, unter 1 weniger."

group("World rules: work and output", "Weltregeln: Arbeit und Ertrag")
_wr("workSpeed", "WorkSpeed", _FACTOR, "Work speed",
    "How fast your colonists and slaves work at everything (the global work speed stat)." + _BOTH_EN,
    "Arbeitstempo", "Wie schnell deine Kolonisten und Sklaven bei allem arbeiten (der globale Arbeitstempo-Wert)." + _BOTH_DE)
_wr("researchSpeed", "ResearchSpeed", _FACTOR, "Research speed",
    "How fast your colonists research." + _BOTH_EN,
    "Forschungstempo", "Wie schnell deine Kolonisten forschen." + _BOTH_DE)
_wr("learningSpeed", "LearningSpeed", _FACTOR, "Learning speed",
    "How fast your colonists gain skill experience (the global learning factor)." + _BOTH_EN,
    "Lerntempo", "Wie schnell deine Kolonisten Fertigkeitserfahrung sammeln (der globale Lernfaktor)." + _BOTH_DE)
_wr("miningYield", "MiningYield", _FACTOR, "Mining yield",
    "How much ore your colonists get out of the rock." + _BOTH_EN,
    "Bergbau-Ertrag", "Wie viel Erz deine Kolonisten aus dem Fels holen." + _BOTH_DE)
_wr("harvestYield", "HarvestYield", _FACTOR, "Plant harvest yield",
    "How much your colonists get from every harvest." + _BOTH_EN,
    "Ernte-Ertrag", "Wie viel deine Kolonisten bei jeder Ernte bekommen." + _BOTH_DE)
_wr("butcheryYield", "ButcheryYield", _FACTOR, "Butchery yield",
    "How much meat and material your colonists get from butchering (flesh and mechanoids)." + _BOTH_EN,
    "Schlacht-Ertrag", "Wie viel Fleisch und Material deine Kolonisten beim Schlachten bekommen (Fleisch und Mechanoiden)." + _BOTH_DE)
_wr("buildSpeed", "BuildSpeed", _FACTOR, "Construction speed",
    "How fast your colonists build and deconstruct." + _BOTH_EN,
    "Baugeschwindigkeit", "Wie schnell deine Kolonisten bauen und abbauen." + _BOTH_DE)

group("World rules: body and health", "Weltregeln: Körper und Gesundheit")
_wr("moveSpeed", "MoveSpeed", _FACTOR, "Move speed",
    "How fast your colonists walk." + _BOTH_EN,
    "Lauftempo", "Wie schnell deine Kolonisten laufen." + _BOTH_DE)
_wr("damageColonists", "DamageColonists", _FACTOR, "Damage taken by colonists",
    "How much damage your colonists take from every hit. Below 1 they are tougher, above 1 more fragile.",
    "Schaden an Kolonisten", "Wie viel Schaden deine Kolonisten bei jedem Treffer nehmen. Unter 1 sind sie zäher, über 1 zerbrechlicher.")
_wr("damageEnemies", "DamageEnemies", _FACTOR, "Damage taken by enemies",
    "How much damage hostile pawns take from every hit (raiders, manhunters, mechanoids). Above 1 they fall faster, below 1 they stay up.",
    "Schaden an Feinden", "Wie viel Schaden feindliche Wesen bei jedem Treffer nehmen (Plünderer, Rasende, Mechanoiden). Über 1 fallen sie schneller, unter 1 bleiben sie stehen.")
_wr("healSpeed", "HealSpeed", _FACTOR, "Healing speed",
    "How fast your colonists' wounds heal on their own." + _BOTH_EN,
    "Heiltempo", "Wie schnell die Wunden deiner Kolonisten von selbst heilen." + _BOTH_DE)
_wr("immunityGain", "ImmunityGain", _FACTOR, "Immunity gain",
    "How fast your colonists build up immunity against diseases." + _BOTH_EN,
    "Immunitätsaufbau", "Wie schnell deine Kolonisten Immunität gegen Krankheiten aufbauen." + _BOTH_DE)
_wr("painTolerance", "PainTolerance", _FACTOR, "Pain tolerance",
    "How much pain your colonists can take before they go down (the pain shock threshold). Below 1 they fold earlier.",
    "Schmerztoleranz", "Wie viel Schmerz deine Kolonisten aushalten, bevor sie umkippen (die Schmerzschock-Schwelle). Unter 1 klappen sie früher zusammen.")

group("World rules: needs", "Weltregeln: Bedürfnisse")
_wr("hungerRate", "HungerRate", _FACTOR, "Hunger rate",
    "How fast your colonists get hungry. Above 1 they eat more, below 1 less.",
    "Hungerrate", "Wie schnell deine Kolonisten hungrig werden. Über 1 essen sie mehr, unter 1 weniger.")
_wr("restFallRate", "RestFallRate", _FACTOR, "Tiredness rate",
    "How fast your colonists get tired. Above 1 they need more sleep, below 1 less.",
    "Müdigkeitsrate", "Wie schnell deine Kolonisten müde werden. Über 1 brauchen sie mehr Schlaf, unter 1 weniger.")
_wr("joyFallRate", "JoyFallRate", _FACTOR, "Boredom rate",
    "How fast your colonists' recreation runs out. Above 1 they need more fun, below 1 less.",
    "Langeweile-Rate", "Wie schnell die Erholung deiner Kolonisten zur Neige geht. Über 1 brauchen sie mehr Spaß, unter 1 weniger.")

group("World rules: mind", "Weltregeln: Psyche")
_wr("moodOffset", "MoodOffset", (-50, 50), "Mood offset",
    "A flat mood bonus (or malus) for every colonist, shown as one thought called \"World rules\". 10 means +10 mood points, 0 does nothing.",
    "Stimmungs-Zuschlag", "Ein fester Stimmungs-Bonus (oder -Malus) für jeden Kolonisten, als ein Gedanke namens „Weltregeln“ sichtbar. 10 heißt +10 Stimmungspunkte, 0 tut nichts.",
    "F", "step=1", "hard=-100,100")
_wr("breakOffset", "BreakOffset", (-0.3, 0.3), "Mental break threshold offset",
    "Added to the mood at which a colonist breaks down (0.05 = 5 mood points). Negative: they hold out longer; positive: they snap earlier. 0 does nothing.",
    "Zusammenbruch-Schwelle verschieben", "Wird zu der Stimmung addiert, bei der ein Kolonist zusammenbricht (0,05 = 5 Stimmungspunkte). Negativ: Sie halten länger durch; positiv: Sie platzen früher. 0 tut nichts.",
    "F", "step=0.01", "hard=-1,1")

group("World rules: world and trade", "Weltregeln: Welt und Handel")
_wr("threatPoints", "ThreatPoints", _FACTOR, "Threat points",
    "Multiplies the points of every raid and other threat on every map. Above 1 bigger raids, below 1 smaller ones; the Angel's Herald and the Devil's Peace Pipe multiply on top.",
    "Bedrohungspunkte", "Multipliziert die Punkte jedes Raids und jeder anderen Bedrohung auf jeder Karte. Über 1 größere Raids, unter 1 kleinere; der Engels-Herold und die Teufels-Friedenspfeife multiplizieren obendrauf.")
_wr("plantGrowth", "PlantGrowth", _FACTOR, "Plant growth speed",
    "How fast every plant grows, wild and sown." + _BOTH_EN,
    "Pflanzenwachstum", "Wie schnell jede Pflanze wächst, wilde und gesäte." + _BOTH_DE)
_wr("buyPrice", "BuyPrice", _FACTOR, "Buy price",
    "What traders charge you (silver itself never changes). Below 1 cheaper, above 1 dearer.",
    "Kaufpreis", "Was Händler dir berechnen (Silber selbst ändert sich nie). Unter 1 billiger, über 1 teurer.")
_wr("sellPrice", "SellPrice", _FACTOR, "Sell price",
    "What traders pay you (silver itself never changes). Above 1 you earn more, below 1 less.",
    "Verkaufspreis", "Was Händler dir zahlen (Silber selbst ändert sich nie). Über 1 verdienst du mehr, unter 1 weniger.")
_wr("foodRot", "FoodRot", _FACTOR, "Food rot speed",
    "How fast meals, raw food and eggs spoil (corpses are not affected). Above 1 they rot sooner, below 1 later.",
    "Verderb-Tempo", "Wie schnell Mahlzeiten, rohes Essen und Eier verderben (Leichen nicht). Über 1 faulen sie früher, unter 1 später.")


def _preset(pid, en, de, en_desc, de_desc, vals):
    PRESETS.append(dict(id=pid, en=en, de=de, en_desc=en_desc, de_desc=de_desc,
                        values={"dndm.worldrules" + k: v for k, v in vals.items()}))


_ALL1 = dict(WorkSpeed=1, ResearchSpeed=1, LearningSpeed=1, MiningYield=1, HarvestYield=1, ButcheryYield=1, BuildSpeed=1,
             MoveSpeed=1, DamageColonists=1, DamageEnemies=1, HealSpeed=1, ImmunityGain=1, PainTolerance=1,
             HungerRate=1, RestFallRate=1, JoyFallRate=1, MoodOffset=0, BreakOffset=0,
             ThreatPoints=1, PlantGrowth=1, BuyPrice=1, SellPrice=1, FoodRot=1)


def _mix(**kw):
    d = dict(_ALL1)
    d.update(kw)
    return d


_preset("worldeasier", "World rules: easier", "Weltregeln: leichter",
        "Everything a colony gets runs about 1.5 times better, everything that bites about a third less (only the world rule values; the switch itself stays as it is).",
        "Alles, was eine Kolonie bekommt, läuft etwa 1,5-mal besser, alles, was beißt, etwa ein Drittel weniger (nur die Weltregel-Werte; der Schalter selbst bleibt, wie er ist).",
        _mix(WorkSpeed=1.5, ResearchSpeed=1.5, LearningSpeed=1.5, MiningYield=1.5, HarvestYield=1.5, ButcheryYield=1.5, BuildSpeed=1.5,
             DamageColonists=0.67, DamageEnemies=1.5, HealSpeed=1.5, ImmunityGain=1.5, PainTolerance=1.5,
             HungerRate=0.67, RestFallRate=0.67, JoyFallRate=0.67, MoodOffset=5, BreakOffset=-0.05,
             ThreatPoints=0.67, PlantGrowth=1.5, BuyPrice=0.67, SellPrice=1.5, FoodRot=0.67))
_preset("worldintended", "World rules: as intended", "Weltregeln: wie gedacht",
        "Every world rule back to 1 (offsets to 0): the game as it ships.",
        "Jede Weltregel zurück auf 1 (Verschiebungen auf 0): das Spiel, wie es ausgeliefert wird.",
        _mix())
_preset("worldharder", "World rules: harder", "Weltregeln: schwerer",
        "Everything a colony gets runs about a third worse, everything that bites about 1.5 times more.",
        "Alles, was eine Kolonie bekommt, läuft etwa ein Drittel schlechter, alles, was beißt, etwa 1,5-mal stärker.",
        _mix(WorkSpeed=0.67, ResearchSpeed=0.67, LearningSpeed=0.67, MiningYield=0.67, HarvestYield=0.67, ButcheryYield=0.67, BuildSpeed=0.67,
             DamageColonists=1.5, DamageEnemies=0.67, HealSpeed=0.67, ImmunityGain=0.67, PainTolerance=0.67,
             HungerRate=1.5, RestFallRate=1.5, JoyFallRate=1.5, MoodOffset=-5, BreakOffset=0.05,
             ThreatPoints=1.5, PlantGrowth=0.67, BuyPrice=1.5, SellPrice=0.67, FoodRot=1.5))
_preset("worldbrutal", "World rules: brutal", "Weltregeln: brutal",
        "Half the output, double the damage, double the hunger, 2.5 times the raids. The Angels call it a pleasant afternoon.",
        "Halber Ertrag, doppelter Schaden, doppelter Hunger, 2,5-fache Raids. Die Engel nennen das einen netten Nachmittag.",
        _mix(WorkSpeed=0.5, ResearchSpeed=0.5, LearningSpeed=0.5, MiningYield=0.5, HarvestYield=0.5, ButcheryYield=0.5, BuildSpeed=0.5,
             MoveSpeed=0.8, DamageColonists=2, DamageEnemies=0.5, HealSpeed=0.5, ImmunityGain=0.5, PainTolerance=0.5,
             HungerRate=2, RestFallRate=2, JoyFallRate=2, MoodOffset=-10, BreakOffset=0.1,
             ThreatPoints=2.5, PlantGrowth=0.5, BuyPrice=2, SellPrice=0.5, FoodRot=3))
