#!/usr/bin/env python3
"""Writes the Devil's Bots of the MiscRobots area (Definitely Not Dev Mode 2.2): 10 kinds x Mk. I/II/III.

  python3 -I tools/defgen/miscrobots_bots.py

Output (overwritten):
  Areas/MiscRobots/Defs/MiscRobots_Bots.xml                                    bot ThingDefs, PawnKindDefs, stations, dropdown groups
  Areas/MiscRobots/Languages/German/DefInjected/<Type>/DNDM_MiscRobots_Bots.xml German labels and descriptions

Per kind and tier three defs (Misc. Robots' own pattern, so its station spawns, recharges and lists them like its own bots):
  ThingDef  DNDM_Bot_<Kind>_Mk<N>         Class AIRobot.X2_ThingDef_AIRobot, parent Base_X2_AIRobot (Misc. Robots)
  PawnKindDef DNDM_Bot_<Kind>_Mk<N>       the station spawns by PawnKindDef name and looks the bot up as ThingDef of the
                                          same name (X2_Building_AIRobotRechargeStation.IsRobotInContainer), so both are equal
  ThingDef  DNDM_BotStation_<Kind>_Mk<N>  Class AIRobot.X2_ThingDef_AIRobot_Building_RechargeStation, free, no power
                                          (DNDM.CompDNDMFreePower keeps the station's CompPowerTrader on at 0 W)
Never a defName of Misc. Robots or Misc. Robots++ (AIRobot_*, RPP_*: ++ overrides those names).
The numbers written here are the defaults of tools/settings/parts/miscrobots_bots.py; MiscRobotsModule.ApplyBots writes the
live settings over them (stats, skill levels), so the descriptions carry no numbers.
Graphics: Misc. Robots' own bot and station textures (they exist whenever this area loads), tinted per tier.
"""
from pathlib import Path
from xml.sax.saxutils import escape as x

R = Path(__file__).resolve().parents[2]
DEFS = R / "Areas/MiscRobots/Defs/MiscRobots_Bots.xml"
DI = R / "Areas/MiscRobots/Languages/German/DefInjected"
ROMAN = ["I", "II", "III"]

# tier defaults (= settings defaults)
WORK = [3, 6, 12]
MOVE = [8, 14, 24]
CARRY = [150, 600, 3000]
SKILL = [12, 20, 20]
TINT = ["(1.0, 0.62, 0.30)", "(0.95, 0.32, 0.25)", "(0.82, 0.66, 0.28)"]          # orange, devil red, tarnished gold
TINT_DE = ["orange", "teufelsrot", "angelaufenes Gold"]
SKILLS = ["Shooting", "Melee", "Construction", "Mining", "Cooking", "Plants", "Animals", "Crafting", "Artistic", "Medicine",
          "Social", "Intellectual"]

HOVER, CLEAN = "Things/AIRobot/HoverBot", "Things/AIRobot/CleaningBot"
ST_H, ST_C = "Things/Building/AIRobot_RechargeStation/AIRobotRechargeStation_HBot", "Things/Building/AIRobot_RechargeStation/AIRobotRechargeStation_CBot"

# kind, EN name, DE name (after "Teufels-"), work types (type, priority), body, station, EN text, DE text
KINDS = [
    ("Hauler", "Hauler Bot", "Trägerbot", [("Hauling", 1)], HOVER, ST_H,
     "Carries everything that is not nailed down, and some things that are. Never tired, never hurt, never asks where it goes.",
     "Trägt alles, was nicht festgenagelt ist, und manches, was es ist. Nie müde, nie verletzt, fragt nie, wohin damit."),
    ("Cleaner", "Cleaner Bot", "Putzbot", [("Cleaning", 1), ("BasicWorker", 2)], CLEAN, ST_C,
     "Cleans the colony faster than your colonists can make it dirty, which is an achievement in itself.",
     "Putzt die Kolonie schneller, als deine Kolonisten sie verdrecken können, und das will etwas heißen."),
    ("Builder", "Builder Bot", "Baubot", [("Construction", 1), ("Firefighter", 1)], HOVER, ST_H,
     "Builds, repairs and puts out fires. Union rules do not apply to it.",
     "Baut, repariert und löscht Brände. Gewerkschaftsregeln gelten für ihn nicht."),
    ("Miner", "Miner Bot", "Bergbaubot", [("Mining", 1)], HOVER, ST_H,
     "Digs through mountains without a single complaint about the dust.",
     "Gräbt sich durch Berge, ohne ein einziges Mal über den Staub zu klagen."),
    ("Farmer", "Farmer Bot", "Bauernbot", [("Growing", 1), ("PlantCutting", 2)], HOVER, ST_H,
     "Sows, tends and harvests. Talks to the plants only when nobody is listening.",
     "Sät, pflegt und erntet. Redet nur mit den Pflanzen, wenn keiner zuhört."),
    ("Cook", "Cook Bot", "Kochbot", [("Cooking", 1)], HOVER, ST_H,
     "Cooks, butchers and brews. Has never once washed its hands, and nobody has ever got food poisoning. Coincidence.",
     "Kocht, schlachtet und braut. Hat sich nie die Hände gewaschen, und keiner hatte je eine Lebensmittelvergiftung. Zufall."),
    ("Crafter", "Crafter Bot", "Handwerkerbot", [("Smithing", 1), ("Tailoring", 1), ("Crafting", 1), ("Art", 2)], HOVER, ST_H,
     "Smiths, tailors, crafts and sculpts. The sculptures are technically flawless and somehow a little smug.",
     "Schmiedet, schneidert, fertigt und bildhauert. Die Skulpturen sind technisch makellos und irgendwie ein wenig selbstgefällig."),
    ("Medic", "Medic Bot", "Sanitäterbot", [("Doctor", 1), ("Firefighter", 2)], HOVER, ST_H,
     "Tends, rescues, feeds patients and puts out fires. Bedside manner: none, results: excellent.",
     "Versorgt, rettet, füttert Patienten und löscht Brände. Umgang mit Patienten: keiner, Ergebnisse: hervorragend."),
    ("Scholar", "Scholar Bot", "Gelehrtenbot", [("Research", 1)], HOVER, ST_H,
     "Researches day and night. Has read every book in the colony and found them all predictable.",
     "Forscht Tag und Nacht. Hat jedes Buch der Kolonie gelesen und fand sie alle vorhersehbar."),
    ("Omni", "Omni Bot", "Omnibot", [("Firefighter", 1), ("Doctor", 1), ("Construction", 2), ("Growing", 2), ("Mining", 2),
                                     ("PlantCutting", 2), ("Smithing", 2), ("Tailoring", 2), ("Art", 3), ("Crafting", 2),
                                     ("Cooking", 2), ("Hauling", 2), ("Cleaning", 3), ("BasicWorker", 3), ("Research", 3)], HOVER, ST_H,
     "Does every job a robot can do, in the order a sensible colonist would. The colonists have started to feel a little unnecessary.",
     "Macht jede Arbeit, die ein Roboter machen kann, in der Reihenfolge, die ein vernünftiger Kolonist wählen würde. Die Kolonisten fühlen sich langsam etwas überflüssig."),
]

COMMON_EN = (" Devil's quality: it takes no damage, its battery practically never drains and it works and moves far faster than "
             "anything that ever came out of a factory. Comes with its own free station that needs no power.")
COMMON_DE = (" Teufelsqualität: Er nimmt keinen Schaden, sein Akku leert sich praktisch nie, und er arbeitet und bewegt sich weit "
             "schneller als alles, was je aus einer Fabrik kam. Kommt mit eigener Gratis-Station, die keinen Strom braucht.")
STATION_EN = ("Comes with a {bot}: it rolls out on its own as soon as the station stands (setting), recharges here and "
              "waits here when you send it home. Free, needs no power. One station, one bot.")
STATION_DE = ("Kommt mit einem {bot}: Er rollt von selbst heraus, sobald die Station steht (Einstellung), lädt hier und "
              "wartet hier, wenn du ihn nach Hause schickst. Gratis, braucht keinen Strom. Eine Station, ein Bot.")


def main():
    out = ['<?xml version="1.0" encoding="utf-8"?>',
           "<!-- Generated by tools/defgen/miscrobots_bots.py. Do not edit by hand; change the script and run it. -->",
           "<Defs>", "",
           "  <!-- ===== Devil's Bots (area MiscRobots, sub area Bots): loaded only with Misc. Robots (LoadFolders).",
           "       Invincible (IncomingDamageFactor 0), no battery drain (RestFallRateFactor at vanilla's minimum 0.0001), fast:",
           "       stat bases written live by MiscRobotsModule.ApplyBots from the settings. Misc. Robots' X2_AIRobot.Tick destroys",
           "       a bot at battery <= 1 % or downed below 5 % health; neither can happen here. ===== -->",
           '  <ThingDef Class="AIRobot.X2_ThingDef_AIRobot" ParentName="Base_X2_AIRobot" Name="DNDM_BotBase" Abstract="True">',
           "    <uiIconPath>Things/Pawn/Humanlike/UI/IconHuman</uiIconPath>",
           "    <tradeability>None</tradeability>",
           "    <allowLearning>false</allowLearning>",
           "    <statBases>",
           "      <MarketValue>0</MarketValue>",
           "      <IncomingDamageFactor>0</IncomingDamageFactor>",
           "      <RestFallRateFactor>0.0001</RestFallRateFactor>",
           "      <ComfyTemperatureMin>-273</ComfyTemperatureMin>",
           "      <ComfyTemperatureMax>9999</ComfyTemperatureMax>",
           "      <Flammability>0</Flammability>",
           "      <PsychicSensitivity>0</PsychicSensitivity>",
           "    </statBases>",
           "    <race>",
           "      <body>AIRobot</body>",
           "      <baseBodySize>0.6</baseBodySize>",
           "      <baseHungerRate>0.5</baseHungerRate>",
           "      <baseHealthScale>1</baseHealthScale>",
           "    </race>",
           "    <butcherProducts Inherit=\"False\"></butcherProducts>",
           "  </ThingDef>", "",
           "  <!-- Station: own base on vanilla BuildingBase (not Misc. Robots' station base, whose recipeMaker would add a",
           "       crafting recipe and whose trade tags would put it on traders). -->",
           '  <ThingDef Class="AIRobot.X2_ThingDef_AIRobot_Building_RechargeStation" ParentName="BuildingBase" Name="DNDM_BotStationBase" Abstract="True">',
           "    <thingClass>AIRobot.X2_Building_AIRobotRechargeStation</thingClass>",
           "    <drawerType>MapMeshAndRealTime</drawerType>",
           "    <tickerType>Normal</tickerType>",
           "    <altitudeLayer>Building</altitudeLayer>",
           "    <passability>Standable</passability>",
           "    <pathCost>30</pathCost>",
           "    <castEdgeShadows>true</castEdgeShadows>",
           "    <size>(1,1)</size>",
           "    <soundImpactDefault>BulletImpact_Metal</soundImpactDefault>",
           "    <terrainAffordanceNeeded>Light</terrainAffordanceNeeded>",
           "    <repairEffect>Repair</repairEffect>",
           "    <canOverlapZones>false</canOverlapZones>",
           "    <designationCategory>Misc</designationCategory>",
           "    <tradeability>None</tradeability>",
           "    <rotatable>true</rotatable>",
           "    <leaveResourcesWhenKilled>false</leaveResourcesWhenKilled>",
           "    <resourcesFractionWhenDeconstructed>0</resourcesFractionWhenDeconstructed>",
           "    <fillPercent>0.25</fillPercent>",
           "    <building><destroySound>BuildingDestroyed_Metal_Small</destroySound><ai_chillDestination>false</ai_chillDestination></building>",
           "    <statBases>",
           "      <MaxHitPoints>500</MaxHitPoints>",
           "      <WorkToBuild>100</WorkToBuild>",
           "      <Flammability>0</Flammability>",
           "      <Beauty>0</Beauty>",
           "      <Mass>6</Mass>",
           "      <MarketValue>0</MarketValue>",
           "    </statBases>",
           '    <comps>',
           '      <li Class="CompProperties_Power">',
           "        <compClass>DNDM.CompDNDMFreePower</compClass>",
           "        <basePowerConsumption>0</basePowerConsumption>",
           "        <transmitsPower>false</transmitsPower>",
           "      </li>",
           '      <li Class="DNDM.CompProperties_DNDMBotStation"/>',
           "    </comps>",
           "    <secondaryGraphicPath>Things/Building/AIRobot_RechargeStation/AIRobotRechargeStation_Empty1</secondaryGraphicPath>",
           "  </ThingDef>", ""]
    de = {"ThingDef": [], "PawnKindDef": [], "DesignatorDropdownGroupDef": []}
    order = 3330
    for kind, en, dn, works, body, station, ten, tde in KINDS:
        grp = "DNDM_Group_MiscRobots_%s" % kind
        out += ["  <!-- %s -->" % en,
                "  <DesignatorDropdownGroupDef>",
                "    <defName>%s</defName>" % grp,
                "    <label>Devil's %s</label>" % x(en),
                "    <description>Mk. I to III. %s</description>" % x(ten),
                "    <iconSource>Placed</iconSource>",
                "  </DesignatorDropdownGroupDef>"]
        de["DesignatorDropdownGroupDef"] += ["  <%s.label>Teufels-%s</%s.label>" % (grp, x(dn), grp),
                                             "  <%s.description>Mk. I bis III. %s</%s.description>" % (grp, x(tde), grp)]
        for t in range(3):
            mk = "Mk" + ROMAN[t]
            bot = "DNDM_Bot_%s_%s" % (kind, mk)
            st = "DNDM_BotStation_%s_%s" % (kind, mk)
            lab = "Devil's %s Mk. %s" % (en, ROMAN[t])
            lab_de = "Teufels-%s Mk. %s" % (dn, ROMAN[t])
            ext = ('    <modExtensions><li Class="DNDM.DNDMDefExtension"><category>MiscRobots</category><tier>%d</tier></li></modExtensions>' % (t + 1))
            out += ['  <ThingDef Class="AIRobot.X2_ThingDef_AIRobot" ParentName="DNDM_BotBase">',
                    "    <defName>%s</defName>" % bot,
                    "    <label>%s</label>" % x(lab),
                    "    <description>%s</description>" % x(ten + COMMON_EN),
                    "    <statBases>",
                    "      <WorkSpeedGlobal>%s</WorkSpeedGlobal>" % WORK[t],
                    "      <MoveSpeed>%s</MoveSpeed>" % MOVE[t],
                    "      <CarryingCapacity>%s</CarryingCapacity>" % CARRY[t],
                    "    </statBases>",
                    "    <race>",
                    "      <mechEnabledWorkTypes>"]
            out += ["        <li>%s</li>" % w for w, _ in works]
            out += ["      </mechEnabledWorkTypes>", "    </race>", "    <robotWorkTypes>"]
            out += ["      <li><workTypeDef>%s</workTypeDef><priority>%d</priority></li>" % (w, p) for w, p in works]
            out += ["    </robotWorkTypes>", "    <robotSkills>"]
            out += ["      <li><skillDef>%s</skillDef><level>%d</level><passion>Major</passion></li>" % (s, SKILL[t]) for s in SKILLS]
            out += ["    </robotSkills>", ext, "  </ThingDef>",
                    "  <PawnKindDef>",
                    "    <defName>%s</defName>" % bot,
                    "    <label>%s</label>" % x(lab),
                    "    <description>%s</description>" % x(ten),
                    "    <race>%s</race>" % bot,
                    "    <combatPower>0</combatPower>",
                    "    <chemicalAddictionChance>0</chemicalAddictionChance>",
                    "    <isFighter>false</isFighter>",
                    "    <wildGroupSize>0</wildGroupSize>",
                    "    <backstoryCategories><li>Civil</li></backstoryCategories>",
                    "    <lifeStages>",
                    "      <li>",
                    "        <bodyGraphicData>",
                    "          <texPath>%s</texPath>" % body,
                    "          <graphicClass>Graphic_Multi</graphicClass>",
                    "          <color>%s</color>" % TINT[t],
                    "          <drawSize>(1.7,1.7)</drawSize>",
                    "          <shadowData><volume>(0.3, 0.15, 0.3)</volume><offset>(0,0.3,0)</offset></shadowData>",
                    "        </bodyGraphicData>",
                    "      </li>",
                    "    </lifeStages>",
                    "    <weaponMoney><min>0</min><max>0</max></weaponMoney>",
                    "    <apparelMoney><min>0</min><max>0</max></apparelMoney>",
                    "    <invNutrition>0</invNutrition>",
                    "    <apparelIgnoreSeasons>true</apparelIgnoreSeasons>",
                    "    <apparelAllowHeadgearChance>0</apparelAllowHeadgearChance>",
                    ext, "  </PawnKindDef>",
                    '  <ThingDef Class="AIRobot.X2_ThingDef_AIRobot_Building_RechargeStation" ParentName="DNDM_BotStationBase">',
                    "    <defName>%s</defName>" % st,
                    "    <label>Devil's %s Station Mk. %s</label>" % (x(en), ROMAN[t]),
                    "    <description>%s</description>" % x(STATION_EN.format(bot=lab) + " " + ten),
                    "    <designatorDropdown>%s</designatorDropdown>" % grp,
                    "    <graphicData>",
                    "      <texPath>%s</texPath>" % station,
                    "      <graphicClass>Graphic_Multi</graphicClass>",
                    "      <shaderType>Cutout</shaderType>",
                    "      <color>%s</color>" % TINT[t],
                    "      <drawSize>(1,1)</drawSize>",
                    "      <damageData><rect>(0.05,0.05,0.95,0.95)</rect></damageData>",
                    "    </graphicData>",
                    "    <uiOrder>%d</uiOrder>" % (order + t),
                    "    <spawnThingDef>%s</spawnThingDef>" % bot,
                    "    <rechargeEfficiency>%d</rechargeEfficiency>" % (4 * 2 ** t),
                    ext, "  </ThingDef>", ""]
            de["ThingDef"] += ["  <%s.label>%s</%s.label>" % (bot, x(lab_de), bot),
                               "  <%s.description>%s</%s.description>" % (bot, x(tde + COMMON_DE), bot),
                               "  <%s.label>Teufels-%s-Station Mk. %s</%s.label>" % (st, x(dn), ROMAN[t], st),
                               "  <%s.description>%s</%s.description>" % (st, x(STATION_DE.format(bot=lab_de) + " " + tde), st)]
            de["PawnKindDef"] += ["  <%s.label>%s</%s.label>" % (bot, x(lab_de), bot),
                                  "  <%s.description>%s</%s.description>" % (bot, x(tde), bot)]
        order += 10
    out += ["</Defs>", ""]
    DEFS.write_text("\n".join(out), encoding="utf-8")
    for typ, lines in de.items():
        f = DI / typ / "DNDM_MiscRobots_Bots.xml"
        f.parent.mkdir(parents=True, exist_ok=True)
        f.write_text('<?xml version="1.0" encoding="utf-8"?>\n<!-- Generated by tools/defgen/miscrobots_bots.py -->\n<LanguageData>\n'
                     + "\n".join(lines) + "\n</LanguageData>\n", encoding="utf-8")
    print("miscrobots bots:", len(KINDS), "kinds x 3 tiers ->", DEFS.relative_to(R))


if __name__ == "__main__":
    main()
