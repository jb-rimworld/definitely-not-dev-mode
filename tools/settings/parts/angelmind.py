# Settings of the area AngelMind (Definitely Not Dev Mode 2.1). Runs inside tools/settings/spec.py (see the end of that file).
# Section first, then one group(...) per family with its rows. New keys: "dndm.angelmind<Name>" (nrow / nb set the key).
section('angelmind', 'AngelMindModule', 'Angel: mind',
        'Colonists who are sadder, slower to learn, sleepless, always hungry, closer to breaking and quick to quarrel.',
        'Engel: Geist', 'Kolonisten, die trauriger sind, langsamer lernen, nicht schlafen, immer Hunger haben, schneller zusammenbrechen und gern streiten.',
        'Things/DNDM/Angel/Mind/AreaIcon', group='angel')

# ---- families: switches first, then per family radius / strength per tier (0 cells = the whole map) ----------------------------
FAMS = [("Sermon", "Angel's Sermon Speaker", "Engels-Predigtlautsprecher"),
        ("Dimwit", "Angel's Dimwit Field", "Engels-Dummfeld"),
        ("Insomnia", "Angel's Insomnia Chime", "Engels-Schlaflos-Glöckchen"),
        ("Glutton", "Angel's Glutton Bell", "Engels-Gierglocke"),
        ("BreakingPoint", "Angel's Breaking Point Shrine", "Engels-Bruchpunkt-Schrein"),
        ("Gossip", "Angel's Gossip Bench", "Engels-Tratschbank")]

group("Buildings", "Gebäude")
for i, (fam, en, de) in enumerate(FAMS):
    nb("on[%d]" % i, "dndm.angelmindOn" + fam, en,
       "Shown in the architect menu; off hides all three tiers (built ones keep working unless switched-off areas also stop).",
       de, "Im Architektenmenü sichtbar; aus blendet alle drei Stufen aus (gebaute arbeiten weiter, außer ausgeschaltete Bereiche stoppen auch).")


def radius_rows(field, fam, en_fam, de_fam, defaults):
    for i in range(3):
        nrow("F", "%s[%d]" % (field, i), "dndm.angelmind%sRadius%s" % (fam, R[i]), (0, 60),
             "Reach Mk. %s (cells)" % R[i],
             "Cells around the %s Mk. %s that it reaches (0 = the whole map). Default %s." % (en_fam, R[i], "the whole map" if defaults[i] == 0 else "%d" % defaults[i]),
             "Reichweite Mk. %s (Felder)" % R[i],
             "Felder um %s Mk. %s, die erreicht werden (0 = die ganze Karte). Standard: %s." % (de_fam, R[i], "die ganze Karte" if defaults[i] == 0 else "%d" % defaults[i]),
             "step=1")


# --- Sermon Speaker -------------------------------------------------------------------------------------------------------------
group("Angel's Sermon Speaker", "Engels-Predigtlautsprecher")
radius_rows("sermonRadius", "Sermon", "Sermon Speaker", "den Predigtlautsprecher", (10, 16, 0))
for i, d in enumerate((6, 15, 40)):
    nrow("F", "sermonMood[%d]" % i, "dndm.angelmindSermonMood" + R[i], (0, 100), "Mood penalty Mk. %s" % R[i],
         "Mood points everyone in reach loses to the endless sermon at Mk. %s (default %d)." % (R[i], d),
         "Stimmungsabzug Mk. %s" % R[i],
         "Stimmungspunkte, die alle in Reichweite durch die endlose Predigt bei Mk. %s verlieren (Standard %d)." % (R[i], d), "step=1")

# --- Dimwit Field ---------------------------------------------------------------------------------------------------------------
group("Angel's Dimwit Field", "Engels-Dummfeld")
radius_rows("dimwitRadius", "Dimwit", "Dimwit Field", "das Dummfeld", (8, 14, 0))
for i, d in enumerate((0.5, 0.25, 0.1)):
    nrow("L", "dimwitLearn[%d]" % i, "dndm.angelmindDimwitLearn" + R[i], (0.02, 1), "Learning speed Mk. %s" % R[i],
         "Factor on the learning speed (skill experience) of everyone in reach at Mk. %s (default %s)." % (R[i], ("%g" % d)),
         "Lerntempo Mk. %s" % R[i],
         "Faktor auf das Lerntempo (Fertigkeits-Erfahrung) aller in Reichweite bei Mk. %s (Standard %s)." % (R[i], ("%g" % d).replace(".", ",")), "hard=0.01,1")
for i, d in enumerate((5, 15, 30)):
    nrow("P", "dimwitConsc[%d]" % i, "dndm.angelmindDimwitConsc" + R[i], (0, 0.9), "Consciousness lost Mk. %s" % R[i],
         "Consciousness taken away from everyone in reach at Mk. %s, in percentage points (default %d %%)." % (R[i], d),
         "Bewusstsein verloren Mk. %s" % R[i],
         "Bewusstsein, das allen in Reichweite bei Mk. %s genommen wird, in Prozentpunkten (Standard %d %%)." % (R[i], d), "step=0.01")
nb("dimwitDecay", "dndm.angelmindDimwitDecay", "Skills also fade faster",
   "Off (default): the field only slows learning. On: the vanilla skill decay (from skill level 10 up) also runs several times faster for everyone in reach.",
   "Fertigkeiten verfallen auch schneller",
   "Aus (Standard): Das Feld bremst nur das Lernen. An: Der Vanilla-Verfall der Fertigkeiten (ab Stufe 10) läuft für alle in Reichweite auch mehrfach schneller.")
for i, d in enumerate((2, 5, 10)):
    nrow("F", "dimwitDecayFactor[%d]" % i, "dndm.angelmindDimwitDecayFactor" + R[i], (1, 20), "Skill decay factor Mk. %s" % R[i],
         "How many times faster skills fade at Mk. %s when \"Skills also fade faster\" is on (default x%d)." % (R[i], d),
         "Verfallsfaktor Fertigkeiten Mk. %s" % R[i],
         "Um wie viel schneller Fertigkeiten bei Mk. %s verfallen, wenn „Fertigkeiten verfallen auch schneller“ an ist (Standard x%d)." % (R[i], d), "step=1")

# --- Insomnia Chime -------------------------------------------------------------------------------------------------------------
group("Angel's Insomnia Chime", "Engels-Schlaflos-Glöckchen")
radius_rows("insomniaRadius", "Insomnia", "Insomnia Chime", "das Schlaflos-Glöckchen", (10, 16, 0))
for i, d in enumerate((1.5, 2.5, 4)):
    nrow("F", "insomniaRest[%d]" % i, "dndm.angelmindInsomniaRest" + R[i], (1, 10), "Tiredness factor Mk. %s" % R[i],
         "How many times faster everyone in reach gets tired while awake at Mk. %s (default x%g)." % (R[i], d),
         "Müdigkeitsfaktor Mk. %s" % R[i],
         "Um wie viel schneller alle in Reichweite wach müde werden bei Mk. %s (Standard x%s)." % (R[i], ("%g" % d).replace(".", ",")), "step=0.1")
for i, d in enumerate((0, 12, 4)):
    nrow("F", "insomniaWakeHours[%d]" % i, "dndm.angelmindInsomniaWake" + R[i], (0, 48), "Wakes sleepers about every ... hours, Mk. %s" % R[i],
         "On average one wake-up per this many hours of sleep for everyone sleeping in reach at Mk. %s (0 = never; default %d)." % (R[i], d),
         "Weckt Schlafende etwa alle ... Stunden, Mk. %s" % R[i],
         "Im Mittel ein Aufwecken pro so vielen Stunden Schlaf für alle Schlafenden in Reichweite bei Mk. %s (0 = nie; Standard %d)." % (R[i], d), "step=0.5")

# --- Glutton Bell ---------------------------------------------------------------------------------------------------------------
group("Angel's Glutton Bell", "Engels-Gierglocke")
radius_rows("gluttonRadius", "Glutton", "Glutton Bell", "die Gierglocke", (10, 16, 0))
for i, d in enumerate((1.5, 2.5, 4)):
    nrow("F", "gluttonRate[%d]" % i, "dndm.angelmindGluttonRate" + R[i], (1, 10), "Hunger factor Mk. %s" % R[i],
         "How many times faster everyone in reach gets hungry at Mk. %s (default x%g)." % (R[i], d),
         "Hungerfaktor Mk. %s" % R[i],
         "Um wie viel schneller alle in Reichweite bei Mk. %s hungrig werden (Standard x%s)." % (R[i], ("%g" % d).replace(".", ",")), "step=0.1")

# --- Breaking Point Shrine ------------------------------------------------------------------------------------------------------
group("Angel's Breaking Point Shrine", "Engels-Bruchpunkt-Schrein")
radius_rows("breakRadius", "Break", "Breaking Point Shrine", "den Bruchpunkt-Schrein", (8, 14, 0))
for i, d in enumerate((5, 12, 25)):
    nrow("P", "breakOffset[%d]" % i, "dndm.angelmindBreakOffset" + R[i], (0, 0.5), "Break threshold raised Mk. %s" % R[i],
         "How far the mental break threshold rises for everyone in reach at Mk. %s, in mood points of 100 (default %d %%). The game itself caps the threshold at 50 %%." % (R[i], d),
         "Bruchschwelle angehoben Mk. %s" % R[i],
         "Wie weit die Schwelle für psychische Zusammenbrüche bei Mk. %s für alle in Reichweite steigt, in Stimmungspunkten von 100 (Standard %d %%). Das Spiel selbst begrenzt die Schwelle auf 50 %%." % (R[i], d), "step=0.01")

# --- Gossip Bench ---------------------------------------------------------------------------------------------------------------
group("Angel's Gossip Bench", "Engels-Tratschbank")
radius_rows("gossipRadius", "Gossip", "Gossip Bench", "die Tratschbank", (8, 12, 18))
for i, d in enumerate((8, 4, 2)):
    nrow("F", "gossipHours[%d]" % i, "dndm.angelmindGossipHours" + R[i], (0.5, 48), "Insult about every ... hours, Mk. %s" % R[i],
         "On average one colonist in reach insults a neighbour per this many hours at Mk. %s (default %d)." % (R[i], d),
         "Beleidigung etwa alle ... Stunden, Mk. %s" % R[i],
         "Im Mittel beleidigt pro so vielen Stunden eine Kolonistin oder ein Kolonist in Reichweite bei Mk. %s eine Nachbarin oder einen Nachbarn (Standard %d)." % (R[i], d), "step=0.5")
for i, d in enumerate((3, 10, 30)):
    nrow("L", "gossipFight[%d]" % i, "dndm.angelmindGossipFight" + R[i], (1, 100), "Social fight chance factor Mk. %s" % R[i],
         "Factor on the chance that an insult turns into a social fight for everyone in reach at Mk. %s (default x%d)." % (R[i], d),
         "Faktor Schlägereichance Mk. %s" % R[i],
         "Faktor auf die Chance, dass eine Beleidigung für alle in Reichweite bei Mk. %s zur Schlägerei wird (Standard x%d)." % (R[i], d), "hard=1,100")
for i, d in enumerate((5, 10, 20)):
    nrow("F", "gossipOpinion[%d]" % i, "dndm.angelmindGossipOpinion" + R[i], (0, 100), "Opinion lost by gossip Mk. %s" % R[i],
         "Opinion of the gossiper that the listener loses at Mk. %s (default %d)." % (R[i], d),
         "Meinung durch Tratsch verloren Mk. %s" % R[i],
         "Meinung über den Tratschenden, die der Zuhörer bei Mk. %s verliert (Standard %d)." % (R[i], d), "step=1")
