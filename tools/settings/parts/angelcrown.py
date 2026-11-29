# Settings of the area AngelCrown (Definitely Not Dev Mode 2.1). Runs inside tools/settings/spec.py (see the end of that file).
# Section first, then one group(...) per family with its rows. New keys: "dndm.angelcrown<Name>" (nrow / nb set the key).
section('angelcrown', 'AngelCrownModule', 'Angel: crown',
        'Royalty: stricter nobles and psychic static for every psycaster.',
        'Engel: Krone', 'Royalty: strengere Adlige und psychisches Rauschen für alle Psycaster.',
        'Things/DNDM/Angel/Crown/AreaIcon', only='Ludeon.RimWorld.Royalty', only_name='Royalty', group='angeldlc')
group("Angel's Etiquette Board", "Engels-Etikettentafel")
nb("on[0]", "dndm.angelcrownOnEtiquette", "Angel's Etiquette Board",
   "Shown in the architect menu; off hides it (built ones keep working).",
   "Engels-Etikettentafel", "Im Architektenmenü sichtbar; aus blendet sie aus (gebaute arbeiten weiter).")
for i in range(3):
    nrow("F", "roomFactor[%d]" % i, "dndm.angelcrownRoomMk%d" % (i + 1), (1, 10), "Mk. %s: room impressiveness needed x" % R[i],
         "Royal throne room and bedroom impressiveness requirements on the board's map are multiplied by this (rounded up); precept rooms are not touched.",
         "Mk. %s: nötige Eindrücklichkeit x" % R[i],
         "Die Anforderungen königlicher Titel an die Eindrücklichkeit von Thronsaal und Schlafzimmer auf der Karte der Tafel werden damit multipliziert (aufgerundet); Räume aus Geboten bleiben unberührt.",
         "step=0.1", "hard=1,20")
nrow("F", "moodScale", "dndm.angelcrownMoodScale", (0, 3), "Title mood penalties: share of the Angel's factor",
     "Negative title thoughts (apparel, throne room, bedroom, food, decrees) of your colonists are multiplied by the Angel's factor of the board's tier times this (1 = x3 / x5 / x10 with the default factors; 0 = no change).",
     "Stimmungsabzüge der Titel: Anteil am Engels-Faktor",
     "Negative Titel-Gedanken deiner Kolonisten (Kleidung, Thronsaal, Schlafzimmer, Essen, Erlasse) werden mit dem Engels-Faktor der Stufe mal diesem Wert multipliziert (1 = x3 / x5 / x10 mit den Standard-Faktoren; 0 = keine Änderung).",
     "step=0.05", "hard=0,10")
nrow("F", "moodCap", "dndm.angelcrownMoodCap", (0, 100), "Title mood penalties: at most (per thought)",
     "No single title thought costs more mood than this through the board; a thought that was already worse stays as it was (0 = no limit).",
     "Stimmungsabzüge der Titel: höchstens (pro Gedanke)",
     "Kein einzelner Titel-Gedanke kostet durch die Tafel mehr Stimmung als das; ein Gedanke, der schon schlimmer war, bleibt, wie er war (0 = keine Grenze).",
     "step=1", "hard=0,100")
for i in range(3):
    nrow("F", "permitFactor[%d]" % i, "dndm.angelcrownPermitMk%d" % (i + 1), (1, 20), "Mk. %s: permit cooldowns x" % R[i],
         "While a board of this tier stands on one of your home maps, every royal permit of your colonists takes this many times as long to be ready again.",
         "Mk. %s: Abklingzeit der Ermächtigungen x" % R[i],
         "Solange eine Tafel dieser Stufe auf einer deiner Heimatkarten steht, braucht jede königliche Ermächtigung deiner Kolonisten so viel Mal länger, bis sie wieder bereit ist.",
         "step=0.5", "hard=1,100")
group("Angel's Psychic Static", "Engels-Psychorauschen")
nb("on[1]", "dndm.angelcrownOnStatic", "Angel's Psychic Static",
   "Shown in the architect menu; off hides it (built ones keep working).",
   "Engels-Psychorauschen", "Im Architektenmenü sichtbar; aus blendet es aus (gebaute arbeiten weiter).")
for i in range(3):
    nrow("F", "psyfocusFactor[%d]" % i, "dndm.angelcrownPsyfocusMk%d" % (i + 1), (1, 20), "Mk. %s: psyfocus falls x" % R[i],
         "Psyfocus of your colonists on the pylon's map falls this many times as fast (meditation still fills it as usual).",
         "Mk. %s: Psyfokus sinkt x" % R[i],
         "Der Psyfokus deiner Kolonisten auf der Karte des Pylons sinkt so viel Mal schneller (Meditation füllt ihn weiter wie gewohnt).",
         "step=0.5", "hard=1,100")
for i in range(3):
    nrow("P", "heatRecovery[%d]" % i, "dndm.angelcrownHeatMk%d" % (i + 1), (0, 1), "Mk. %s: neural heat recovery" % R[i],
         "Share of the usual neural heat recovery your colonists keep on the pylon's map (100 % = no change).",
         "Mk. %s: Abbau der Neuralhitze" % R[i],
         "Anteil des üblichen Abbaus der Neuralhitze, den deine Kolonisten auf der Karte des Pylons behalten (100 % = keine Änderung).",
         "step=0.01")
