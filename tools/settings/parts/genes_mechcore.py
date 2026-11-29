# Settings of the Devil's Mechs (area Genes, family MechCore; Definitely Not Dev Mode 2.2). Runs inside tools/settings/spec.py.
# The section "genes" is declared in spec.py; this part adds the family switch and its group. New keys: "dndm.genes<Name>".
_cur["sec"], _cur["cls"], _cur["grp"] = "genes", "GenesModule", None
group("Devil's Mechs", "Teufels-Mechs")
nb("on[7]", "dndm.genesOnMechCore", "Devil's Core (mechs without mechanitor)",
   "The Devil's Gestator also offers a Devil's Core Mk. I to III instead of a mechanitor; off hides that choice (mechs that already have one keep it working).",
   "Teufelskern (Mechs ohne Mechanitor)",
   "Der Teufels-Mech-Gestator bietet statt eines Mechanitors auch einen Teufelskern Mk. I bis III an; aus blendet diese Wahl aus (Mechs, die schon einen haben, behalten ihn in Betrieb).")
nb("mechInvincible", "dndm.genesMechInvincible", "Devil's mechs take no damage",
   "On (default): bullets, blades and bombs do nothing to a mech with a Devil's Core; off: it gets hurt like any mech (the core still mends it).",
   "Teufels-Mechs nehmen keinen Schaden",
   "An (Standard): Kugeln, Klingen und Bomben tun einem Mech mit Teufelskern nichts; aus: Er wird verletzt wie jeder Mech (der Kern flickt ihn trotzdem).")
nb("mechNoEnergy", "dndm.genesMechNoEnergy", "Devil's mechs never need a charge",
   "On (default): a mech with a Devil's Core uses no energy and stays full; off: it drains and charges like any mech.",
   "Teufels-Mechs müssen nie laden",
   "An (Standard): Ein Mech mit Teufelskern verbraucht keine Energie und bleibt voll; aus: Er entlädt und lädt wie jeder Mech.")
nb("mechAllWork", "dndm.genesMechAllWork", "Devil's mechs do every mech job",
   "On (default): a mech with a Devil's Core may do every job any mech can do (hauling, building, mining, growing, crafting, doctoring ...), a militor that sweeps the floor between raids; off: only its own race's jobs.",
   "Teufels-Mechs machen jede Mech-Arbeit",
   "An (Standard): Ein Mech mit Teufelskern darf jede Arbeit machen, die irgendein Mech kann (Tragen, Bauen, Bergbau, Anbau, Handwerk, Doktor ...), ein Militor, der zwischen den Raids fegt; aus: nur die Arbeiten seiner eigenen Art.")
for i, dv in enumerate((2, 4, 8)):
    nrow("L", "mechWorkSpeed[%d]" % i, "dndm.genesMechWorkSpeed" + R[i], (0.1, 100), "Work speed Mk. %s" % R[i],
         "Global work speed of a mech with a Devil's Core Mk. %s (default x%d)." % (R[i], dv),
         "Arbeitstempo Mk. %s" % R[i], "Globales Arbeitstempo eines Mechs mit Teufelskern Mk. %s (Standard x%d)." % (R[i], dv), "hard=0.1,1000")
for i, dv in enumerate((1, 3, 6)):
    nrow("F", "mechMoveBonus[%d]" % i, "dndm.genesMechMoveBonus" + R[i], (0, 30), "Extra move speed Mk. %s (cells per second)" % R[i],
         "Added to the move speed of a mech with a Devil's Core Mk. %s (default +%d)." % (R[i], dv),
         "Zusätzliches Bewegungstempo Mk. %s (Felder pro Sekunde)" % R[i],
         "Wird zum Bewegungstempo eines Mechs mit Teufelskern Mk. %s addiert (Standard +%d)." % (R[i], dv), "step=0.5", "hard=0,100")
nrow("F", "mechHealPerPulse", "dndm.genesMechHealPerPulse", (0, 100), "Repair per pulse",
     "Wound severity a Devil's Core mends every 250 ticks (default 5; 0 = old wounds stay).",
     "Reparatur pro Impuls", "Wundschwere, die ein Teufelskern alle 250 Ticks flickt (Standard 5; 0 = alte Wunden bleiben).", "step=0.5", "hard=0,1000")
