# Settings of the area AngelVPE (Definitely Not Dev Mode 2.1). Runs inside tools/settings/spec.py (see the end of that file).
# Section first, then one group(...) per family with its rows. New keys: "dndm.angelvpe<Name>" (nrow / nb set the key).
section('angelvpe', 'AngelVPEModule', 'Angel: psycasts',
        'Vanilla Psycasts Expanded: psycasters who learn slower and run hot.',
        'Engel: Psycasts', 'Vanilla Psycasts Expanded: Psycaster, die langsamer lernen und heiß laufen.',
        'Things/DNDM/Angel/VPE/AreaIcon', only='VanillaExpanded.VPsycastsE', only_name='Vanilla Psycasts Expanded', group='angelmods')

group("Angel's Psychic Censor", "Engels-Psychozensor")
for _i in range(3):
    nrow("L", "xpFactor[%d]" % _i, "dndm.angelvpeXpFactor%d" % (_i + 1), (0.01, 1),
         "Mk. %s: psycaster experience x" % R[_i],
         "How much of the psycaster experience your colonists gain is left while a Psychic Censor Mk. %s works on the map (default %s). The strongest censor counts." % (R[_i], ("0.5", "0.25", "0.1")[_i]),
         "Mk. %s: Psycaster-Erfahrung x" % R[_i],
         "Wie viel der Psycaster-Erfahrung, die deine Kolonisten sammeln, übrig bleibt, solange ein Psychozensor Mk. %s auf der Karte arbeitet (Standard %s). Der stärkste Zensor zählt." % (R[_i], ("0,5", "0,25", "0,1")[_i]),
         "step=0.05")
for _i in range(3):
    nrow("L", "heatFactor[%d]" % _i, "dndm.angelvpeHeatFactor%d" % (_i + 1), (1, 10),
         "Mk. %s: neural heat per psycast x" % R[_i],
         "How many times more neural heat every psycast of your colonists produces while a Psychic Censor Mk. %s works on the map (default %s)." % (R[_i], ("1.5", "2", "3")[_i]),
         "Mk. %s: Neuralhitze je Psycast x" % R[_i],
         "Wie viel mehr Neuralhitze jeder Psycast deiner Kolonisten erzeugt, solange ein Psychozensor Mk. %s auf der Karte arbeitet (Standard %s)." % (R[_i], ("1,5", "2", "3")[_i]),
         "step=0.1")
