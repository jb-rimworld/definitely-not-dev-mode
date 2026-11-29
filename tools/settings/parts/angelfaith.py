# Settings of the area AngelFaith (Definitely Not Dev Mode 2.1). Runs inside tools/settings/spec.py (see the end of that file).
# Section first, then one group(...) per family with its rows. New keys: "dndm.angelfaith<Name>" (nrow / nb set the key).
section('angelfaith', 'AngelFaithModule', 'Angel: faith',
        'Ideology: doubt, schisms and rituals that never quite work.',
        'Engel: Glaube', 'Ideology: Zweifel, Spaltungen und Rituale, die nie ganz gelingen.',
        'Things/DNDM/Angel/Faith/AreaIcon', only='Ludeon.RimWorld.Ideology', only_name='Ideology', group='angeldlc')
group("Angel's Heresy Pulpit", "Engels-Ketzerkanzel")
nb("on[0]", "dndm.angelfaithOnHeresy", "Angel's Heresy Pulpit",
   "Shown in the architect menu; off hides it (built ones keep working).",
   "Engels-Ketzerkanzel", "Im Architektenmenü sichtbar; aus blendet sie aus (gebaute arbeiten weiter).")
for i in range(3):
    nrow("P", "certaintyPerDay[%d]" % i, "dndm.angelfaithCertaintyMk%d" % (i + 1), (0, 1), "Mk. %s: certainty lost per day" % R[i],
         "Certainty in their own ideoligion your colonists and slaves on the pulpit's map lose every day.",
         "Mk. %s: Gewissheit weniger pro Tag" % R[i],
         "Gewissheit in die eigene Ideologie, die deine Kolonisten und Sklaven auf der Karte der Kanzel jeden Tag verlieren.",
         "step=0.01")
nrow("P", "certaintyFloor", "dndm.angelfaithCertaintyFloor", (0, 1), "Certainty floor",
     "The pulpit never takes certainty below this; conversions by other believers can still go lower, as in vanilla.",
     "Untergrenze der Gewissheit",
     "Die Kanzel drückt die Gewissheit nie unter diesen Wert; Bekehrungen durch andere Gläubige können wie in Vanilla tiefer gehen.",
     "step=0.01")
nb("convertOften", "dndm.angelfaithConvertOften", "Other believers try to convert more often",
   "On a map with a pulpit, pawns of another ideoligion pick a conversion attempt on your colonists more often (factor per tier below).",
   "Andere Gläubige bekehren öfter",
   "Auf einer Karte mit Kanzel wählen Personen einer anderen Ideologie öfter einen Bekehrungsversuch bei deinen Kolonisten (Faktor je Stufe unten).")
for i in range(3):
    nrow("F", "convertFactor[%d]" % i, "dndm.angelfaithConvertMk%d" % (i + 1), (1, 20), "Mk. %s: conversion attempts x" % R[i],
         "How many times as often other believers try to convert your colonists on the pulpit's map.",
         "Mk. %s: Bekehrungsversuche x" % R[i],
         "So viel Mal öfter versuchen andere Gläubige, deine Kolonisten auf der Karte der Kanzel zu bekehren.",
         "step=0.5", "hard=1,100", "requires=dndm.angelfaithConvertOften:on")
group("Angel's Schism Stone", "Engels-Schismastein")
nb("on[1]", "dndm.angelfaithOnSchism", "Angel's Schism Stone",
   "Shown in the architect menu; off hides it (built ones keep working).",
   "Engels-Schismastein", "Im Architektenmenü sichtbar; aus blendet ihn aus (gebaute arbeiten weiter).")
nrow("F", "moodScale", "dndm.angelfaithMoodScale", (0, 3), "Precept mood penalties: share of the Angel's factor",
     "Negative thoughts from precepts of your colonists' own ideoligion are multiplied by the Angel's factor of the stone's tier times this (1 = x3 / x5 / x10 with the default factors; 0 = no change).",
     "Stimmungsabzüge der Gebote: Anteil am Engels-Faktor",
     "Negative Gedanken aus Geboten der eigenen Ideologie deiner Kolonisten werden mit dem Engels-Faktor der Stufe mal diesem Wert multipliziert (1 = x3 / x5 / x10 mit den Standard-Faktoren; 0 = keine Änderung).",
     "step=0.05", "hard=0,10")
nrow("F", "moodCap", "dndm.angelfaithMoodCap", (0, 100), "Precept mood penalties: at most (per thought)",
     "No single precept thought costs more mood than this through the stone; a thought that was already worse stays as it was (0 = no limit).",
     "Stimmungsabzüge der Gebote: höchstens (pro Gedanke)",
     "Kein einzelner Gebots-Gedanke kostet durch den Stein mehr Stimmung als das; ein Gedanke, der schon schlimmer war, bleibt, wie er war (0 = keine Grenze).",
     "step=1", "hard=0,100")
for i in range(3):
    nrow("P", "ritualPenalty[%d]" % i, "dndm.angelfaithRitualMk%d" % (i + 1), (0, 1), "Mk. %s: ritual quality minus" % R[i],
         "Points of quality every ritual on the stone's map loses at the end (never below the ritual's minimum); the ritual window shows it.",
         "Mk. %s: Ritualqualität minus" % R[i],
         "Qualitätspunkte, die jedes Ritual auf der Karte des Steins am Ende verliert (nie unter das Minimum des Rituals); das Ritualfenster zeigt es an.",
         "step=0.01")
