# Settings of the area AngelDBH (Definitely Not Dev Mode 2.1). Runs inside tools/settings/spec.py (see the end of that file).
# Section first, then one group(...) per family with its rows. New keys: "dndm.angeldbh<Name>" (nrow / nb set the key).
section('angeldbh', 'AngelDBHModule', 'Angel: plumbing',
        'Dubs Bad Hygiene: colonists who need the toilet and the shower far more often.',
        'Engel: Sanitär', 'Dubs Bad Hygiene: Kolonisten, die viel öfter aufs Klo und unter die Dusche müssen.',
        'Things/DNDM/Angel/DBH/AreaIcon', only='Dubwise.DubsBadHygiene', only_name='Dubs Bad Hygiene', group='angelmods')

group("Angel's Leaky Pipe", "Engels-Leckrohr")
for _i in range(3):
    nrow("L", "leakFactor[%d]" % _i, "dndm.angeldbhLeakFactor%d" % (_i + 1), (1, 20),
         "Mk. %s: bladder and hygiene fall x" % R[_i],
         "How many times faster the bladder and hygiene of your colonists fall while a Leaky Pipe Mk. %s works on the map (default %s). The strongest pipe counts, pipes never add up." % (R[_i], ("1.5", "2.5", "4")[_i]),
         "Mk. %s: Blase und Hygiene fallen x" % R[_i],
         "Wie viel schneller Blase und Hygiene deiner Kolonisten fallen, solange ein Leckrohr Mk. %s auf der Karte arbeitet (Standard %s). Das stärkste Rohr zählt, Rohre addieren sich nie." % (R[_i], ("1,5", "2,5", "4")[_i]),
         "step=0.1")
nb("leakBladder", "dndm.angeldbhLeakBladder", "Affects the bladder",
   "The pipe speeds up the bladder need; off leaves it to Dubs Bad Hygiene.",
   "Betrifft die Blase", "Das Rohr beschleunigt das Bedürfnis Blase; aus überlässt es Dubs Bad Hygiene.")
nb("leakHygiene", "dndm.angeldbhLeakHygiene", "Affects hygiene",
   "The pipe speeds up the hygiene need; off leaves it to Dubs Bad Hygiene.",
   "Betrifft die Hygiene", "Das Rohr beschleunigt das Bedürfnis Hygiene; aus überlässt es Dubs Bad Hygiene.")
