# Settings of the area AngelUnknown (Definitely Not Dev Mode 2.1). Runs inside tools/settings/spec.py (see the end of that file).
# Section first, then one group(...) per family with its rows. New keys: "dndm.angelunknown<Name>" (nrow / nb set the key).
section('angelunknown', 'AngelUnknownModule', 'Angel: the unknown',
        'Anomaly: more horrors and containment that holds a little less.',
        'Engel: Das Unbekannte', 'Anomaly: mehr Schrecken und Eindämmung, die ein bisschen weniger hält.',
        'Things/DNDM/Angel/Unknown/AreaIcon', only='Ludeon.RimWorld.Anomaly', only_name='Anomaly', group='angeldlc')
group("Buildings", "Gebäude")
for i, (fam, en, de) in enumerate([("VoidLure", "Angel's Void Lure", "Engels-Leerenköder"),
                                   ("Breach", "Angel's Containment Breach", "Engels-Eindämmungsleck")]):
    nb("on[%d]" % i, "dndm.angelunknownOn" + fam, en, "Shown in the architect menu; off hides it (built ones keep working).",
       de, "Im Architektenmenü sichtbar; aus blendet es aus (gebaute arbeiten weiter).")
group("Angel's Void Lure", "Engels-Leerenköder")
for i, dv in enumerate((6, 3, 1)):
    nrow("L", "lureDays[%d]" % i, "dndm.angelunknownLureDays%d" % (i + 1), (0.25, 60), "Days between calls, Mk. %s" % R[i],
         "A Mk. %s lure calls one Anomaly threat this often (default every %d days)." % (R[i], dv),
         "Tage zwischen zwei Rufen, Mk. %s" % R[i], "Ein Köder Mk. %s ruft so oft eine Anomaly-Bedrohung (Standard alle %d Tage)." % (R[i], dv),
         "hard=0.01,365")
nb("lureIgnoreMonolith", "dndm.angelunknownLureIgnoreMonolith", "Ignore the monolith level",
   "Off (default): only threats the monolith level allows answer (a sleeping monolith sends shamblers and cultists); on: any Anomaly threat, from day one. Threats that come as a quest (like unnatural darkness) are still left out while they are above the current monolith level: the game builds them from that level's entities.",
   "Monolith-Stufe ignorieren", "Aus (Standard): Es antworten nur Bedrohungen, die die Monolith-Stufe erlaubt (ein schlafender Monolith schickt Schlurfer und Kultisten); an: jede Anomaly-Bedrohung, ab Tag eins. Bedrohungen, die als Quest kommen (etwa unnatürliche Dunkelheit), bleiben weiter aus, solange sie über der aktuellen Monolith-Stufe liegen: das Spiel baut sie aus den Wesen dieser Stufe.")
group("Angel's Containment Breach", "Engels-Eindämmungsleck")
for i, dv in enumerate((70, 50, 25)):
    nrow("P", "breachStrength[%d]" % i, "dndm.angelunknownBreachStrength%d" % (i + 1), (0, 1), "Containment strength, Mk. %s" % R[i],
         "Holding platforms on a map with a Mk. %s breach keep this share of their containment strength (default %d %%)." % (R[i], dv),
         "Eindämmungsstärke, Mk. %s" % R[i], "Halteplattformen auf einer Karte mit einem Leck Mk. %s behalten diesen Anteil ihrer Eindämmungsstärke (Standard %d %%)." % (R[i], dv))
for i, dv in enumerate((2, 4, 8)):
    nrow("L", "breachEscape[%d]" % i, "dndm.angelunknownBreachEscape%d" % (i + 1), (1, 50), "Escape attempts, Mk. %s" % R[i],
         "Held entities on a map with a Mk. %s breach try to escape this many times as often (default x%d)." % (R[i], dv),
         "Ausbruchsversuche, Mk. %s" % R[i], "Gehaltene Wesen auf einer Karte mit einem Leck Mk. %s versuchen so viel öfter auszubrechen (Standard x%d)." % (R[i], dv),
         "hard=1,1000")
