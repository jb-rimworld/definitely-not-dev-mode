# Settings of the area Armory (Definitely Not Dev Mode 2.2: Devil's weapons and apparel). Runs inside tools/settings/spec.py.
# Section first, then one group(...) per topic with its rows. Keys: "dndm.armory<Name>".
section('armory', 'ArmoryModule', 'Armory',
        "The Devil's Armory: a workbench that turns one item of anything into absurd weapons and armour, Mk. I to III.",
        'Waffenkammer', 'Die Teufels-Waffenkammer: eine Werkbank, die aus einem beliebigen Gegenstand absurde Waffen und Rüstungen macht, Mk. I bis III.',
        'Things/DNDM/Armory/AreaIcon', group='devil')

group("Armory: what it makes", "Waffenkammer: was sie herstellt")
nb("weapons", "dndm.armoryWeapons", "Devil's weapons",
   "Hand cannon, rifle, sniper, minigun, launcher, blade, hammer, spear and fang dagger in Mk. I to III; off hides their bills (made ones stay).",
   "Teufels-Waffen", "Handkanone, Sturmgewehr, Scharfschützengewehr, Minigun, Werfer, Klinge, Hammer, Speer und Fangdolch in Mk. I bis III; aus blendet ihre Aufträge aus (gefertigte bleiben).")
nb("apparel", "dndm.armoryApparel", "Devil's apparel",
   "Shirt, duster, vest, marine armour, helmet and shield belt in Mk. I to III; off hides their bills (made ones stay).",
   "Teufels-Kleidung", "Hemd, Staubmantel, Weste, Marinerüstung, Helm und Schildgürtel in Mk. I bis III; aus blendet ihre Aufträge aus (gefertigte bleiben).")

group("Armory: how absurd", "Waffenkammer: wie absurd")
nrow("F", "exaggeration", "dndm.armoryExaggeration", (0, 1), "Exaggeration",
     "1 (default) gives the Devil's numbers (Mk. III hits for x100); 0 gives a merely excellent, vanilla top-tier set; everything in between blends.",
     "Übertreibung", "1 (Standard) ergibt die Teufelswerte (Mk. III trifft mit x100); 0 ergibt eine bloß hervorragende Ausrüstung auf Vanilla-Spitzenniveau; alles dazwischen mischt.",
     "step=0.05")
nrow("L", "weaponDamageScale", "dndm.armoryWeaponDamageScale", (0.1, 10), "Weapon damage scale",
     "Multiplies the Devil's share of the weapon damage (default 1).",
     "Waffenschaden-Skala", "Multipliziert den Teufelsanteil am Waffenschaden (Standard 1).")
nrow("L", "weaponRateScale", "dndm.armoryWeaponRateScale", (0.1, 10), "Weapon speed scale",
     "Multiplies how much faster the Devil's weapons shoot and swing (default 1).",
     "Waffentempo-Skala", "Multipliziert, wie viel schneller die Teufels-Waffen schießen und zuschlagen (Standard 1).")
nrow("L", "armorScale", "dndm.armoryArmorScale", (0.1, 10), "Armour scale",
     "Multiplies the Devil's share of armour ratings and shield energy (default 1).",
     "Rüstungs-Skala", "Multipliziert den Teufelsanteil an Rüstungswerten und Schildenergie (Standard 1).")

group("Armory: aim and manners", "Waffenkammer: Zielen und Manieren")
nb("neverMiss", "dndm.armoryNeverMiss", "Guns never miss",
   "Every bullet and rocket a Devil's gun fires in your people's hands goes where it was aimed: no wild shots, no walls or cover in the way, no lucky escape for the downed. Whoever stands in the line of fire can still catch it unless \"No friendly fire\" is on. A raider who picks one up shoots with plain vanilla luck. Off: plain vanilla luck for everyone.",
   "Gewehre treffen immer", "Jede Kugel und jede Rakete, die eine Teufels-Waffe in den Händen deiner Leute abfeuert, landet, wo sie hin sollte: keine Fehlschüsse, keine Mauer und keine Deckung im Weg, kein Glück für Liegende. Wer in der Schusslinie steht, kann sie trotzdem abbekommen, außer „Kein Eigenbeschuss“ ist an. Ein Plünderer, der eine aufhebt, schießt mit gewöhnlichem Vanilla-Glück. Aus: gewöhnliches Vanilla-Glück für alle.")
nb("noFriendlyFire", "dndm.armoryNoFriendlyFire", "No friendly fire",
   "Bullets of your people's Devil's guns fly through your own people and allies (with \"Guns never miss\" through everyone but the target), rockets spare them in the blast. Raiders get no such manners. Off: the people in the way are the people in the way.",
   "Kein Eigenbeschuss", "Kugeln der Teufels-Waffen deiner Leute fliegen durch deine Leute und Verbündete hindurch (mit „Gewehre treffen immer“ durch alle außer dem Ziel), Raketen verschonen sie in der Explosion. Plünderer bekommen keine solchen Manieren. Aus: Wer im Weg steht, steht im Weg.")
nrow("F", "minCooldown", "dndm.armoryMinCooldown", (0.05, 5), "Shortest gun cooldown (s)",
     "No Devil's gun waits less than this between bursts, however absurd the numbers get (default 0.25; keeps the game fast).",
     "Kürzeste Schusspause (s)", "Keine Teufels-Waffe wartet weniger als das zwischen zwei Salven, wie absurd die Werte auch werden (Standard 0,25; hält das Spiel flüssig).",
     "step=0.05", "nerd")
nrow("F", "launcherRadiusMax", "dndm.armoryLauncherRadiusMax", (1, 12), "Largest rocket blast (cells)",
     "Caps the blast radius of the Devil's launcher (Mk. I to III: 3 / 4.5 / 6 cells; default cap 6).",
     "Größte Raketenexplosion (Felder)", "Begrenzt den Explosionsradius des Teufels-Werfers (Mk. I bis III: 3 / 4,5 / 6 Felder; Standard 6).",
     "step=0.5", "nerd")

group("Armory: price", "Waffenkammer: Preis")
nrow("I", "costItems", "dndm.armoryCostItems", (0, 20), "Payment (items)",
     "How many items of anything a Devil's piece costs (default 1; 0 = free, the bill needs nothing at all).",
     "Bezahlung (Gegenstände)", "Wie viele beliebige Gegenstände ein Teufels-Stück kostet (Standard 1; 0 = gratis, der Auftrag braucht gar nichts).")
nrow("I", "workPerItem", "dndm.armoryWorkPerItem", (0, 20000), "Work per piece (ticks)",
     "Work it takes to make one piece at Mk. I speed (default 0 = done in a tick; the bench tiers divide it by their factor).",
     "Arbeit pro Stück (Ticks)", "Arbeit, die ein Stück bei Mk.-I-Tempo braucht (Standard 0 = in einem Tick fertig; die Werkbank-Stufen teilen sie durch ihren Faktor).")
