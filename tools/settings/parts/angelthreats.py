# Settings of the area AngelThreats (Definitely Not Dev Mode 2.1). Runs inside tools/settings/spec.py (see the end of that file).
# Section first, then one group(...) per family with its rows. New keys: "dndm.angelthreats<Name>" (nrow / nb set the key).
section('angelthreats', 'AngelThreatsModule', 'Angel: threats',
        'Bigger raids, raids that bring company, threats on request and a little extra danger now and then.',
        'Engel: Bedrohungen', 'Größere Raids, Raids mit Begleitung, Bedrohungen auf Bestellung und ab und zu etwas Extra-Gefahr.',
        'Things/DNDM/Angel/Threats/AreaIcon', group='angel')

_AT = "dndm.angelthreats"
group("Angel's threats: buildings", "Engels-Bedrohungen: Gebäude")
for _i, (_fam, _en, _de) in enumerate([("Herald", "Angel's Herald", "Engels-Herold"), ("Choir", "Angel's Choir", "Engels-Chor"),
                                        ("DoomAltar", "Angel's Doom Altar", "Engels-Verhängnisaltar"),
                                        ("Summoning", "Angel's Summoning Circle", "Engels-Beschwörungskreis"),
                                        ("Trumpet", "Angel's Trumpet", "Engels-Posaune")]):
    nb("on[%d]" % _i, _AT + "On" + _fam, _en, "Shown in the architect menu; off hides all three tiers (built ones keep working).",
       _de, "Im Architektenmenü sichtbar; aus blendet alle drei Stufen aus (gebaute arbeiten weiter).")

group("Angel's Herald", "Engels-Herold")
nb("heraldOwn", _AT + "HeraldOwn", "Own factors instead of the Angel's factors",
   "Off (default): the Herald multiplies threat points by the Angel's factor of its tier (General page, x3 / x5 / x10); on: by the three factors below.",
   "Eigene Faktoren statt der Engels-Faktoren",
   "Aus (Standard): Der Herold multipliziert die Bedrohungspunkte mit dem Engels-Faktor seiner Stufe (Seite Allgemein, x3 / x5 / x10); an: mit den drei Faktoren unten.")
for _i in range(3):
    nrow("L", "heraldFactor[%d]" % _i, _AT + "HeraldFactorMk" + R[_i], (1, 100), "Herald Mk. %s: threat points factor" % R[_i],
         "All threat points on the map are multiplied by this while a Herald Mk. %s stands (only with own factors on)." % R[_i],
         "Herold Mk. %s: Faktor Bedrohungspunkte" % R[_i],
         "Alle Bedrohungspunkte der Karte werden damit multipliziert, solange ein Herold Mk. %s steht (nur mit eigenen Faktoren)." % R[_i],
         "requires=" + _AT + "HeraldOwn:on")
nrow("F", "maxPoints", _AT + "MaxPoints", (500, 100000), "Most threat points the Angels allow",
     "Heralds, Doom Altars, Summoning Circles and the Choir never push one threat above this many points (vanilla's own points can still be higher), and the Choir's extra raids of one raid share this many between them. Factors stack below the cap: a Doom Altar's or Summoning Circle's points start from the map's points, which already carry a Herald's factor. Default 20,000.",
     "Höchstens so viele Bedrohungspunkte",
     "Herolde, Verhängnisaltäre, Beschwörungskreise und der Chor treiben eine Bedrohung nie über so viele Punkte (die eigenen Punkte von Vanilla können trotzdem höher sein), und die zusätzlichen Raids des Chors zu einem Raid teilen sich so viele. Unterhalb der Grenze multiplizieren sich die Faktoren: Verhängnisaltar und Beschwörungskreis gehen von den Punkten der Karte aus, in denen der Faktor eines Herolds schon steckt. Standard 20.000.",
     "step=500")

group("Angel's Choir", "Engels-Chor")
for _i in range(3):
    nrow("IF", "choirExtra[%d]" % _i, _AT + "ChoirExtraMk" + R[_i], (0, 10), "Choir Mk. %s: extra raids" % R[_i],
         "Every enemy raid on the map arrives with this many more raids of the same faction, each from its own side (default %d)." % (1, 2, 4)[_i],
         "Chor Mk. %s: zusätzliche Raids" % R[_i],
         "Jeder feindliche Raid auf der Karte kommt mit so vielen weiteren Raids derselben Fraktion, jeder von einer eigenen Seite (Standard %d)." % (1, 2, 4)[_i])
nrow("P", "choirShare", _AT + "ChoirShare", (0.1, 2), "Points of every extra raid",
     "Share of the original raid's points every extra raid gets (100 % = just as strong).",
     "Punkte jedes zusätzlichen Raids", "Anteil an den Punkten des ursprünglichen Raids, den jeder zusätzliche Raid bekommt (100 % = genauso stark).", "step=0.05")
nb("choirQuests", _AT + "ChoirQuests", "Quest raids bring company too",
   "Off (default): only raids of the storyteller and the Doom Altar are multiplied (the Summoning Circle and the Trumpet have their own switch below); on: quest raids as well.",
   "Auch Quest-Raids bringen Begleitung", "Aus (Standard): Nur Raids des Erzählers und des Verhängnisaltars werden vervielfacht (Beschwörungskreis und Posaune haben unten einen eigenen Schalter); an: auch Quest-Raids.")
nb("choirOwnThreats", _AT + "ChoirOwnThreats", "Summoning Circle and Trumpet raids bring company too",
   "Off (default): raids called by the Summoning Circle and the Trumpet come alone, with exactly the points those buildings promise; on: the Choir multiplies them as well. The Doom Altar's raids always get company.",
   "Auch Raids von Beschwörungskreis und Posaune bringen Begleitung",
   "Aus (Standard): Raids, die Beschwörungskreis und Posaune rufen, kommen allein, mit genau den Punkten, die diese Gebäude versprechen; an: Der Chor vervielfacht auch sie. Die Raids des Verhängnisaltars bekommen immer Begleitung.")
nb("choirAllLetters", _AT + "ChoirAllLetters", "One letter per extra raid",
   "Off (default): the first raid's letter says how many more are coming; on: every extra raid sends its own letter.",
   "Ein Brief pro zusätzlichem Raid", "Aus (Standard): Der Brief des ersten Raids sagt, wie viele noch kommen; an: Jeder zusätzliche Raid schickt einen eigenen Brief.")

_CATS = [("Raid", "Raids", "Raids"), ("Manhunter", "Manhunter packs and animal madness", "Rudel wild gewordener Tiere und Tierwahn"),
         ("Infestation", "Infestations", "Insektenbefälle"), ("MechCluster", "Mech clusters", "Mech-Cluster"),
         ("Anomaly", "Anomaly threats (shamblers, revenants, fleshbeasts ...)", "Anomalie-Bedrohungen (Shambler, Revenants, Fleischbestien ...)"),
         ("Other", "Other threats (crashed ship parts, modded threats ...)", "Sonstige Bedrohungen (Schiffsteile, Mod-Bedrohungen ...)")]
group("Angel's threats: what counts", "Engels-Bedrohungen: Was zählt")
for _i, (_c, _en, _de) in enumerate(_CATS):
    nb("heraldCat[%d]" % _i, _AT + "HeraldCat" + _c, "Herald counts for: " + _en,
       "On (default): the Herald's factor applies to this kind of threat. Off: those threats come with the points they would have had without a Herald. Approximate: a Herald's factor that the points cap clipped is taken out as a whole, and quest threats and what the Doom Altar, Summoning Circle and Trumpet fire are left alone.",
       "Herold zählt für: " + _de,
       "An (Standard): Der Faktor des Herolds gilt für diese Art von Bedrohung. Aus: Sie kommt mit den Punkten, die sie ohne Herold gehabt hätte. Ungefähr: Ein Faktor, den die Punktegrenze gekappt hat, wird ganz herausgerechnet; Quest-Bedrohungen und das, was Verhängnisaltar, Beschwörungskreis und Posaune auslösen, bleiben unberührt.")
for _i, (_c, _en, _de) in enumerate(_CATS):
    _on = _c in ("Raid", "Manhunter")
    nb("choirCat[%d]" % _i, _AT + "ChoirCat" + _c, "Choir brings company to: " + _en,
       "On: every threat of this kind that the storyteller (or the Doom Altar) sends arrives with the Choir's extra copies, each from its own spot. Default: %s. Anything but raids is capped by the number below." % ("on" if _on else "off"),
       "Chor bringt Begleitung zu: " + _de,
       "An: Jede Bedrohung dieser Art, die der Erzähler (oder der Verhängnisaltar) schickt, kommt mit den zusätzlichen Kopien des Chors, jede von einem eigenen Ort. Standard: %s. Alles außer Raids wird von der Zahl unten gedeckelt." % ("an" if _on else "aus"))
nrow("I", "choirNonRaidMax", _AT + "ChoirNonRaidMax", (1, 10), "Most extra copies of a threat that is not a raid",
     "A manhunter pack, infestation or mech cluster gets at most this many extra copies, however many raids the Choir's tier brings (default 2).",
     "Höchstens so viele Kopien einer Bedrohung, die kein Raid ist",
     "Ein Tierrudel, Insektenbefall oder Mech-Cluster bekommt höchstens so viele zusätzliche Kopien, egal wie viele Raids die Stufe des Chors bringt (Standard 2).")

group("Angel's Doom Altar", "Engels-Verhängnisaltar")
for _i in range(3):
    nrow("F", "doomCooldown[%d]" % _i, _AT + "DoomCooldownMk" + R[_i], (0, 30), "Doom Altar Mk. %s: cooldown (days)" % R[_i],
         "Days until the altar can call the next threat (default %s)." % ("3", "1", "0")[_i],
         "Verhängnisaltar Mk. %s: Abklingzeit (Tage)" % R[_i], "Tage, bis der Altar die nächste Bedrohung rufen kann (Standard %s)." % ("3", "1", "0")[_i],
         "step=0.25")
nrow("F", "doomAutoDays", _AT + "DoomAutoDays", (0.25, 60), "\"By itself\": days between threats",
     "An altar switched to \"by itself\" (off on every new altar) calls a random threat every this many days (default 5).",
     "„Von selbst“: Tage zwischen Bedrohungen",
     "Ein Altar auf „von selbst“ (bei jedem neuen Altar aus) ruft alle so viele Tage eine zufällige Bedrohung (Standard 5).", "step=0.25")

group("Angel's Summoning Circle", "Engels-Beschwörungskreis")
for _i in range(3):
    nrow("F", "summonDays[%d]" % _i, _AT + "SummonDaysMk" + R[_i], (0.1, 30), "Summoning Circle Mk. %s: days between summonings" % R[_i],
         "Days between two summonings of a Circle Mk. %s (default %s)." % (R[_i], ("4", "2", "1")[_i]),
         "Beschwörungskreis Mk. %s: Tage zwischen Beschwörungen" % R[_i],
         "Tage zwischen zwei Beschwörungen eines Kreises Mk. %s (Standard %s)." % (R[_i], ("4", "2", "1")[_i]), "step=0.1")
    nrow("P", "summonPoints[%d]" % _i, _AT + "SummonPointsMk" + R[_i], (0.1, 10), "Summoning Circle Mk. %s: strength" % R[_i],
         "Points of every summoning as a share of the map's threat points (default %s %%)." % ("50", "100", "200")[_i],
         "Beschwörungskreis Mk. %s: Stärke" % R[_i],
         "Punkte jeder Beschwörung als Anteil der Bedrohungspunkte der Karte (Standard %s %%)." % ("50", "100", "200")[_i], "step=0.05")
nb("summonMechs", _AT + "SummonMechs", "Summon mechanoids instead of animals",
   "Off (default): a manhunter pack of the biome's animals; on: a mechanoid raid (animals again where there are no mechanoids).",
   "Mechanoiden statt Tiere beschwören",
   "Aus (Standard): ein Rudel wild gewordener Tiere des Bioms; an: ein Mechanoiden-Raid (wieder Tiere, wo es keine Mechanoiden gibt).")

group("Angel's Trumpet", "Engels-Posaune")
for _i in range(3):
    nrow("F", "trumpetDays[%d]" % _i, _AT + "TrumpetDaysMk" + R[_i], (0.1, 30), "Trumpet Mk. %s: days between fanfares" % R[_i],
         "Days between two extra threats of a Trumpet Mk. %s (default %s)." % (R[_i], ("6", "3", "1")[_i]),
         "Posaune Mk. %s: Tage zwischen Fanfaren" % R[_i],
         "Tage zwischen zwei zusätzlichen Bedrohungen einer Posaune Mk. %s (Standard %s)." % (R[_i], ("6", "3", "1")[_i]), "step=0.1")
nrow("F", "trumpetFirstDays", _AT + "TrumpetFirstDays", (0, 30), "First fanfare after (days)",
     "The first extra threat comes this many days after the Trumpet was built (default 1).",
     "Erste Fanfare nach (Tagen)", "Die erste zusätzliche Bedrohung kommt so viele Tage nach dem Bau der Posaune (Standard 1).", "step=0.25")
nrow("P", "trumpetBigChance", _AT + "TrumpetBigChance", (0, 1), "Chance of a big threat",
     "Chance that a fanfare is a big threat (raid, siege, mech cluster ...) instead of a small one; respects \"big threats\" of the difficulty (default 40 %).",
     "Chance auf eine große Bedrohung",
     "Chance, dass eine Fanfare eine große statt einer kleinen Bedrohung ist (Raid, Belagerung, Mech-Cluster ...); beachtet „große Bedrohungen“ der Schwierigkeit (Standard 40 %).",
     "step=0.05")
