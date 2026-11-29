# Settings of the area AngelGravship (Definitely Not Dev Mode 2.1). Runs inside tools/settings/spec.py (see the end of that file).
# Section first, then one group(...) per family with its rows. New keys: "dndm.angelgravship<Name>" (nrow / nb set the key).
section('angelgravship', 'AngelGravshipModule', 'Angel: gravship',
        'Odyssey: slower engines and thirstier fuel tanks.',
        'Engel: Gravschiff', 'Odyssey: langsamere Triebwerke und durstigere Tanks.',
        'Things/DNDM/Angel/Gravship/AreaIcon', only='Ludeon.RimWorld.Odyssey', only_name='Odyssey', group='angeldlc')
group("Angel's Gravity Snag", "Engels-Schwerkrafthaken")
nb("on[0]", "dndm.angelgravshipOnSnag", "Angel's Gravity Snag",
   "Shown in the architect menu; off hides it (built ones keep working).",
   "Engels-Schwerkrafthaken", "Im Architektenmenü sichtbar; aus blendet ihn aus (gebaute arbeiten weiter).")
for i in range(3):
    nrow("F", "cooldownFactor[%d]" % i, "dndm.angelgravshipCooldownMk%d" % (i + 1), (1, 20), "Mk. %s: engine cooldown x" % R[i],
         "After a launch from the snag's map the grav engine needs this many times as long before it can launch again.",
         "Mk. %s: Abklingzeit des Triebwerks x" % R[i],
         "Nach einem Start von der Karte des Hakens braucht das Gravtriebwerk so viel Mal länger, bis es wieder starten kann.",
         "step=0.5", "hard=1,100")
for i in range(3):
    nrow("F", "fuelFactor[%d]" % i, "dndm.angelgravshipFuelMk%d" % (i + 1), (1, 10), "Mk. %s: fuel per flight x" % R[i],
         "A flight from the snag's map burns this many times the fuel; range and cost in the destination picker follow.",
         "Mk. %s: Treibstoff pro Flug x" % R[i],
         "Ein Flug von der Karte des Hakens verbraucht so viel Mal den Treibstoff; Reichweite und Kosten in der Zielwahl ziehen mit.",
         "step=0.1", "hard=1,20")
