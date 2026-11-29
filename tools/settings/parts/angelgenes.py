# Settings of the area AngelGenes (Definitely Not Dev Mode 2.1). Runs inside tools/settings/spec.py (see the end of that file).
# Section first, then one group(...) per family with its rows. New keys: "dndm.angelgenes<Name>" (nrow / nb set the key).
section('angelgenes', 'AngelGenesModule', 'Angel: genes',
        'Biotech: bad genes on request, smog and weaker mechanitors.',
        'Engel: Gene', 'Biotech: schlechte Gene auf Wunsch, Smog und schwächere Mechanitoren.',
        'Things/DNDM/Angel/Genes/AreaIcon', only='Ludeon.RimWorld.Biotech', only_name='Biotech', group='angeldlc')
group("Buildings", "Gebäude")
for i, (fam, en, de) in enumerate([("Mutation", "Angel's Mutation Chamber", "Engels-Mutationskammer"),
                                   ("Smog", "Angel's Smog Stack", "Engels-Smogschlot"),
                                   ("Leech", "Angel's Bandwidth Leech", "Engels-Bandbreitenegel")]):
    nb("on[%d]" % i, "dndm.angelgenesOn" + fam, en, "Shown in the architect menu; off hides it (built ones keep working).",
       de, "Im Architektenmenü sichtbar; aus blendet es aus (gebaute arbeiten weiter).")
group("Angel's Mutation Chamber", "Engels-Mutationskammer")
for i in range(3):
    nrow("I", "mutationGenes[%d]" % i, "dndm.angelgenesMutationGenes%d" % (i + 1), (1, 10), "Bad genes per use, Mk. %s" % R[i],
         "How many random bad genes one use of a Mk. %s chamber writes into the picked pawn (fewer if they already have the rest)." % R[i],
         "Schlechte Gene je Anwendung, Mk. %s" % R[i],
         "Wie viele zufällige schlechte Gene eine Anwendung der Kammer Mk. %s dem gewählten Pawn einschreibt (weniger, wenn er den Rest schon hat)." % R[i],
         "hard=1,20")
nb("mutationModGenes", "dndm.angelgenesMutationModGenes", "Also bad genes of other mods",
   "On (default): every gene with a metabolism bonus counts as a flaw, also those of other mods; off: only official genes.",
   "Auch schlechte Gene anderer Mods", "An (Standard): Jedes Gen mit Stoffwechsel-Bonus gilt als Makel, auch die anderer Mods; aus: nur offizielle Gene.")
nb("mutationPrisoners", "dndm.angelgenesMutationPrisoners", "Prisoners and slaves can be picked",
   "On (default): the chamber also improves prisoners and slaves of the colony.",
   "Gefangene und Sklaven wählbar", "An (Standard): Die Kammer verbessert auch Gefangene und Sklaven der Kolonie.")
nb("mutationMood", "dndm.angelgenesMutationMood", "Mood memory \"angelically improved\"",
   "On (default): the improved pawn feels it for 5 days (-4 / -8 / -15 mood by the chamber's tier).",
   "Erinnerung „engelhaft verbessert“", "An (Standard): Der verbesserte Pawn spürt es 5 Tage lang (-4 / -8 / -15 Stimmung je nach Stufe der Kammer).")
group("Angel's Smog Stack", "Engels-Smogschlot")
for i, dv in enumerate((3, 8, 20)):
    nrow("L", "smogCellsPerDay[%d]" % i, "dndm.angelgenesSmogCellsPerDay%d" % (i + 1), (0.5, 500), "Polluted cells a day, Mk. %s" % R[i],
         "Cells a Mk. %s stack pollutes per day, nearest first (default %d)." % (R[i], dv),
         "Verschmutzte Felder am Tag, Mk. %s" % R[i], "Felder, die ein Schlot Mk. %s pro Tag verschmutzt, die nächsten zuerst (Standard %d)." % (R[i], dv),
         "hard=0,100000")
group("Angel's Bandwidth Leech", "Engels-Bandbreitenegel")
for i, dv in enumerate((2, 5, 10)):
    nrow("IF", "leechBandwidth[%d]" % i, "dndm.angelgenesLeechBandwidth%d" % (i + 1), (0, 30), "Bandwidth taken, Mk. %s" % R[i],
         "Mech bandwidth every mechanitor of yours on the map loses to a Mk. %s leech (default %d)." % (R[i], dv),
         "Abgezogene Bandbreite, Mk. %s" % R[i], "Mech-Bandbreite, die jeder deiner Mechanitoren auf der Karte an einen Egel Mk. %s verliert (Standard %d)." % (R[i], dv),
         "step=1", "hard=0,1000")
for i, dv in enumerate((80, 60, 40)):
    nrow("P", "leechWorkFactor[%d]" % i, "dndm.angelgenesLeechWorkFactor%d" % (i + 1), (0.05, 1), "Mech work speed, Mk. %s" % R[i],
         "Global work speed of your mechs on a map with a Mk. %s leech (default %d %%)." % (R[i], dv),
         "Mech-Arbeitstempo, Mk. %s" % R[i], "Globales Arbeitstempo deiner Mechs auf einer Karte mit einem Egel Mk. %s (Standard %d %%)." % (R[i], dv),
         "hard=0.01,1")
nb("leechKeepUsed", "dndm.angelgenesLeechKeepUsed", "Only spare bandwidth",
   "On (default): the leech never takes bandwidth that controlled mechs use, so nobody loses a mech to it; off: it takes everything, and mechs without bandwidth lose their overseer.",
   "Nur freie Bandbreite", "An (Standard): Der Egel nimmt nie Bandbreite, die gesteuerte Mechs brauchen, niemand verliert also einen Mech; aus: Er nimmt alles, und Mechs ohne Bandbreite verlieren ihren Aufseher.")
