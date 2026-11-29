# Settings of the area AngelSky (Definitely Not Dev Mode 2.1). Runs inside tools/settings/spec.py (see the end of that file).
# Section first, then one group(...) per family with its rows. New keys: "dndm.angelsky<Name>" (nrow / nb set the key).
section('angelsky', 'AngelSkyModule', 'Angel: sky',
        'Map conditions and weather that never end, a colder or hotter map, lightning that knows where you live.',
        'Engel: Himmel', 'Kartenzustände und Wetter, die nie enden, eine kältere oder heißere Karte, Blitze, die wissen, wo du wohnst.',
        'Things/DNDM/Angel/Sky/AreaIcon', group='angel')
group("Angel's buildings: sky", "Engels-Gebäude: Himmel")
for i, (fam, en, de) in enumerate([("WeatherAltar", "Angel's Weather Altar", "Engels-Wetteraltar"),
                                   ("StormBell", "Angel's Storm Bell", "Engels-Sturmglocke"),
                                   ("ThermalSeal", "Angel's Thermal Seal", "Engels-Wärmesiegel"),
                                   ("LightningRod", "Angel's Lightning Rod", "Engels-Blitzableiter")]):
    nb("on[%d]" % i, "dndm.angelskyOn" + fam, en,
       "Shown in the architect menu; off hides all three tiers (built ones keep working unless switched-off areas also stop).",
       de, "Im Architektenmenü sichtbar; aus blendet alle drei Stufen aus (gebaute arbeiten weiter, außer ausgeschaltete Bereiche stoppen auch).")
group("Weather Altar", "Wetteraltar")
for i in range(3):
    nrow("I", "altarSlots[%d]" % i, "dndm.angelskyAltarSlots" + R[i], (1, 5), "Conditions at once Mk. %s" % R[i],
         "How many map conditions the Weather Altar Mk. %s keeps going at the same time (default %d)." % (R[i], i + 1),
         "Zustände gleichzeitig Mk. %s" % R[i], "Wie viele Kartenzustände der Wetteraltar Mk. %s gleichzeitig am Laufen hält (Standard %d)." % (R[i], i + 1))
nb("altarFlashstormHome", "dndm.angelskyAltarFlashstormHome", "Flashstorms gather over the altar",
   "A kept flashstorm is centred on the Weather Altar instead of a random spot; off: wherever the sky likes.",
   "Blitzstürme sammeln sich über dem Altar", "Ein gehaltener Blitzsturm ist auf den Wetteraltar ausgerichtet statt auf eine zufällige Stelle; aus: wo der Himmel will.")
group("Storm Bell", "Sturmglocke")
for i, dv in enumerate((1, 2, 5)):
    nrow("F", "bellLightning[%d]" % i, "dndm.angelskyBellLightning" + R[i], (1, 20), "Lightning factor Mk. %s" % R[i],
         "During storms, lightning strikes near your buildings this many times as often as the storm alone would (1 = no extra strikes; default %d)." % dv,
         "Blitz-Faktor Mk. %s" % R[i], "Bei Gewitter schlagen Blitze nahe deinen Gebäuden so viel öfter ein, als es das Gewitter allein täte (1 = keine zusätzlichen; Standard %d)." % dv, "step=0.5")
nrow("F", "bellRadius", "dndm.angelskyBellRadius", (2, 30), "Lightning distance (cells)",
     "The extra strikes land within this many cells of one of your buildings.",
     "Blitz-Abstand (Felder)", "Die zusätzlichen Einschläge landen höchstens so viele Felder von einem deiner Gebäude entfernt.", "step=1")
group("Thermal Seal", "Wärmesiegel")
for i, dv in enumerate((10, 25, 50)):
    nrow("F", "sealCold[%d]" % i, "dndm.angelskySealCold" + R[i], (0, 100), "Colder by Mk. %s (°C)" % R[i],
         "A cold Thermal Seal Mk. %s lowers the map's outdoor temperature by this much (default %d °C)." % (R[i], dv),
         "Kälter um Mk. %s (°C)" % R[i], "Ein kaltes Wärmesiegel Mk. %s senkt die Außentemperatur der Karte um so viel (Standard %d °C)." % (R[i], dv), "step=1")
for i, dv in enumerate((10, 20, 40)):
    nrow("F", "sealHot[%d]" % i, "dndm.angelskySealHot" + R[i], (0, 100), "Hotter by Mk. %s (°C)" % R[i],
         "A hot Thermal Seal Mk. %s raises the map's outdoor temperature by this much (default %d °C)." % (R[i], dv),
         "Wärmer um Mk. %s (°C)" % R[i], "Ein heißes Wärmesiegel Mk. %s hebt die Außentemperatur der Karte um so viel (Standard %d °C)." % (R[i], dv), "step=1")
group("Lightning Rod", "Blitzableiter")
for i, dv in enumerate(("2", "1", "0.25")):
    nrow("F", "rodHours[%d]" % i, "dndm.angelskyRodHours" + R[i], (0.1, 24), "Hours between strikes Mk. %s" % R[i],
         "During rain and storms the Lightning Rod Mk. %s sends a strike to your home area this often (default %s h)." % (R[i], dv),
         "Stunden zwischen Einschlägen Mk. %s" % R[i], "Bei Regen und Gewitter schickt der Blitzableiter Mk. %s so oft einen Einschlag in deinen Heimbereich (Standard %s h)." % (R[i], dv.replace(".", ",")), "step=0.05")
nrow("IF", "rodSpareTier", "dndm.angelskyRodSpareTier", (0, 3), "Spares pawns up to Mk.",
     "Rods up to this Mk. never strike a cell with someone within 4 cells (0 = none spare anyone, 3 = all do; default 1).",
     "Verschont Personen bis Mk.", "Ableiter bis zu dieser Mk. schlagen nie in ein Feld ein, neben dem jemand im Umkreis von 4 Feldern steht (0 = keiner verschont, 3 = alle; Standard 1).")
