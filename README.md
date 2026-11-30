# Definitely Not Dev Mode – Cheat Buildings & God Mode

A RimWorld 1.7 mod: cheats as buildings instead of the dev console, and since 2.1 the opposite as well: an "Angel's" tab full of buildings that make the game harder. 2.2 adds the Devil's Armory (absurd weapons and apparel), Devil's Bots (Misc. Robots) and Devil's Mechs (Biotech). Everything sits in its own architect tab, "Devil's", one entry per
family; most families come in three strengths (Mk. I / II / III) and can be changed in place later. A colonist still has to build them,
so it is definitely not Dev Mode.

- Source: https://github.com/jb-rimworld/definitely-not-dev-mode (MIT, see [LICENSE](LICENSE))
- Steam Workshop: 3819605019
- Needs [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) and JB Framework 1.2 or later (settings window, per-save
  values, save support, tests). DLCs and other mods are optional.
- If JB Framework is missing, the game offers to install it when it starts (only a small guard of this mod loads until then).
- Built and tested on RimWorld 1.7. There is no 1.6 build of this mod.

## What it adds

| Area | What |
|---|---|
| Light, Floors, Walls, Furniture, Power, Temperature, Defense | lamps without power, mud/plasteel/healing/fertile/prison floors (calm vanilla-like textures, tier by colour), walls and instant doors from 1 unit of any material, healing beds (also parasites and modded conditions), reactors, thermostats that add up in one room (up to 2000 °C by default), turrets, traps, cover |
| Extras | infinite shelf (grouped summary, "Stored items" list), research bank (finishes the current project on request), growth lamp, mood aura, healing station |
| Devil's Creator | any item, 387 presets, repeat modes |
| Armory (2.2) | Devil's Armory bench Mk. I-III: 9 weapons and 6 pieces of apparel in Mk. I-III from one item of anything; "Exaggeration" slider, guns that never miss, no friendly fire |
| Devil's Console | stand on it and edit a pawn (skills, passions, traits, health, needs, genes, faith, royalty, relations, factions, undo); new colonist, clear skies |
| DLC areas | Genes & Mechs (Biotech, with Devil's Mechs: a Devil's Core instead of a mechanitor), Faith (Ideology), Crown (Royalty), Gravship (Odyssey), The Unknown (Anomaly) |
| Other mods | Hearth & Harbor, Vanilla Expanded Framework, Misc. Robots (Robot Station, Devil's Bots: ten kinds in Mk. I-III), Dubs Bad Hygiene, Vanilla Psycasts Expanded, Rimefeller, Rimatomics, Vehicle Framework, VRE Android |
| Fortune (Devil's, 2.1) | Fortune Altar (good events on demand), Sky Altar (good conditions, bad ones end), Peace Pipe (smaller threats) |
| Angel's tab (2.1, harder) | threats (Herald and Choir per kind of threat, manhunter packs included; Doom Altar, Summoning Circle, Trumpet), sky (Weather Altar, Storm Bell, Thermal Seal, Lightning Rod), mind, body, home and decay (Sermon Speaker, Dimwit Field, Fragility Field, Feather Floor, Righteous Turret, Mercy Beacon, Tithe Box, Rust Halo ...), DLC areas for all five DLCs, Dubs Bad Hygiene, Vanilla Psycasts Expanded, Combat Extended |
| Rule areas (off by default) | Production (every recipe free and instant, output factor also for single items), Zero Build (every building of the game free), World rules (global factors both ways) |

Every area is a switch in the mod settings. A switched-off area disappears from the architect menu and what already stands keeps working;
one setting ("Switched-off areas also stop what already stands") stops it too, except doors, walls, storage and batteries.

## Removing the mod

Mod settings → "Remove the mod" → "Prepare this save for removal (all areas)", then save. That save loads without the mod and without a
red error. Without preparing, the colony still loads and plays on, but the game shows red "could not find class" errors once while
loading and every Devil's building and floor is gone. Saves made with this version name no game or map component of the mod.

## Building and testing

```
export PATH="$HOME/.dotnet:$PATH"
JBFramework/tools/jbmod DefinitelyNotDevMode build                 # 1.7/Assemblies/DNDM.dll
JBFramework/tools/jbmod DefinitelyNotDevMode test all <label>      # every in-game suite (dndm.*, kit.*)
JBFramework/tools/jbmod DefinitelyNotDevMode saveload <label> --suites dndm.areasave,dndm.saveload,dndm.consolesave,dndm.angelsave,dndm.armorysave
JBFramework/tools/jbmod DefinitelyNotDevMode removal <label> --build dndm.areasave,dndm.saveload,dndm.consolesave,dndm.prepremoval
JBFramework/tools/jbmod DefinitelyNotDevMode noframework <label>   # without JB Framework: only the guard loads, one window
python3 -I tools/check/static_check.py                              # XML, keys EN/DE, textures, settings table
python3 -I tools/settings/gen.py                                    # settings table + texts from tools/settings/spec.py
```

Layout: `Common/` (defs, patches, languages, textures for every version), `Areas/<Id>/` (DLC and mod areas, loaded through
`LoadFolders.xml` only with their DLC or mod), `Guard/` (built by JB Framework's `build/JBGuard.props`; the only folder that loads
without JB Framework), `1.7/Assemblies`, `Source/DNDM` (one folder per area, `Testing/` only in test builds),
`tools/` (art pipeline, checks, settings generator). Multiplayer: not supported, not tested.

Built with the help of Claude Code. Copyright Julius Berger; MIT licensed.

<!-- github-only:start · shown on GitHub only; the release tools strip this block from the Workshop package -->
## Support

[![Like the mods? Feed the modder.](https://mods.jberger.de/kofi.png)](https://ko-fi.com/jbmods)

The mods are free and stay free. The tip jar is optional: [ko-fi.com/jbmods](https://ko-fi.com/jbmods). Missing a feature or a whole mod? [Commissions are open](https://ko-fi.com/jbmods/commissions), and whatever gets built is released for everyone.
<!-- github-only:end -->
