# Settings of the Devil's Bots (area MiscRobots, family Bots; Definitely Not Dev Mode 2.2). Runs inside tools/settings/spec.py.
# The section "miscrobots" is declared in spec.py; this part adds its rows below the Robot Station group.
# Defaults = the numbers tools/defgen/miscrobots_bots.py writes into the defs. New keys: "dndm.miscRobots<Name>".
_cur["sec"], _cur["cls"], _cur["grp"] = "miscrobots", "MiscRobotsModule", None
group("Devil's Bots", "Teufels-Bots")
nb("botsOn", "dndm.miscRobotsBotsOn", "Devil's Bots",
   "Shown in the architect menu: ten kinds of bot, Mk. I to III, each with its own free station; off hides them (built ones keep working).",
   "Teufels-Bots",
   "Im Architektenmenü sichtbar: zehn Bot-Arten, Mk. I bis III, jede mit eigener Gratis-Station; aus blendet sie aus (gebaute arbeiten weiter).")
nb("botInvincible", "dndm.miscRobotsBotInvincible", "Devil's bots take no damage",
   "On (default): nothing hurts a Devil's bot (an EMP can still stun it for a moment); off: they take damage like any robot.",
   "Teufels-Bots nehmen keinen Schaden",
   "An (Standard): Nichts verletzt einen Teufels-Bot (ein EMP kann ihn noch kurz betäuben); aus: Sie nehmen Schaden wie jeder Roboter.")
nb("botNoBattery", "dndm.miscRobotsBotNoBattery", "Devil's bots never need a charge",
   "On (default): the battery drains at the smallest rate the game allows (a ten-thousandth); off: they drain and recharge like any robot.",
   "Teufels-Bots müssen nie laden",
   "An (Standard): Der Akku leert sich mit der kleinsten Rate, die das Spiel erlaubt (ein Zehntausendstel); aus: Sie entladen und laden wie jeder Roboter.")
nb("botAutoSpawn", "dndm.miscRobotsBotAutoSpawn", "A new station sends its bot out by itself",
   "On (default): the bot rolls out as soon as its station stands; off: press the station's own button.",
   "Eine neue Station schickt ihren Bot von selbst los",
   "An (Standard): Der Bot rollt heraus, sobald seine Station steht; aus: Drück den Knopf der Station.")
for i, dv in enumerate((3, 6, 12)):
    nrow("L", "botWorkSpeed[%d]" % i, "dndm.miscRobotsBotWorkSpeed" + R[i], (0.1, 100), "Work speed Mk. %s" % R[i],
         "Global work speed of a Devil's bot Mk. %s (default x%d)." % (R[i], dv),
         "Arbeitstempo Mk. %s" % R[i], "Globales Arbeitstempo eines Teufels-Bots Mk. %s (Standard x%d)." % (R[i], dv), "hard=0.1,1000")
for i, dv in enumerate((8, 14, 24)):
    nrow("F", "botMoveSpeed[%d]" % i, "dndm.miscRobotsBotMoveSpeed" + R[i], (1, 60), "Move speed Mk. %s (cells per second)" % R[i],
         "Move speed of a Devil's bot Mk. %s; a colonist walks about 4.6 (default %d)." % (R[i], dv),
         "Bewegungstempo Mk. %s (Felder pro Sekunde)" % R[i],
         "Bewegungstempo eines Teufels-Bots Mk. %s; ein Kolonist geht etwa 4,6 (Standard %d)." % (R[i], dv), "step=0.5", "hard=0.5,200")
for i, dv in enumerate((150, 600, 3000)):
    nrow("L", "botCarry[%d]" % i, "dndm.miscRobotsBotCarry" + R[i], (10, 10000), "Carrying capacity Mk. %s" % R[i],
         "How much a Devil's bot Mk. %s carries in one trip (default %d)." % (R[i], dv),
         "Tragkraft Mk. %s" % R[i], "Wie viel ein Teufels-Bot Mk. %s auf einmal trägt (Standard %d)." % (R[i], dv), "hard=1,100000")
for i, dv in enumerate((12, 20, 20)):
    nrow("I", "botSkill[%d]" % i, "dndm.miscRobotsBotSkill" + R[i], (0, 20), "Skill level Mk. %s" % R[i],
         "Every skill of a Devil's bot Mk. %s sits at this level, it never learns and never forgets (default %d)." % (R[i], dv),
         "Fertigkeitsstufe Mk. %s" % R[i],
         "Jede Fertigkeit eines Teufels-Bots Mk. %s steht auf dieser Stufe, er lernt nie und vergisst nie (Standard %d)." % (R[i], dv), "hard=0,20")
