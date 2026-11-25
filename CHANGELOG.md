# Changelog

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
