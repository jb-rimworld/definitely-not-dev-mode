# Settings of the area AngelDecay (Definitely Not Dev Mode 2.1). Runs inside tools/settings/spec.py (see the end of that file).
# Section first, then one group(...) per family with its rows. New keys: "dndm.angeldecay<Name>" (nrow / nb set the key).
section('angeldecay', 'AngelDecayModule', 'Angel: decay',
        'Rust, rot, blight, sparks and animals that forget their training.',
        'Engel: Verfall', 'Rost, Fäulnis, Mehltau, Funken und Tiere, die ihre Ausbildung vergessen.',
        'Things/DNDM/Angel/Decay/AreaIcon', group='angel')

# ---- decay buildings (family switches) ------------------------------------------------------------------------------------
group("Decay buildings", "Verfall-Gebäude")
for i, (fam, en, de) in enumerate([("Rust", "Angel's Rust Halo", "Engels-Rostnimbus"),
                                   ("Blight", "Angel's Blight Lamp", "Engels-Mehltaulampe"),
                                   ("Spark", "Angel's Spark Font", "Engels-Funkenbrunnen"),
                                   ("Wildness", "Angel's Wildness Whistle", "Engels-Wildnispfeife")]):
    nb("on[%d]" % i, "dndm.angeldecayOn" + fam, en,
       "Shown in the architect menu; off hides all three tiers (built ones keep working).",
       de, "Im Architektenmenü sichtbar; aus blendet alle drei Stufen aus (gebaute arbeiten weiter).")

# ---- Rust Halo ------------------------------------------------------------------------------------------------------------
group("Rust Halo", "Rostnimbus")
for i in range(3):
    nrow("F", "rustRadius[%d]" % i, "dndm.angeldecayRustRadius" + R[i], (0, 100), "Reach Mk. %s (0 = whole map)" % R[i],
         "Cells around the Rust Halo Mk. %s whose things rust; 0 reaches the whole map." % R[i],
         "Reichweite Mk. %s (0 = ganze Karte)" % R[i], "Felder um den Rostnimbus Mk. %s, in denen Dinge rosten; 0 reicht über die ganze Karte." % R[i], "step=1")
for i in range(3):
    nrow("F", "rustDeterioration[%d]" % i, "dndm.angeldecayRustDeterioration" + R[i], (1, 200), "Deterioration x Mk. %s" % R[i],
         "Items in range of the Rust Halo Mk. %s deteriorate this many times as fast, also indoors under a roof; things on a shelf keep its protection (default 3 / 10 / 30)." % R[i],
         "Verfall x Mk. %s" % R[i], "Gegenstände in Reichweite des Rostnimbus Mk. %s verfallen so viel mal schneller, auch drinnen unter einem Dach; Dinge im Regal behalten dessen Schutz (Standard 3 / 10 / 30)." % R[i], "step=1")
for i in range(3):
    nrow("F", "rustRot[%d]" % i, "dndm.angeldecayRustRot" + R[i], (1, 100), "Food rot x Mk. %s" % R[i],
         "Food and corpses in range of the Rust Halo Mk. %s rot this many times as fast (default 2 / 5 / 10)." % R[i],
         "Fäulnis x Mk. %s" % R[i], "Essen und Leichen in Reichweite des Rostnimbus Mk. %s verderben so viel mal schneller (Standard 2 / 5 / 10)." % R[i], "step=1")
nb("rustBuildings", "dndm.angeldecayRustBuildings", "Buildings rust too",
   "Vanilla buildings never deteriorate; with this on every building of yours in range loses hit points slowly. Off: only items and food are affected.",
   "Gebäude rosten auch", "Vanilla-Gebäude verfallen nie; mit dieser Einstellung verliert jedes deiner Gebäude in Reichweite langsam Trefferpunkte. Aus: Nur Gegenstände und Essen sind betroffen.")
nrow("F", "rustBuildingBase", "dndm.angeldecayRustBuildingBase", (0, 50), "Building wear at x1 (HP a day)",
     "Hit points per day a building in range loses at factor x1, times the deterioration factor of the tier (default 0.5 gives 1.5 / 5 / 15 a day).",
     "Gebäudeverschleiß bei x1 (TP pro Tag)", "Trefferpunkte pro Tag, die ein Gebäude in Reichweite bei Faktor x1 verliert, mal Verfallsfaktor der Stufe (Standard 0,5 ergibt 1,5 / 5 / 15 pro Tag).", "step=0.1")

# ---- Blight Lamp ----------------------------------------------------------------------------------------------------------
group("Blight Lamp", "Mehltaulampe")
for i in range(3):
    nrow("F", "blightRadius[%d]" % i, "dndm.angeldecayBlightRadius" + R[i], (0, 100), "Reach Mk. %s (0 = whole map)" % R[i],
         "Cells around the Blight Lamp Mk. %s whose plants suffer; 0 reaches the whole map." % R[i],
         "Reichweite Mk. %s (0 = ganze Karte)" % R[i], "Felder um die Mehltaulampe Mk. %s, in denen Pflanzen leiden; 0 reicht über die ganze Karte." % R[i], "step=1")
for i in range(3):
    nrow("F", "blightGrowth[%d]" % i, "dndm.angeldecayBlightGrowth" + R[i], (0.01, 1), "Growth speed Mk. %s" % R[i],
         "Plants in range of the Blight Lamp Mk. %s grow at this share of their speed (default 0.6 / 0.3 / 0.1)." % R[i],
         "Wachstumstempo Mk. %s" % R[i], "Pflanzen in Reichweite der Mehltaulampe Mk. %s wachsen mit diesem Anteil ihres Tempos (Standard 0,6 / 0,3 / 0,1)." % R[i], "step=0.05")
for i in range(3):
    nrow("F", "blightDays[%d]" % i, "dndm.angeldecayBlightDays" + R[i], (0.05, 60), "Days between blight Mk. %s" % R[i],
         "Every this many days one sown crop in range of the Blight Lamp Mk. %s catches blight (default 3 / 2 / 1)." % R[i],
         "Tage zwischen Mehltau Mk. %s" % R[i], "Alle so viele Tage bekommt eine gesäte Pflanze in Reichweite der Mehltaulampe Mk. %s Mehltau (Standard 3 / 2 / 1)." % R[i], "step=0.25")

# ---- Spark Font -----------------------------------------------------------------------------------------------------------
group("Spark Font", "Funkenbrunnen")
for i in range(3):
    nrow("F", "sparkDays[%d]" % i, "dndm.angeldecaySparkDays" + R[i], (0.05, 60), "Days between short circuits Mk. %s" % R[i],
         "Every this many days the Spark Font Mk. %s short-circuits a powered conduit of the map (default 5 / 2 / 1)." % R[i],
         "Tage zwischen Kurzschlüssen Mk. %s" % R[i], "Alle so viele Tage löst der Funkenbrunnen Mk. %s einen Kurzschluss an einer unter Strom stehenden Leitung der Karte aus (Standard 5 / 2 / 1)." % R[i], "step=0.25")
for i in range(3):
    nrow("F", "sparkRadius[%d]" % i, "dndm.angeldecaySparkRadius" + R[i], (2, 60), "Fire reach Mk. %s" % R[i],
         "Cells around the Spark Font Mk. %s in which its small fires start (default 10 / 14 / 20)." % R[i],
         "Brandreichweite Mk. %s" % R[i], "Felder um den Funkenbrunnen Mk. %s, in denen seine kleinen Brände entstehen (Standard 10 / 14 / 20)." % R[i], "step=1")
nrow("F", "sparkFireDays", "dndm.angeldecaySparkFireDays", (0, 60), "Days between small fires (0 = none)",
     "From the tier below, the Spark Font also starts a small fire on a flammable tile in reach this often (default 1 day).",
     "Tage zwischen kleinen Bränden (0 = keine)", "Ab der Stufe unten entfacht der Funkenbrunnen außerdem so oft ein kleines Feuer auf einem brennbaren Feld in Reichweite (Standard 1 Tag).", "step=0.25")
nrow("IF", "sparkFireFromTier", "dndm.angeldecaySparkFireFromTier", (1, 4), "Fires from Mk.",
     "From this Mk. on the Spark Font also starts small fires (4 = never; default 3).",
     "Brände ab Mk.", "Ab dieser Mk. entfacht der Funkenbrunnen auch kleine Brände (4 = nie; Standard 3).")

# ---- Wildness Whistle -----------------------------------------------------------------------------------------------------
group("Wildness Whistle", "Wildnispfeife")
for i in range(3):
    nrow("F", "wildRadius[%d]" % i, "dndm.angeldecayWildRadius" + R[i], (0, 100), "Reach Mk. %s (0 = whole map)" % R[i],
         "Cells around the Wildness Whistle Mk. %s whose tame animals forget; 0 reaches the whole map." % R[i],
         "Reichweite Mk. %s (0 = ganze Karte)" % R[i], "Felder um die Wildnispfeife Mk. %s, in denen zahme Tiere vergessen; 0 reicht über die ganze Karte." % R[i], "step=1")
nrow("F", "wildForgetDays", "dndm.angeldecayWildForgetDays", (0.05, 60), "Days between forgetting",
     "Every this many days each tame animal in range forgets one step of its training (default 1).",
     "Tage zwischen dem Vergessen", "Alle so viele Tage vergisst jedes zahme Tier in Reichweite einen Dressurschritt (Standard 1).", "step=0.25")
for i in range(3):
    nrow("F", "wildRevenge[%d]" % i, "dndm.angeldecayWildRevenge" + R[i], (1, 100), "Revenge chance x Mk. %s" % R[i],
         "The chance that a hurt wild animal goes manhunter is multiplied by this, on the whole map, while a Wildness Whistle Mk. %s stands (default 2 / 5 / 10)." % R[i],
         "Rachechance x Mk. %s" % R[i], "Die Chance, dass ein verletztes Wildtier durchdreht, wird auf der ganzen Karte damit malgenommen, solange eine Wildnispfeife Mk. %s steht (Standard 2 / 5 / 10)." % R[i], "step=1")
nrow("P", "wildManhunterChance", "dndm.angeldecayWildManhunterChance", (0, 1), "Manhunter chance per animal",
     "Each time animals forget, every tame animal in range has this chance of going manhunter (default 2 %).",
     "Menschenjäger-Chance pro Tier", "Jedes Mal, wenn Tiere vergessen, besteht für jedes zahme Tier in Reichweite diese Chance, zum Menschenjäger zu werden (Standard 2 %).", "step=0.01")
nrow("IF", "wildManhunterFromTier", "dndm.angeldecayWildManhunterFromTier", (1, 4), "Manhunter from Mk.",
     "From this Mk. on tame animals may go manhunter (4 = never; default 3).",
     "Menschenjäger ab Mk.", "Ab dieser Mk. können zahme Tiere zu Menschenjägern werden (4 = nie; Standard 3).")
