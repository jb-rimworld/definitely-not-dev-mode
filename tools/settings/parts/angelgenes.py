# Settings of the area AngelGenes (Definitely Not Dev Mode 2.1). Runs inside tools/settings/spec.py (see the end of that file).
# Section first, then one group(...) per family with its rows. New keys: "dndm.angelgenes<Name>" (nrow / nb set the key).
section('angelgenes', 'AngelGenesModule', 'Angel: genes',
        'Biotech: bad genes on request, smog and weaker mechanitors.',
        'Engel: Gene', 'Biotech: schlechte Gene auf Wunsch, Smog und schwächere Mechanitoren.',
        'Things/DNDM/Angel/Genes/AreaIcon', only='Ludeon.RimWorld.Biotech', only_name='Biotech', group='angeldlc')
