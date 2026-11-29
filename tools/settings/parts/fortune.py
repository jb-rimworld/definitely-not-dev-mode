# Settings of the area Fortune (Definitely Not Dev Mode 2.1). Runs inside tools/settings/spec.py (see the end of that file).
# Section first, then one group(...) per family with its rows. New keys: "dndm.fortune<Name>" (nrow / nb set the key).
section('fortune', 'FortuneModule', 'Fortune',
        "Devil's luck on demand: good events whenever you like, kinder skies, smaller raids.",
        'Glück', 'Teufelsglück auf Bestellung: gute Ereignisse, wann du willst, freundlicherer Himmel, kleinere Raids.',
        'Things/DNDM/Fortune/AreaIcon', group='devil')
group("Devil's buildings: fortune", "Teufels-Gebäude: Glück")
for i, (fam, en, de) in enumerate([("FortuneAltar", "Devil's Fortune Altar", "Teufels-Glücksaltar"),
                                   ("SkyAltar", "Devil's Sky Altar", "Teufels-Himmelsaltar"),
                                   ("PeacePipe", "Devil's Peace Pipe", "Teufels-Friedenspfeife")]):
    nb("on[%d]" % i, "dndm.fortuneOn" + fam, en,
       "Shown in the architect menu; off hides all three tiers (built ones keep working unless switched-off areas also stop).",
       de, "Im Architektenmenü sichtbar; aus blendet alle drei Stufen aus (gebaute arbeiten weiter, außer ausgeschaltete Bereiche stoppen auch).")
group("Fortune Altar", "Glücksaltar")
for i, dv in enumerate((3, 1, 0)):
    nrow("F", "altarCooldown[%d]" % i, "dndm.fortuneAltarCooldown" + R[i], (0, 30), "Cooldown Mk. %s (days)" % R[i],
         "Days the Fortune Altar Mk. %s needs between two events (0 = none; default %d)." % (R[i], dv),
         "Abklingzeit Mk. %s (Tage)" % R[i], "Tage, die der Glücksaltar Mk. %s zwischen zwei Ereignissen braucht (0 = keine; Standard %d)." % (R[i], dv), "step=0.25")
nb("altarQuests", "dndm.fortuneAltarQuests", "Also offers new quests",
   "The list also holds the incidents that hand out quests (refugees, beggars, pilgrims and the like); off: only events that happen at once.",
   "Bietet auch neue Aufträge an", "Die Liste enthält auch die Ereignisse, die Aufträge verteilen (Geflüchtete, Bettler, Pilger und dergleichen); aus: nur Ereignisse, die sofort passieren.")
group("Sky Altar", "Himmelsaltar")
nrow("IF", "skyEndFromTier", "dndm.fortuneSkyEndFromTier", (1, 4), "Ends harmful conditions from Mk.",
     "From this Mk. on the Sky Altar ends harmful conditions on its map every few hours (4 = never; default 2).",
     "Beendet schädliche Zustände ab Mk.", "Ab dieser Mk. beendet der Himmelsaltar schädliche Zustände auf seiner Karte (4 = nie; Standard 2).")
nrow("IF", "skyBlockFromTier", "dndm.fortuneSkyBlockFromTier", (1, 4), "Turns new ones away from Mk.",
     "From this Mk. on a harmful condition is turned away the moment it starts (4 = never; default 3).",
     "Weist neue ab ab Mk.", "Ab dieser Mk. wird ein schädlicher Zustand abgewiesen, sobald er beginnt (4 = nie; Standard 3).")
nb("skyWorld", "dndm.fortuneSkyWorld", "Also world-wide conditions",
   "Eclipses and solar flares hang over the whole world; on: the altar ends or turns them away too when they reach its map (for every map, the Devil does not do half measures).",
   "Auch weltweite Zustände", "Sonnenfinsternisse und Sonneneruptionen hängen über der ganzen Welt; an: Der Altar beendet oder verhindert auch sie, wenn sie seine Karte erreichen (für alle Karten, der Teufel macht keine halben Sachen).")
group("Peace Pipe", "Friedenspfeife")
for i, dv in enumerate(("0.5", "0.25", "0.1")):
    nrow("F", "pipeFactor[%d]" % i, "dndm.fortunePipeFactor" + R[i], (0.01, 1), "Threat points Mk. %s" % R[i],
         "Every threat on a map with a Peace Pipe Mk. %s comes with this share of its points (default x%s)." % (R[i], dv),
         "Bedrohungspunkte Mk. %s" % R[i], "Jede Bedrohung auf einer Karte mit einer Friedenspfeife Mk. %s kommt mit diesem Anteil ihrer Punkte (Standard x%s)." % (R[i], dv.replace(".", ",")), "step=0.01")
