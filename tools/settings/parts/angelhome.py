# Settings of the area AngelHome (Definitely Not Dev Mode 2.1). Runs inside tools/settings/spec.py (see the end of that file).
# Section first, then one group(...) per family with its rows. New keys: "dndm.angelhome<Name>" (nrow / nb set the key).
section('angelhome', 'AngelHomeModule', 'Angel: home',
        'Floors that slow only your people, turrets that aim only at them, a beacon that heals your enemies, a tithe and an ugly mirror.',
        'Engel: Zuhause', 'Böden, die nur deine Leute bremsen, Geschütze, die nur auf sie zielen, ein Leuchtfeuer, das Feinde heilt, ein Zehnt und ein hässlicher Spiegel.',
        'Things/DNDM/Angel/Home/AreaIcon', group='angel')

# ---- the five family switches (architect menu; what stands keeps working)
group("Buildings", "Gebäude")
for i, (fam, en, de) in enumerate([("FeatherFloor", "Angel's Feather Floor", "Engels-Federboden"),
                                   ("Turret", "Angel's Righteous Turret", "Engels-Mahngeschütz"),
                                   ("Mercy", "Angel's Mercy Beacon", "Engels-Gnadenleuchte"),
                                   ("Tithe", "Angel's Tithe Box", "Engels-Zehntkasten"),
                                   ("Vanity", "Angel's Vanity Mirror", "Engels-Eitelkeitsspiegel")]):
    nb("on[%d]" % i, "dndm.angelhomeOn" + fam, en,
       "Shown in the architect menu; off hides all three tiers (built ones keep working).",
       de, "Im Architektenmenü sichtbar; aus blendet alle drei Stufen aus (gebaute arbeiten weiter).")

group("Feather Floor", "Federboden")
for i in range(3):
    nrow("F", "featherSpeed[%d]" % i, "dndm.angelhomeFeatherSpeed" + R[i], (0.05, 1), "Walking speed Mk. %s" % R[i],
         "How fast your colonists walk on Feather Floor Mk. %s, as a share of their normal speed (default 0.6 / 0.4 / 0.2). Everyone else walks normally." % R[i],
         "Lauftempo Mk. %s" % R[i],
         "Wie schnell deine Kolonist:innen auf dem Federboden Mk. %s laufen, als Anteil ihres normalen Tempos (Standard 0,6 / 0,4 / 0,2). Alle anderen laufen normal." % R[i],
         "step=0.05")
nb("featherAnimals", "dndm.angelhomeFeatherAnimals", "Also slow colony animals",
   "Your own animals wade through the feathers too; wild animals and everybody else do not.",
   "Auch Haus- und Nutztiere bremsen", "Deine eigenen Tiere waten ebenfalls durch die Federn; Wildtiere und alle anderen nicht.")

group("Righteous Turret", "Mahngeschütz")
for i in range(3):
    nrow("IF", "turretRange[%d]" % i, "dndm.angelhomeTurretRange" + R[i], (5, 60), "Range Mk. %s (cells)" % R[i],
         "Shooting range of the Righteous Turret Mk. %s (default 20 / 26 / 32)." % R[i],
         "Reichweite Mk. %s (Felder)" % R[i], "Schussweite des Mahngeschützes Mk. %s (Standard 20 / 26 / 32)." % R[i])
for i in range(3):
    nrow("F", "turretCooldown[%d]" % i, "dndm.angelhomeTurretCooldown" + R[i], (0.25, 30), "Burst cooldown Mk. %s (s)" % R[i],
         "Seconds between bursts of the Righteous Turret Mk. %s (default 2 / 1.6 / 1.2)." % R[i],
         "Salvenpause Mk. %s (s)" % R[i], "Sekunden zwischen den Salven des Mahngeschützes Mk. %s (Standard 2 / 1,6 / 1,2)." % R[i], "step=0.05")
for i in range(3):
    nrow("IF", "turretBruise[%d]" % i, "dndm.angelhomeTurretBruise" + R[i], (1, 50), "Corrective damage Mk. %s" % R[i],
         "Bruise damage per hit in corrective mode (default 2 / 4 / 8); the stun lasts half as many half-seconds. The stun always lands; the bruise is only dealt while the pawn is above 60 % health and below 40 % pain. Other buildings that raise incoming damage (Angel's Fragility Field) make the bruise bigger.",
         "Mahnschaden Mk. %s" % R[i],
         "Prellungsschaden pro Treffer im Mahnmodus (Standard 2 / 4 / 8); die Betäubung dauert halb so viele halbe Sekunden. Die Betäubung trifft immer; die Prellung gibt es nur, solange die Person über 60 % Gesundheit und unter 40 % Schmerz liegt. Gebäude, die eingehenden Schaden erhöhen (Engels-Zerbrechlichkeitsfeld), machen die Prellung größer.")
nb("turretRealBullets", "dndm.angelhomeTurretRealBullets", "Real bullets",
   "Off (default): corrective shots only stun and bruise, and only healthy pawns get bruised, so the turret alone does not down or kill anybody. On: ordinary bullets with the damage below. Your colonists will not thank you.",
   "Echte Kugeln", "Aus (Standard): Mahnschüsse betäuben und prellen nur, und geprellt werden nur Gesunde, also bringt das Geschütz allein niemanden zu Fall oder um. An: gewöhnliche Kugeln mit dem Schaden darunter. Deine Kolonist:innen werden es dir nicht danken.")
for i in range(3):
    nrow("IF", "turretReal[%d]" % i, "dndm.angelhomeTurretReal" + R[i], (1, 500), "Bullet damage Mk. %s" % R[i],
         "Damage of one real bullet of the Mk. %s turret (default 10 / 20 / 40); only with \"Real bullets\"." % R[i],
         "Kugelschaden Mk. %s" % R[i], "Schaden einer echten Kugel des Geschützes Mk. %s (Standard 10 / 20 / 40); nur mit „Echte Kugeln“." % R[i],
         "requires=dndm.angelhomeTurretRealBullets:on")
nb("turretDowned", "dndm.angelhomeTurretDowned", "Also shoot the downed",
   "With real bullets the turret keeps shooting colonists who are already down. Off (default): downed pawns are left alone.",
   "Auch auf Kampfunfähige schießen", "Mit echten Kugeln schießt das Geschütz weiter auf Kolonist:innen, die schon am Boden liegen. Aus (Standard): Kampfunfähige bleiben verschont.",
   "requires=dndm.angelhomeTurretRealBullets:on")
nb("turretAnimals", "dndm.angelhomeTurretAnimals", "Also shoot colony animals",
   "Your own animals count as targets too. Wild animals and everybody else never do.",
   "Auch auf Haus- und Nutztiere schießen", "Deine eigenen Tiere zählen ebenfalls als Ziele. Wildtiere und alle anderen nie.")

group("Mercy Beacon", "Gnadenleuchte")
for i in range(3):
    nrow("F", "mercyHeal[%d]" % i, "dndm.angelhomeMercyHeal" + R[i], (1, 1000), "Healing Mk. %s (HP an hour)" % R[i],
         "Wound hit points a hostile pawn in range heals per hour near the Mercy Beacon Mk. %s (default 10 / 30 / 100)." % R[i],
         "Heilung Mk. %s (TP pro Stunde)" % R[i], "Trefferpunkte von Wunden, die ein feindlicher Pawn in Reichweite der Gnadenleuchte Mk. %s pro Stunde heilt (Standard 10 / 30 / 100)." % R[i],
         "step=1")
for i in range(3):
    nrow("F", "mercyRadius[%d]" % i, "dndm.angelhomeMercyRadius" + R[i], (2, 40), "Radius Mk. %s" % R[i],
         "Cells around the Mercy Beacon Mk. %s in which hostile pawns heal (default 10 / 16 / 24)." % R[i],
         "Radius Mk. %s" % R[i], "Felder um die Gnadenleuchte Mk. %s, in denen feindliche Pawns heilen (Standard 10 / 16 / 24)." % R[i], "step=0.5")
nb("mercyRevive", "dndm.angelhomeMercyRevive", "Mk. III stands the downed back up",
   "A downed hostile pawn near a Mercy Beacon Mk. III heals ten times faster, until it can stand again.",
   "Mk. III stellt Kampfunfähige wieder auf", "Ein kampfunfähiger Feind in der Nähe einer Gnadenleuchte Mk. III heilt zehnmal schneller, bis er wieder stehen kann.")

group("Tithe Box", "Zehntkasten")
for i in range(3):
    nrow("P", "tithePercent[%d]" % i, "dndm.angelhomeTithePercent" + R[i], (0, 0.9), "Share Mk. %s" % R[i],
         "Share of the silver on the map that vanishes every midnight with a Tithe Box Mk. %s (default 5 %% / 15 %% / 40 %%)." % R[i],
         "Anteil Mk. %s" % R[i], "Anteil des Silbers auf der Karte, der mit einem Zehntkasten Mk. %s jede Mitternacht verschwindet (Standard 5 %% / 15 %% / 40 %%)." % R[i], "step=0.01")
nrow("P", "titheKeep", "dndm.angelhomeTitheKeep", (0, 0.9), "Always keep",
     "The tithe never takes the last share of what was there (default 10 %).",
     "Immer behalten", "Der Zehnt nimmt nie den letzten Anteil dessen, was da war (Standard 10 %).", "step=0.01")
nb("titheGold", "dndm.angelhomeTitheGold", "Also tithe gold",
   "Gold on the map gets the same share taken. Off (default): silver only.",
   "Auch Gold zehnten", "Von Gold auf der Karte wird derselbe Anteil genommen. Aus (Standard): nur Silber.")

group("Vanity Mirror", "Eitelkeitsspiegel")
for i in range(3):
    nrow("F", "vanityRadius[%d]" % i, "dndm.angelhomeVanityRadius" + R[i], (2, 40), "Radius Mk. %s" % R[i],
         "Cells around the Vanity Mirror Mk. %s in which beauty counts backwards (default 6 / 10 / 16)." % R[i],
         "Radius Mk. %s" % R[i], "Felder um den Eitelkeitsspiegel Mk. %s, in denen Schönheit rückwärts zählt (Standard 6 / 10 / 16)." % R[i], "step=0.5")
