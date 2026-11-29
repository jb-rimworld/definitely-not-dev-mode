# Settings of the area AngelCE (Definitely Not Dev Mode 2.1). Runs inside tools/settings/spec.py (see the end of that file).
# Section first, then one group(...) per family with its rows. New keys: "dndm.angelce<Name>" (nrow / nb set the key).
section('angelce', 'AngelCEModule', 'Angel: quartermaster',
        'Combat Extended: ammunition that goes missing from your stores.',
        'Engel: Quartiermeister', 'Combat Extended: Munition, die aus deinen Lagern verschwindet.',
        'Things/DNDM/Angel/CE/AreaIcon', only='CETeam.CombatExtended', only_name='Combat Extended', group='angelmods')
