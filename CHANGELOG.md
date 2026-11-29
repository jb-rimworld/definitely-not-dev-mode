# Changelog

## 2.1.0 (2026-11-29) "The Angel's Update"
- New architect tab "Angel's", right of the Devil's tab: 41 families of buildings that make the game harder, the way the developers surely meant it. Most come in Mk. I / II / III with their own Angel's factors (x3 / x5 / x10 by default, General page).
- Angel's threats: Herald (threat points x the Angel's factor, capped), Choir (every raid brings +1 / +2 / +4 more raids of the same faction and kind from other directions), Doom Altar (pick any threat the game knows and fire it now, DLCs and mods included), Summoning Circle (manhunters or mechanoids on a schedule), Trumpet (extra threats from the storyteller's own pool).
- Angel's sky: Weather Altar (one, two or three map conditions that never end: toxic fallout, volcanic winter, flashstorm, solar flare, psychic drone and whatever your DLCs and mods add), Storm Bell (any weather, forever, with extra lightning), Thermal Seal (the whole map colder or hotter), Lightning Rod (storms that find your home).
- Angel's mind and body: Sermon Speaker, Dimwit Field, Insomnia Chime, Glutton Bell, Breaking Point Shrine, Gossip Bench, Fragility Field, Clumsy Totem (also lowers crafted quality), Plague Censer, Stubbing Stones.
- Angel's home and decay: Feather Floor (slows only your own people), Righteous Turret (shoots only your colonists, non-lethal by default), Mercy Beacon (heals your enemies), Tithe Box, Vanity Mirror, Rust Halo, Blight Lamp, Spark Font, Wildness Whistle.
- Angel's DLC areas: Etiquette Board and Psychic Static (Royalty), Heresy Pulpit and Schism Stone (Ideology), Mutation Chamber, Smog Stack and Bandwidth Leech (Biotech), Void Lure and Containment Breach (Anomaly), Gravity Snag (Odyssey).
- Angel's areas for other mods: Leaky Pipe (Dubs Bad Hygiene), Psychic Censor (Vanilla Psycasts Expanded), Quartermaster (Combat Extended, built against its 1.6 code, untested on 1.7).
- New Devil's area "Fortune": Fortune Altar (any good event on demand: wanderers, cargo pods, traders, aurora...), Sky Altar (good conditions that last, and from Mk. II the bad ones end), Peace Pipe (threat points x0.5 / x0.25 / x0.1).
- New "World rules" (off by default, no building needed): global factors for work, research, learning, yields, move speed, damage taken by colonists and by enemies, healing, immunity, needs, mood, mental breaks, threat points, plant growth, food rot and trade prices. Each one goes both ways; presets "easier", "as intended", "harder", "brutal".
- Settings window: the areas are now sorted under headings: Rules without buildings, Devil's buildings, Devil's DLC and mod areas, Angel's buildings, Angel's DLC and mod areas. Needs JB Framework 1.1.
- Every Angel's and Fortune thing is removed by "Prepare this save for removal" like the rest of the mod, and switching an area off follows the same rule as the Devil's areas.
- Every Angel's building and the Devil's Fortune Altar has an off switch: switched off, it really does nothing (no shots, no healing of enemies, no tithe, no inverted beauty, no mutation, no pollution, no lure) until a colonist switches it on again.
- Devil's Console: kept-full needs now stay exactly full, also under a faster hunger or rest fall (Angel's Glutton Bell, world rules, genes).
- Angel's Choir: an extra raid that finds no place on its first try gets two more, so the promised number of raids arrives. Void Lure with "ignore the monolith level" no longer calls horrors that come as a quest (unnatural darkness) while they are above the current monolith level: vanilla builds them from that level's entities, found none and logged an error.
- Devil's Sky Altar: its aurora no longer flickers by day. In daylight the aurora cuts its own time to its fade-out, ended between two pulses and came back as a new aurora every few seconds (with an "is ending" message each time, and a save could not take it back). Every condition the Angel's and Fortune buildings keep now runs on between their pulses; save and load keep the very same conditions (tested with a real save round trip).

## 2.0.0 (2026-11-25)
- Everything now sits in its own architect tab, "Devil's", with one entry per family instead of 69 buttons in eight tabs. Each family entry shows its own summary.
- Pick a family, then Mk. I, II or III, then the material: walls and doors no longer skip the material menu.
- Devil's Walls and Instant Doors take exactly 1 unit of any material, also silver and gold (it used to be 10).
- A door placed on a Devil's wall replaces the wall directly.
- New "Change tier" button on placed buildings: free and instant, keeps material, hit points, paint, storage, bills and battery charge.
- New settings window (JB Framework): an overview with a switch for every area, search, typed numbers, presets Subtle / Generous / Absurd.
- Settings are now saved per save game; the template is used for every new colony. Your 1.x settings are taken over.
- One rule for switched-off areas everywhere: hidden from the architect menu, what already stands keeps working. A new setting makes it stop as well (power plants give 0 W, lights go dark, heaters and thermostats pause; doors, walls, storage and batteries never stop), and the inspect pane says which applies.
- Switching a Defense family off and on again no longer removes its buildings from the architect menu until a restart.
- New areas for the DLCs: Genes and Mechs (Biotech), Faith (Ideology), Crown (Royalty), Gravship (Odyssey) and The Unknown (Anomaly).
- New Devil's Console: stand on it and edit pawns, with undo. It also calls in a new colonist and clears the skies. Undo refuses steps on a pawn that died or changed faction since.
- The Research Bank finishes the current research project on request.
- New areas for other mods: Vanilla Expanded Framework, Misc. Robots, Dubs Bad Hygiene, Vanilla Psycasts Expanded, Rimefeller, Rimatomics, Vehicle Framework and VRE Android. Each appears only when that mod is running.
- Traders never stock Devil's buildings, and NPCs never get Devil's genes: a colonist who leaves your faction loses them until they return, a departed mechanitor loses the Devil's band.
- The Devil's Reliquary no longer delivers a relic that a running relic hunt is about to bring.
- Healing Station: 30 / 100 / 1,000 HP an hour at Mk. I / II / III (it was 30 HP a day at Mk. I).
- The free walls are hidden by default (switch them on in the Walls settings); free walls you already built keep working and no longer claim their area is switched off.
- German: every building has a German name, and the game's own terms are used (Fertigkeiten, Hingabe, Plastahl, Windturbine, Solargenerator, Kühlung, Marinerüstung, Schutzjacke, Todesschlaf).
- Text fixes: mud floor, campfire and cooler descriptions, "1 tick", decimal commas in German, no "-0 W" on the Creator, no "-0 neural heat" on the emanator.
- Removal: saves made with this version name no game or map component of the mod; older saves keep loading with all Console data. "Remove the mod" in the settings prepares a save for removal in one click (buildings, floors, genes also in genepacks, hediffs, memories, Creator bills, Console notes), after which it loads without the mod and without a red error.
- A gravship taking off with a grav anchor on the map no longer shows a red "Collection was modified" error now and then (a vanilla slip the Devil's Grav Anchor runs into as well).
- Ore veins and rocks keep their identity when the mod is added to a running colony or removed after "Prepare for removal" (gold veins used to vanish, with a red error after removal).
- Needs JB Framework (a new dependency). If JB Framework is missing, the game offers to install it when it starts.
