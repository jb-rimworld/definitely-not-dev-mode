# Settings of the area AngelCE (Definitely Not Dev Mode 2.1). Runs inside tools/settings/spec.py (see the end of that file).
# Section first, then one group(...) per family with its rows. New keys: "dndm.angelce<Name>" (nrow / nb set the key).
section('angelce', 'AngelCEModule', 'Angel: quartermaster',
        'Combat Extended: ammunition that goes missing from your stores.',
        'Engel: Quartiermeister', 'Combat Extended: Munition, die aus deinen Lagern verschwindet.',
        'Things/DNDM/Angel/CE/AreaIcon', only='CETeam.CombatExtended', only_name='Combat Extended', group='angelmods')

group("Angel's Quartermaster", "Engels-Quartiermeister")
for _i in range(3):
    nrow("P", "auditShare[%d]" % _i, "dndm.angelceAuditShare%d" % (_i + 1), (0.01, 0.9),
         "Mk. %s: ammunition taken a day" % R[_i],
         "Share of every ammunition stack on the map that vanishes \"for audit\" at midnight while a Quartermaster Mk. %s works (default %s %%)." % (R[_i], ("3", "8", "20")[_i]),
         "Mk. %s: Munition pro Tag" % R[_i],
         "Anteil jedes Munitionsstapels auf der Karte, der um Mitternacht „zur Prüfung“ verschwindet, solange ein Quartiermeister Mk. %s arbeitet (Standard %s %%)." % (R[_i], ("3", "8", "20")[_i]),
         "step=0.01")
for _i in range(3):
    nrow("L", "reloadSlower[%d]" % _i, "dndm.angelceReloadSlower%d" % (_i + 1), (1, 10),
         "Mk. %s: reloading takes x" % R[_i],
         "How many times longer your colonists need to reload while a Quartermaster Mk. %s works on the map (default %s)." % (R[_i], ("1.5", "2", "3")[_i]),
         "Mk. %s: Nachladen dauert x" % R[_i],
         "Wie viel länger deine Kolonisten zum Nachladen brauchen, solange ein Quartiermeister Mk. %s auf der Karte arbeitet (Standard %s)." % (R[_i], ("1,5", "2", "3")[_i]),
         "step=0.1")
nb("auditCarried", "dndm.angelceAuditCarried", "Audit what colonists carry",
   "Off (default): only ammunition lying around or in storage vanishes; on: what your colonists carry in their inventory is audited too.",
   "Auch Getragenes prüfen", "Aus (Standard): Nur Munition, die herumliegt oder im Lager ist, verschwindet; an: Auch was deine Kolonisten im Inventar tragen, wird geprüft.")
