# Settings of the area AngelBody (Definitely Not Dev Mode 2.1). Runs inside tools/settings/spec.py (see the end of that file).
# Section first, then one group(...) per family with its rows. New keys: "dndm.angelbody<Name>" (nrow / nb set the key).
section('angelbody', 'AngelBodyModule', 'Angel: body',
        'Colonists who are fragile, clumsy and sickly, and floors that hurt.',
        'Engel: Körper', 'Kolonisten, die zerbrechlich, ungeschickt und kränklich sind, und Böden, die wehtun.',
        'Things/DNDM/Angel/Body/AreaIcon', group='angel')

# ---- body buildings (family switches) ------------------------------------------------------------------------------------
group("Body buildings", "Körper-Gebäude")
for i, (fam, en, de) in enumerate([("Fragility", "Angel's Fragility Field", "Engels-Zerbrechlichkeitsfeld"),
                                   ("Clumsy", "Angel's Clumsy Totem", "Engels-Tollpatsch-Totem"),
                                   ("Plague", "Angel's Plague Censer", "Engels-Seuchen-Räucherfass"),
                                   ("StubbingStone", "Angel's Stubbing Stones", "Engels-Stolperpflaster")]):
    nb("on[%d]" % i, "dndm.angelbodyOn" + fam, en,
       "Shown in the architect menu; off hides all three tiers (built ones keep working).",
       de, "Im Architektenmenü sichtbar; aus blendet alle drei Stufen aus (gebaute arbeiten weiter).")

# ---- Fragility Field ------------------------------------------------------------------------------------------------------
group("Fragility Field", "Zerbrechlichkeitsfeld")
for i in range(3):
    nrow("F", "fragDamage[%d]" % i, "dndm.angelbodyFragDamage" + R[i], (1, 20), "Damage taken Mk. %s" % R[i],
         "Colonists in range of the Fragility Field Mk. %s take this many times the damage (default 1.5 / 2.5 / 5)." % R[i],
         "Erlittener Schaden Mk. %s" % R[i], "Kolonisten in Reichweite des Zerbrechlichkeitsfelds Mk. %s erleiden so viel mal den Schaden (Standard 1,5 / 2,5 / 5)." % R[i], "step=0.1")
for i in range(3):
    nrow("F", "fragHealing[%d]" % i, "dndm.angelbodyFragHealing" + R[i], (0.02, 1), "Wound healing speed Mk. %s" % R[i],
         "Colonists in range of the Fragility Field Mk. %s heal wounds at this share of their normal speed (default 0.5 / 0.25 / 0.1)." % R[i],
         "Heilungstempo Mk. %s" % R[i], "Kolonisten in Reichweite des Zerbrechlichkeitsfelds Mk. %s heilen Wunden mit diesem Anteil ihres normalen Tempos (Standard 0,5 / 0,25 / 0,1)." % R[i], "step=0.01")
for i in range(3):
    nrow("F", "fragRadius[%d]" % i, "dndm.angelbodyFragRadius" + R[i], (0, 100), "Reach Mk. %s (0 = whole map)" % R[i],
         "Cells around the Fragility Field Mk. %s whose colonists are affected; 0 reaches the whole map." % R[i],
         "Reichweite Mk. %s (0 = ganze Karte)" % R[i], "Felder um das Zerbrechlichkeitsfeld Mk. %s, deren Kolonisten betroffen sind; 0 reicht über die ganze Karte." % R[i], "step=1")

# ---- Clumsy Totem ---------------------------------------------------------------------------------------------------------
group("Clumsy Totem", "Tollpatsch-Totem")
for i in range(3):
    nrow("F", "clumsyWork[%d]" % i, "dndm.angelbodyClumsyWork" + R[i], (0.05, 1), "Work speed Mk. %s" % R[i],
         "Colonists in range of the Clumsy Totem Mk. %s work at this share of their speed (default 0.75 / 0.5 / 0.25)." % R[i],
         "Arbeitstempo Mk. %s" % R[i], "Kolonisten in Reichweite des Tollpatsch-Totems Mk. %s arbeiten mit diesem Anteil ihres Tempos (Standard 0,75 / 0,5 / 0,25)." % R[i], "step=0.05")
for i in range(3):
    nrow("P", "clumsyManip[%d]" % i, "dndm.angelbodyClumsyManip" + R[i], (0, 0.95), "Manipulation lost Mk. %s" % R[i],
         "Share of manipulation (dexterity) colonists in range of the Clumsy Totem Mk. %s lose (default 10 / 20 / 35 %%)." % R[i],
         "Verlorene Fingerfertigkeit Mk. %s" % R[i], "Anteil der Fingerfertigkeit, den Kolonisten in Reichweite des Tollpatsch-Totems Mk. %s verlieren (Standard 10 / 20 / 35 %%)." % R[i], "step=0.01")
for i in range(3):
    nrow("IF", "clumsyQuality[%d]" % i, "dndm.angelbodyClumsyQuality" + R[i], (0, 6), "Quality levels lost Mk. %s" % R[i],
         "Everything colonists in range of the Clumsy Totem Mk. %s craft or build comes out this many quality levels lower (default 1 / 2 / 3)." % R[i],
         "Verlorene Qualitätsstufen Mk. %s" % R[i], "Alles, was Kolonisten in Reichweite des Tollpatsch-Totems Mk. %s herstellen oder bauen, wird so viele Qualitätsstufen schlechter (Standard 1 / 2 / 3)." % R[i])
for i in range(3):
    nrow("F", "clumsyRadius[%d]" % i, "dndm.angelbodyClumsyRadius" + R[i], (0, 100), "Reach Mk. %s (0 = whole map)" % R[i],
         "Cells around the Clumsy Totem Mk. %s whose colonists are affected; 0 reaches the whole map." % R[i],
         "Reichweite Mk. %s (0 = ganze Karte)" % R[i], "Felder um das Tollpatsch-Totem Mk. %s, deren Kolonisten betroffen sind; 0 reicht über die ganze Karte." % R[i], "step=1")

# ---- Plague Censer --------------------------------------------------------------------------------------------------------
group("Plague Censer", "Seuchen-Räucherfass")
for i in range(3):
    nrow("F", "plagueImmunity[%d]" % i, "dndm.angelbodyPlagueImmunity" + R[i], (0.01, 1), "Immunity gain speed Mk. %s" % R[i],
         "Colonists in range of the Plague Censer Mk. %s build immunity at this share of their speed (default 0.7 / 0.5 / 0.25)." % R[i],
         "Immunitätsaufbau Mk. %s" % R[i], "Kolonisten in Reichweite des Seuchen-Räucherfasses Mk. %s bauen Immunität mit diesem Anteil ihres Tempos auf (Standard 0,7 / 0,5 / 0,25)." % R[i], "step=0.05")
for i in range(3):
    nrow("F", "plagueDays[%d]" % i, "dndm.angelbodyPlagueDays" + R[i], (0.05, 60), "Days between diseases Mk. %s" % R[i],
         "Every this many days one colonist in range of the Plague Censer Mk. %s catches a disease (default 5 / 3 / 1)." % R[i],
         "Tage zwischen Krankheiten Mk. %s" % R[i], "Alle so viele Tage fängt sich ein Kolonist in Reichweite des Seuchen-Räucherfasses Mk. %s eine Krankheit ein (Standard 5 / 3 / 1)." % R[i], "step=0.25")
for i in range(3):
    nrow("F", "plagueRadius[%d]" % i, "dndm.angelbodyPlagueRadius" + R[i], (0, 100), "Reach Mk. %s (0 = whole map)" % R[i],
         "Cells around the Plague Censer Mk. %s whose colonists are affected; 0 reaches the whole map." % R[i],
         "Reichweite Mk. %s (0 = ganze Karte)" % R[i], "Felder um das Seuchen-Räucherfass Mk. %s, deren Kolonisten betroffen sind; 0 reicht über die ganze Karte." % R[i], "step=1")
nrow("IF", "plagueDeadlyFromTier", "dndm.angelbodyPlagueDeadlyFromTier", (1, 4), "Deadly diseases from Mk.",
     "From this Mk. on the censer may also hand out plague and malaria (4 = never; default 3). Below that: flu, gut worms, muscle parasites, sleeping sickness and whatever other mods add.",
     "Tödliche Krankheiten ab Mk.", "Ab dieser Mk. kann das Räucherfass auch Pest und Malaria verteilen (4 = nie; Standard 3). Darunter: Grippe, Darmwürmer, Muskelparasiten, Schlafkrankheit und was Mods sonst hinzufügen.")

# ---- Stubbing Stones ------------------------------------------------------------------------------------------------------
group("Stubbing Stones", "Stolperpflaster")
for i in range(3):
    nrow("F", "stubDamage[%d]" % i, "dndm.angelbodyStubDamage" + R[i], (0.1, 20), "Damage per stub Mk. %s" % R[i],
         "Blunt damage on a foot or toe when a colonist stubs it on the Stubbing Stones Mk. %s (default 0.5 / 1 / 2)." % R[i],
         "Schaden pro Stoß Mk. %s" % R[i], "Wuchtschaden an Fuß oder Zeh, wenn sich ein Kolonist am Stolperpflaster Mk. %s stößt (Standard 0,5 / 1 / 2)." % R[i], "step=0.1")
for i in range(3):
    nrow("P", "stubChance[%d]" % i, "dndm.angelbodyStubChance" + R[i], (0, 1), "Chance per tile Mk. %s" % R[i],
         "Chance that a colonist stubs a toe each time it steps onto a tile of the Stubbing Stones Mk. %s (default 5 / 10 / 25 %%)." % R[i],
         "Chance pro Feld Mk. %s" % R[i], "Chance, dass sich ein Kolonist bei jedem Schritt auf ein Feld Stolperpflaster Mk. %s den Zeh stößt (Standard 5 / 10 / 25 %%)." % R[i], "step=0.01")
