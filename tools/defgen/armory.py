#!/usr/bin/env python3
"""Writes the defs and texts of the Devil's Armory (area Armory, Definitely Not Dev Mode 2.2).

  python3 -I tools/defgen/armory.py

Output (overwritten):
  Common/Defs/Armory/Armory_Bench.xml        workbench Mk. I-III, WorkGiver, dropdown group
  Common/Defs/Armory/Armory_Weapons.xml      9 weapon families x 3 tiers + 6 projectiles
  Common/Defs/Armory/Armory_Apparel.xml      6 apparel families x 3 tiers
  Common/Defs/Armory/Armory_Recipes.xml      one recipe per piece (45)
  Common/Defs/Creator/Presets_ArmoryGear.xml Creator presets
  Common/Languages/{English,German}/Keyed/DNDM_Armory.xml
  Common/Languages/German/DefInjected/<DefType>/Armory.xml

The XML holds the "balanced" numbers (exaggeration 0, a merely excellent vanilla top-tier set). ArmoryModule.Apply() blends them
with the Devil's numbers by the Exaggeration setting and rewrites the descriptions (flavour text from Keyed + the live numbers).
"""
from pathlib import Path
from xml.sax.saxutils import escape as esc

R = Path(__file__).resolve().parents[2]
ROMAN = ["I", "II", "III"]
BAL = [1.0, 1.6, 2.5]              # balanced damage multiplier per tier (C#: ArmoryModule.BalDamage)
BAL_AP = [1.0, 1.3, 1.7]           # balanced armour penetration multiplier per tier (C#: ArmoryModule.BalAp)
BAL_RANGE = [1.0, 1.1, 1.2]        # balanced range multiplier per tier (C#: ArmoryModule.BalRange)
BAL_ACC = [0.8, 0.85, 0.9]         # balanced accuracy (C#: devil = 1)


def f(v):
    s = "%.4f" % v
    return s.rstrip("0").rstrip(".") if "." in s else s


# ------------------------------------------------------------------------------------------------------------------- weapons
# Melee art lies on the 45 degree diagonal (hilt lower left); equippedAngleOffset -25 makes it sit in the hands like the vanilla
# longsword (carried almost level, raised when striking), checked side by side in dndm.armoryshots.
# ratio = damage multiplier of the family (bullet base 10, rocket base 10), apr = armour penetration ratio (bullet AP base 0.5)
RANGED = [
    dict(id="Pistol", en="Devil's Hand Cannon", de="Teufels-Handkanone", snd="Shot_Revolver", tail="GunTail_Light", inter="Interact_Revolver",
         burst=2, between=6, warmup=0.2, range=25.9, cooldown=0.6, ratio=1.4, apr=1.0, classes=["Ranged", "RangedLight"], flash=9, proj="Bullet", prio=10,
         fl_en="A hand cannon that fits in a holster and nowhere near a conscience.",
         fl_de="Eine Handkanone, die in jedes Holster passt und in kein Gewissen."),
    dict(id="Rifle", en="Devil's Rifle", de="Teufels-Sturmgewehr", snd="Shot_AssaultRifle", tail="GunTail_Medium", inter="Interact_Rifle",
         burst=4, between=5, warmup=0.3, range=39.9, cooldown=0.6, ratio=1.2, apr=1.0, classes=["Ranged"], flash=9, proj="Bullet", prio=11,
         fl_en="An assault rifle whose bullets have opinions. All of them about the target.",
         fl_de="Ein Sturmgewehr, dessen Kugeln eine Meinung haben. Alle über das Ziel."),
    dict(id="Sniper", en="Devil's Longshot", de="Teufels-Scharfschützengewehr", snd="Shot_SniperRifle", tail="GunTail_Heavy", inter="Interact_Rifle",
         burst=1, between=0, warmup=0.8, range=69.9, cooldown=1.0, ratio=4.0, apr=2.0, classes=["Ranged", "LongShots", "RangedHeavy"], flash=10, proj="Bullet", prio=12,
         fl_en="Reaches the far side of the map and the far side of fairness.",
         fl_de="Reicht bis ans andere Ende der Karte und weit über das Ende der Fairness hinaus."),
    dict(id="Minigun", en="Devil's Minigun", de="Teufels-Minigun", snd="Shot_Minigun", tail="GunTail_Medium", inter="Interact_Rifle",
         burst=30, between=3, warmup=0.4, range=34.9, cooldown=0.8, ratio=0.8, apr=1.0, classes=["Ranged", "RangedHeavy"], flash=9, proj="Bullet", prio=13,
         fl_en="Thirty rounds a burst, no weight, no spin-up, no apologies.",
         fl_de="Dreißig Schuss pro Salve, kein Gewicht, kein Anlaufen, keine Entschuldigung."),
    dict(id="Launcher", en="Devil's Launcher", de="Teufels-Raketenwerfer", snd="InfernoCannon_Fire", tail="GunTail_Heavy", inter="Interact_Rifle",
         burst=1, between=0, warmup=0.5, range=44.9, cooldown=1.0, ratio=6.0, apr=1.0, classes=["Ranged", "RangedHeavy"], flash=14, proj="Rocket", prio=14,
         fl_en="A rocket launcher that reloads itself out of spite. The blast politely steps around your own people.",
         fl_de="Ein Raketenwerfer, der sich aus reiner Bosheit selbst nachlädt. Die Explosion macht höflich einen Bogen um deine Leute."),
]
MELEE = [
    dict(id="Blade", en="Devil's Hell Edge", de="Teufels-Höllenklinge", offset=-25, classes=["Melee", "MeleePiercer"], prio=20,
         tools=[("handle", "Blunt", 9, 1.6), ("point", "Stab", 24, 1.6), ("edge", "Cut", 24, 1.6)],
         fl_en="A longsword forged from a bad decision. It cuts armour the way gossip cuts a reputation.",
         fl_de="Ein Langschwert, geschmiedet aus einer schlechten Entscheidung. Es schneidet Rüstung, wie Tratsch einen Ruf schneidet."),
    dict(id="Hammer", en="Devil's Hammer", de="Teufels-Hammer", offset=-25, classes=["Melee", "MeleeBlunt"], prio=21,
         tools=[("handle", "Poke", 9, 2.0), ("head", "Blunt", 32, 2.0)],
         fl_en="For problems that have bones.",
         fl_de="Für Probleme mit Knochen."),
    dict(id="Spear", en="Devil's Spear", de="Teufels-Speer", offset=-25, classes=["Melee", "MeleePiercer"], prio=22,
         tools=[("shaft", "Blunt", 9, 1.5), ("point", "Stab", 28, 1.5)],
         fl_en="Reach, a point and a very long memory.",
         fl_de="Reichweite, eine Spitze und ein sehr langes Gedächtnis."),
    dict(id="Dagger", en="Devil's Fang", de="Teufels-Fangdolch", offset=-25, classes=["Melee", "MeleePiercer"], prio=23,
         tools=[("handle", "Blunt", 6, 0.8), ("blade", "Cut", 14, 0.8), ("point", "Stab", 14, 0.8)],
         fl_en="A fang on a handle. Fast enough that the victim files the complaint posthumously.",
         fl_de="Ein Reißzahn mit Griff. So schnell, dass das Opfer die Beschwerde posthum einreicht."),
]

# ------------------------------------------------------------------------------------------------------------------- apparel
# stats = balanced statBases per tier, offsets = balanced equippedStatOffsets per tier (C#: ArmoryModule.Devil* hold the Devil's numbers)
APPAREL = [
    dict(id="Shirt", en="Devil's Shirt", de="Teufels-Hemd", layers=["OnSkin"], parts=["Torso", "Shoulders"],
         worn="Things/Pawn/Humanlike/Apparel/ShirtBasic/ShirtBasic", draw=1.0, cat="ApparelMisc", tags=["Worker", "Soldier", "Spacefarer"], work="Tailor", prio=30,
         stats={}, offsets={"WorkSpeedGlobal": [0.05, 0.08, 0.12], "MoveSpeed": [0.1, 0.2, 0.3], "GlobalLearningFactor": [0.05, 0.1, 0.15],
                            "ImmunityGainSpeed": [0.05, 0.1, 0.2], "InjuryHealingFactor": [0.1, 0.2, 0.3], "IncomingDamageFactor": [0, -0.03, -0.05]},
         fl_en="A plain T-shirt that makes you work faster, learn quicker and heal like a lizard. Fashion is a choice.",
         fl_de="Ein schlichtes T-Shirt, mit dem man schneller arbeitet, schneller lernt und heilt wie eine Eidechse. Mode ist eine Entscheidung."),
    dict(id="Duster", en="Devil's Duster", de="Teufels-Staubmantel", layers=["Shell"], parts=["Torso", "Neck", "Shoulders", "Arms", "Legs"],
         worn="Things/Pawn/Humanlike/Apparel/Duster/Duster", draw=1.05, cat="ApparelMisc", tags=["Worker", "Soldier"], work="Tailor", prio=31,
         stats={"ArmorRating_Sharp": [0.4, 0.5, 0.6], "ArmorRating_Blunt": [0.15, 0.2, 0.25], "ArmorRating_Heat": [0.3, 0.4, 0.5],
                "Insulation_Cold": [20, 26, 32], "Insulation_Heat": [15, 20, 26]},
         offsets={"MeleeDodgeChance": [0, 2, 4], "MoveSpeed": [0, 0.1, 0.2]},
         fl_en="A long coat for blocking the sun, the grit and most of the bullets.",
         fl_de="Ein langer Mantel gegen Sonne, Staub und die meisten Kugeln."),
    dict(id="Vest", en="Devil's Vest", de="Teufels-Weste", layers=["Middle"], parts=["Torso", "Neck"],
         worn="Things/Pawn/Humanlike/Apparel/FlakVest/FlakVest", draw=0.9, cat="ApparelArmor", tags=["Soldier"], work="Smith", prio=32,
         stats={"ArmorRating_Sharp": [1.0, 1.3, 1.7], "ArmorRating_Blunt": [0.36, 0.47, 0.61], "ArmorRating_Heat": [0.27, 0.35, 0.46], "Insulation_Cold": [1, 2, 3]},
         offsets={"IncomingDamageFactor": [0, -0.05, -0.1], "PainShockThreshold": [0, 0.05, 0.1]},
         fl_en="A vest that disagrees with every bullet on principle.",
         fl_de="Eine Weste, die jeder Kugel aus Prinzip widerspricht."),
    dict(id="MarineArmor", en="Devil's Marine Armour", de="Teufels-Marinerüstung", layers=["Middle", "Shell"], parts=["Torso", "Neck", "Shoulders", "Arms", "Legs"],
         worn="Things/Pawn/Humanlike/Apparel/PowerArmor/PowerArmor", draw=1.0, cat="ApparelArmor", tags=["Soldier", "Spacefarer"], work="Smith", prio=33, metal=True,
         stats={"ArmorRating_Sharp": [0.85, 1.06, 1.38], "ArmorRating_Blunt": [0.36, 0.45, 0.59], "ArmorRating_Heat": [0.43, 0.54, 0.7],
                "Insulation_Cold": [54, 68, 88], "Insulation_Heat": [8, 10, 13]},
         offsets={"IncomingDamageFactor": [0, 0, -0.05], "ToxicEnvironmentResistance": [0.1, 0.2, 0.3], "VacuumResistance": [0.3, 0.3, 0.4],
                  "EMPResistance": [0, 0.1, 0.2], "CarryingCapacity": [0, 10, 25]},
         fl_en="Marine armour without the marine's complaints: no weight, no slowdown, no mercy.",
         fl_de="Marinerüstung ohne das Gejammer der Marines: kein Gewicht, kein Bremsen, keine Gnade."),
    dict(id="Helmet", en="Devil's Helmet", de="Teufels-Helm", layers=["Overhead"], parts=["FullHead"],
         worn="Things/Pawn/Humanlike/Apparel/PowerArmorHelmet/PowerArmorHelmet", draw=1.0, cat="Headgear", tags=["Soldier", "Spacefarer"], work="Smith", prio=34, metal=True, head=True,
         stats={"ArmorRating_Sharp": [0.85, 1.06, 1.38], "ArmorRating_Blunt": [0.36, 0.45, 0.59], "ArmorRating_Heat": [0.43, 0.54, 0.7],
                "Insulation_Cold": [3, 4, 5], "Insulation_Heat": [2, 2, 3]},
         offsets={"ShootingAccuracyPawn": [0, 1, 2], "AimingDelayFactor": [0, -0.05, -0.1], "PsychicSensitivity": [0, -0.1, -0.2],
                  "MentalBreakThreshold": [0, -0.02, -0.04], "ToxicEnvironmentResistance": [0, 0.1, 0.2]},
         fl_en="A helmet that aims for you and keeps your head where it belongs.",
         fl_de="Ein Helm, der für dich zielt und deinen Kopf dort lässt, wo er hingehört."),
    dict(id="ShieldBelt", en="Devil's Shield Belt", de="Teufels-Schildgürtel", layers=["Belt"], parts=["Waist"],
         worn=None, draw=1.0, cat="ApparelUtility", tags=["Soldier"], work="Smith", prio=35, shield=True,
         stats={"EnergyShieldEnergyMax": [1.6, 3.3, 6.6], "EnergyShieldRechargeRate": [0.2, 0.4, 0.8]}, offsets={},
         fl_en="A shield belt that lets you shoot back. The Devil read the fine print and crossed it out.",
         fl_de="Ein Schildgürtel, mit dem man zurückschießen darf. Der Teufel hat das Kleingedruckte gelesen und durchgestrichen."),
]
TINT = ["(0.75,0.42,0.24)", "(0.80,0.82,0.86)", "(0.94,0.76,0.29)"]   # copper, silver, gold (dndmart/kit.py TIER)
ODYSSEY_STATS = {"VacuumResistance"}

BENCH = dict(en="Devil's Armory", de="Teufels-Waffenkammer",
             grp_en="Mk. I to III. Turns one item of anything into absurd weapons and armour. Definitely not a smithy.",
             grp_de="Mk. I bis III. Macht aus einem beliebigen Gegenstand absurde Waffen und Rüstungen. Ganz bestimmt keine Schmiede.",
             desc_en=["Turns one item of anything into a weapon or a piece of armour of the Devil's own make. Definitely not a smithy. Mk. I works x3 faster, which only matters if you were honest enough to give the pieces a work cost.",
                      "The same bargain, x10 faster (by default). The anvil never cools, because it never needed to be hot.",
                      "x100 work speed (by default) for gear that already costs one pebble. The arms dealers of the rim have formed a support group."],
             desc_de=["Macht aus einem beliebigen Gegenstand eine Waffe oder ein Rüstungsteil aus des Teufels eigener Werkstatt. Ganz bestimmt keine Schmiede. Mk. I arbeitet x3 schneller, was nur zählt, wenn du ehrlich genug warst, den Stücken Arbeitskosten zu geben.",
                      "Dasselbe Geschäft, x10 schneller (Standard). Der Amboss kühlt nie ab, weil er nie heiß sein musste.",
                      "x100 Arbeitstempo (Standard) für Ausrüstung, die ohnehin nur einen Kiesel kostet. Die Waffenhändler des Randes haben eine Selbsthilfegruppe gegründet."])

WEAPON_IDS = [w["id"] for w in RANGED + MELEE]
APPAREL_IDS = [a["id"] for a in APPAREL]


def item_names():
    return ["DNDM_Armory_%s_Mk%s" % (i, r) for i in WEAPON_IDS + APPAREL_IDS for r in ROMAN]


def ext(tier):
    return '    <modExtensions>\n      <li Class="DNDM.DNDMDefExtension">\n        <category>Armory</category>\n        <tier>%d</tier>\n      </li>\n    </modExtensions>\n' % tier


def label(fam, i, de=False):
    return "%s Mk. %s" % (fam["de" if de else "en"], ROMAN[i])


# ------------------------------------------------------------------------------------------------------------------- bench file
def bench_file():
    out = ['<?xml version="1.0" encoding="utf-8"?>', "<Defs>", "",
           """  <!-- Generated by tools/defgen/armory.py: do not edit. The Devil's Armory: a 3x1 workbench in three tiers (work speed x Mk. factor),
       rotatable with real views (south, east, north). No cost, no power. Its recipes (Armory_Recipes.xml) name it as their user. -->
  <ThingDef Name="DNDM_Armory_BenchBase" ParentName="BuildingBase" Abstract="True">
    <thingClass>Building_WorkTable</thingClass>
    <graphicData>
      <texPath>Things/DNDM/Armory/DevilArmory_MkI</texPath>
      <graphicClass>Graphic_Multi</graphicClass>
      <drawSize>(3,1)</drawSize>
      <damageData>
        <cornerTL>Damage/Corner</cornerTL>
        <cornerTR>Damage/Corner</cornerTR>
        <cornerBL>Damage/Corner</cornerBL>
        <cornerBR>Damage/Corner</cornerBR>
      </damageData>
    </graphicData>
    <castEdgeShadows>true</castEdgeShadows>
    <staticSunShadowHeight>0.20</staticSunShadowHeight>
    <altitudeLayer>Building</altitudeLayer>
    <fillPercent>0.5</fillPercent>
    <useHitPoints>true</useHitPoints>
    <statBases>
      <WorkToBuild>10</WorkToBuild>
      <MaxHitPoints>500</MaxHitPoints>
      <Flammability>0</Flammability>
      <Mass>10</Mass>
      <WorkTableWorkSpeedFactor>1</WorkTableWorkSpeedFactor>
    </statBases>
    <size>(3,1)</size>
    <rotatable>true</rotatable>
    <designationCategory>Production</designationCategory>
    <passability>PassThroughOnly</passability>
    <pathCost>50</pathCost>
    <hasInteractionCell>true</hasInteractionCell>
    <interactionCellOffset>(0,0,-1)</interactionCellOffset>
    <interactionCellIcon>DiningChair</interactionCellIcon>
    <surfaceType>Item</surfaceType>
    <canOverlapZones>false</canOverlapZones>
    <noRightClickDraftAttack>true</noRightClickDraftAttack>
    <minifiedDef>MinifiedThing</minifiedDef>
    <thingCategories>
      <li>BuildingsProduction</li>
    </thingCategories>
    <terrainAffordanceNeeded>Light</terrainAffordanceNeeded>
    <constructionSkillPrerequisite>0</constructionSkillPrerequisite>
    <tradeability>None</tradeability>
    <resourcesFractionWhenDeconstructed>0</resourcesFractionWhenDeconstructed>
    <leaveResourcesWhenKilled>false</leaveResourcesWhenKilled>
    <inspectorTabs>
      <li>ITab_Bills</li>
    </inspectorTabs>
    <building>
      <spawnedConceptLearnOpportunity>BillsTab</spawnedConceptLearnOpportunity>
    </building>
    <placeWorkers>
      <li>PlaceWorker_PreventInteractionSpotOverlap</li>
    </placeWorkers>
  </ThingDef>
"""]
    for i in range(3):
        out.append("""  <ThingDef ParentName="DNDM_Armory_BenchBase">
    <defName>DNDM_Armory_Bench_Mk%(r)s</defName>
    <designatorDropdown>DNDM_Group_Armory_Bench</designatorDropdown>
    <label>%(label)s</label>
    <description>%(desc)s</description>
    <graphicData>
      <texPath>Things/DNDM/Armory/DevilArmory_Mk%(r)s</texPath>
    </graphicData>
    <uiOrder>%(ui)d</uiOrder>
%(ext)s  </ThingDef>
""" % dict(r=ROMAN[i], label=esc(label(BENCH, i)), desc=esc(BENCH["desc_en"][i]), ui=2710 + i, ext=ext(i + 1)))
    out.append("""  <WorkGiverDef>
    <defName>DNDM_Armory_DoBills</defName>
    <label>make devil's gear</label>
    <giverClass>WorkGiver_DoBill</giverClass>
    <workType>BasicWorker</workType>
    <priorityInType>4</priorityInType>
    <fixedBillGiverDefs>
      <li>DNDM_Armory_Bench_MkI</li>
      <li>DNDM_Armory_Bench_MkII</li>
      <li>DNDM_Armory_Bench_MkIII</li>
    </fixedBillGiverDefs>
    <verb>make devil's gear at</verb>
    <gerund>making devil's gear at</gerund>
    <requiredCapacities>
      <li>Manipulation</li>
    </requiredCapacities>
    <prioritizeSustains>true</prioritizeSustains>
%s  </WorkGiverDef>

  <DesignatorDropdownGroupDef>
    <defName>DNDM_Group_Armory_Bench</defName>
    <label>%s</label>
    <description>%s</description>
    <iconSource>Placed</iconSource>
  </DesignatorDropdownGroupDef>
""" % (ext(0), esc(BENCH["en"]), esc(BENCH["grp_en"])))
    out.append("</Defs>")
    return "\n".join(out) + "\n"


# ------------------------------------------------------------------------------------------------------------------- weapons file
WEAPON_BASE = """  <!-- Own abstract bases (no vanilla parent: mods that patch BaseWeapon/BaseGun by XML cannot add quality, art, styles or ammo to them). -->
  <ThingDef Name="DNDM_Armory_WeaponBase" Abstract="True">
    <thingClass>ThingWithComps</thingClass>
    <category>Item</category>
    <drawerType>MapMeshOnly</drawerType>
    <drawGUIOverlay>true</drawGUIOverlay>
    <altitudeLayer>Item</altitudeLayer>
    <alwaysHaulable>true</alwaysHaulable>
    <tickerType>Never</tickerType>
    <equipmentType>Primary</equipmentType>
    <useHitPoints>true</useHitPoints>
    <pathCost>14</pathCost>
    <selectable>true</selectable>
    <rotatable>false</rotatable>
    <techLevel>Spacer</techLevel>
    <tradeability>None</tradeability>
    <generateCommonality>0</generateCommonality>
    <destroyOnDrop>false</destroyOnDrop>
    <smeltable>false</smeltable>
    <burnableByRecipe>false</burnableByRecipe>
    <relicChance>0</relicChance>
    <allowedArchonexusCount>0</allowedArchonexusCount>
    <statBases>
      <MarketValue>1</MarketValue>
      <MaxHitPoints>100000</MaxHitPoints>
      <Mass>0.5</Mass>
      <Flammability>0</Flammability>
      <DeteriorationRate>0</DeteriorationRate>
      <Beauty>0</Beauty>
      <SellPriceFactor>0</SellPriceFactor>
    </statBases>
    <comps>
      <li Class="CompProperties_Forbiddable"/>
      <li>
        <compClass>CompEquippable</compClass>
      </li>
    </comps>
    <graphicData>
      <graphicClass>Graphic_Single</graphicClass>
      <onGroundRandomRotateAngle>35</onGroundRandomRotateAngle>
    </graphicData>
    <weaponTags>
      <li>DNDM_Armory</li>
    </weaponTags>
  </ThingDef>

  <ThingDef Name="DNDM_Armory_BulletBase" Abstract="True">
    <category>Projectile</category>
    <tickerType>Normal</tickerType>
    <altitudeLayer>Projectile</altitudeLayer>
    <thingClass>DNDM.Projectile_DNDMArmoryBullet</thingClass>
    <useHitPoints>False</useHitPoints>
    <neverMultiSelect>True</neverMultiSelect>
    <graphicData>
      <graphicClass>Graphic_Single</graphicClass>
      <shaderType>Transparent</shaderType>
    </graphicData>
  </ThingDef>
"""

PROJ_EN = {"Bullet": "devil's bullet", "Rocket": "devil's rocket"}
PROJ_DE = {"Bullet": "Teufelskugel", "Rocket": "Teufelsrakete"}


def projectiles():
    out = []
    for i in range(3):
        out.append("""  <ThingDef ParentName="DNDM_Armory_BulletBase">
    <defName>DNDM_Armory_Bullet_Mk%(r)s</defName>
    <label>devil's bullet</label>
    <graphicData>
      <texPath>Things/DNDM/Defense/DevilBullet_Mk%(r)s</texPath>
    </graphicData>
    <projectile>
      <damageDef>Bullet</damageDef>
      <damageAmountBase>10</damageAmountBase>
      <armorPenetrationBase>0.5</armorPenetrationBase>
      <stoppingPower>1.5</stoppingPower>
      <speed>%(speed)d</speed>
    </projectile>
%(ext)s  </ThingDef>
""" % dict(r=ROMAN[i], speed=[90, 110, 140][i], ext=ext(i + 1)))
        out.append("""  <ThingDef ParentName="DNDM_Armory_BulletBase">
    <defName>DNDM_Armory_Rocket_Mk%(r)s</defName>
    <label>devil's rocket</label>
    <thingClass>DNDM.Projectile_DNDMArmoryRocket</thingClass>
    <graphicData>
      <texPath>Things/Projectile/Rocket_Big</texPath>
      <shaderType>TransparentPostLight</shaderType>
    </graphicData>
    <projectile>
      <damageDef>Bomb</damageDef>
      <damageAmountBase>10</damageAmountBase>
      <armorPenetrationBase>0.5</armorPenetrationBase>
      <explosionRadius>%(rad)s</explosionRadius>
      <speed>%(speed)d</speed>
    </projectile>
%(ext)s  </ThingDef>
""" % dict(r=ROMAN[i], rad=["3", "4.5", "6"][i], speed=[50, 60, 75][i], ext=ext(i + 1)))
    return out


def ranged_xml(w, i):
    t = i + 1
    classes = "".join("      <li>%s</li>\n" % c for c in w["classes"])
    burst = "" if w["burst"] <= 1 else "        <burstShotCount>%d</burstShotCount>\n        <ticksBetweenBurstShots>%d</ticksBetweenBurstShots>\n" % (w["burst"], w["between"])
    extra = ""
    if w["proj"] == "Rocket":
        extra = "        <forcedMissRadius>0.4</forcedMissRadius>\n        <ai_AvoidFriendlyFireRadius>5</ai_AvoidFriendlyFireRadius>\n        <targetParams>\n          <canTargetLocations>true</canTargetLocations>\n        </targetParams>\n"
    acc = BAL_ACC[i]
    return """  <ThingDef ParentName="DNDM_Armory_WeaponBase">
    <defName>DNDM_Armory_%(id)s_Mk%(r)s</defName>
    <label>%(label)s</label>
    <description>%(desc)s</description>
    <graphicData>
      <texPath>Things/DNDM/Armory/Wpn_%(id)s_Mk%(r)s</texPath>
    </graphicData>
    <uiIconScale>1.1</uiIconScale>
    <soundInteract>%(inter)s</soundInteract>
    <thingCategories>
      <li>WeaponsRanged</li>
    </thingCategories>
    <weaponClasses>
%(classes)s    </weaponClasses>
    <statBases>
      <AccuracyTouch>%(acc)s</AccuracyTouch>
      <AccuracyShort>%(acc)s</AccuracyShort>
      <AccuracyMedium>%(acc)s</AccuracyMedium>
      <AccuracyLong>%(acc)s</AccuracyLong>
      <RangedWeapon_Cooldown>%(cd)s</RangedWeapon_Cooldown>
      <RangedWeapon_DamageMultiplier>%(dmg)s</RangedWeapon_DamageMultiplier>
      <RangedWeapon_ArmorPenetrationMultiplier>%(ap)s</RangedWeapon_ArmorPenetrationMultiplier>
      <RangedWeapon_RangeMultiplier>%(rng)s</RangedWeapon_RangeMultiplier>
      <RangedWeapon_WarmupMultiplier>1</RangedWeapon_WarmupMultiplier>
    </statBases>
    <verbs>
      <li>
        <verbClass>Verb_Shoot</verbClass>
        <hasStandardCommand>true</hasStandardCommand>
        <defaultProjectile>DNDM_Armory_%(proj)s_Mk%(r)s</defaultProjectile>
        <warmupTime>%(warm)s</warmupTime>
        <range>%(range)s</range>
%(burst)s%(extra)s        <soundCast>%(snd)s</soundCast>
        <soundCastTail>%(tail)s</soundCastTail>
        <muzzleFlashScale>%(flash)d</muzzleFlashScale>
      </li>
    </verbs>
    <tools>
      <li>
        <label>barrel</label>
        <capacities>
          <li>Blunt</li>
        </capacities>
        <power>9</power>
        <cooldownTime>2</cooldownTime>
      </li>
    </tools>
%(ext)s  </ThingDef>
""" % dict(id=w["id"], r=ROMAN[i], label=esc(label(w, i)), desc=esc(w["fl_en"]), inter=w["inter"], classes=classes, acc=f(acc),
           cd=f(w["cooldown"]), dmg=f(w["ratio"] * BAL[i]), ap=f(w["apr"] * BAL_AP[i]), rng=f(BAL_RANGE[i]), proj=w["proj"],
           warm=f(w["warmup"]), range=f(w["range"]), burst=burst, extra=extra, snd=w["snd"], tail=w["tail"], flash=w["flash"], ext=ext(t))


def melee_xml(w, i):
    t = i + 1
    classes = "".join("      <li>%s</li>\n" % c for c in w["classes"])
    tools = ""
    for (lbl, cap, power, cd) in w["tools"]:
        tools += """      <li>
        <label>%s</label>
        <capacities>
          <li>%s</li>
        </capacities>
        <power>%s</power>
        <armorPenetration>0.4</armorPenetration>
        <cooldownTime>%s</cooldownTime>
      </li>
""" % (lbl, cap, f(power), f(cd))
    return """  <ThingDef ParentName="DNDM_Armory_WeaponBase">
    <defName>DNDM_Armory_%(id)s_Mk%(r)s</defName>
    <label>%(label)s</label>
    <description>%(desc)s</description>
    <graphicData>
      <texPath>Things/DNDM/Armory/Wpn_%(id)s_Mk%(r)s</texPath>
    </graphicData>
    <uiIconScale>1.1</uiIconScale>
    <equippedAngleOffset>%(off)d</equippedAngleOffset>
    <thingCategories>
      <li>WeaponsMelee</li>
    </thingCategories>
    <weaponClasses>
%(classes)s    </weaponClasses>
    <statBases>
      <MeleeWeapon_DamageMultiplier>%(dmg)s</MeleeWeapon_DamageMultiplier>
      <MeleeWeapon_CooldownMultiplier>1</MeleeWeapon_CooldownMultiplier>
    </statBases>
    <equippedStatOffsets>
      <MeleeHitChance>%(hit)s</MeleeHitChance>
      <MeleeDodgeChance>%(dodge)s</MeleeDodgeChance>
    </equippedStatOffsets>
    <tools>
%(tools)s    </tools>
%(ext)s  </ThingDef>
""" % dict(id=w["id"], r=ROMAN[i], label=esc(label(w, i)), desc=esc(w["fl_en"]), off=w["offset"], classes=classes,
           dmg=f(BAL[i]), hit=f([2, 4, 6][i]), dodge=f([1, 2, 3][i]), tools=tools, ext=ext(t))


def weapons_file():
    out = ['<?xml version="1.0" encoding="utf-8"?>', "<Defs>", "",
           "  <!-- Generated by tools/defgen/armory.py: do not edit. Devil's weapons: the numbers here are the balanced ones (Exaggeration 0);\n"
           "       ArmoryModule.Apply() blends in the Devil's numbers. No quality, no art, no biocode, never traded or generated for NPCs. -->",
           WEAPON_BASE]
    out += projectiles()
    for w in RANGED:
        for i in range(3): out.append(ranged_xml(w, i))
    for w in MELEE:
        for i in range(3): out.append(melee_xml(w, i))
    out.append("</Defs>")
    return "\n".join(out) + "\n"


# ------------------------------------------------------------------------------------------------------------------- apparel file
APPAREL_BASE = """  <ThingDef Name="DNDM_Armory_ApparelBase" Abstract="True">
    <thingClass>Apparel</thingClass>
    <category>Item</category>
    <drawerType>MapMeshOnly</drawerType>
    <selectable>True</selectable>
    <pathCost>14</pathCost>
    <useHitPoints>True</useHitPoints>
    <techLevel>Spacer</techLevel>
    <drawGUIOverlay>true</drawGUIOverlay>
    <altitudeLayer>Item</altitudeLayer>
    <alwaysHaulable>True</alwaysHaulable>
    <tickerType>Never</tickerType>
    <rotatable>false</rotatable>
    <tradeability>None</tradeability>
    <generateCommonality>0</generateCommonality>
    <smeltable>false</smeltable>
    <burnableByRecipe>false</burnableByRecipe>
    <allowedArchonexusCount>0</allowedArchonexusCount>
    <statBases>
      <MarketValue>1</MarketValue>
      <MaxHitPoints>100000</MaxHitPoints>
      <Mass>0.2</Mass>
      <EquipDelay>0.5</EquipDelay>
      <Flammability>0</Flammability>
      <DeteriorationRate>0</DeteriorationRate>
      <Beauty>0</Beauty>
      <SellPriceFactor>0</SellPriceFactor>
    </statBases>
    <comps>
      <li Class="CompProperties_Forbiddable"/>
      <li>
        <compClass>CompColorable</compClass>
      </li>
    </comps>
    <graphicData>
      <graphicClass>Graphic_Single</graphicClass>
      <shaderType>CutoutComplex</shaderType>
      <onGroundRandomRotateAngle>35</onGroundRandomRotateAngle>
    </graphicData>
  </ThingDef>
"""


def apparel_xml(a, i):
    t = i + 1
    layers = "".join("        <li>%s</li>\n" % x for x in a["layers"])
    parts = "".join("        <li>%s</li>\n" % x for x in a["parts"])
    tags = "".join("        <li>%s</li>\n" % x for x in a["tags"])
    stats = "".join("      <%s>%s</%s>\n" % (k, f(v[i]), k) for k, v in a["stats"].items())
    offs = ""
    for k, v in a["offsets"].items():
        if abs(v[i]) < 1e-9: continue
        mr = ' MayRequire="Ludeon.RimWorld.Odyssey"' if k in ODYSSEY_STATS else ""
        offs += "      <%s%s>%s</%s>\n" % (k, mr, f(v[i]), k)
    offs_block = "    <equippedStatOffsets>\n%s    </equippedStatOffsets>\n" % offs if offs else ""
    worn = "      <wornGraphicPath>%s</wornGraphicPath>\n" % a["worn"] if a["worn"] else ""
    extra_app = ""
    if a.get("metal"): extra_app += "      <useDeflectMetalEffect>true</useDeflectMetalEffect>\n"
    if a["id"] == "MarineArmor": extra_app += "      <soundWear>Wear_PowerArmor</soundWear>\n      <soundRemove>Remove_PowerArmor</soundRemove>\n"
    if a.get("head"): extra_app += "      <parentTagDef>ApparelHead</parentTagDef>\n      <forceEyesVisibleForRotations>\n        <li>1</li>\n        <li>2</li>\n        <li>3</li>\n      </forceEyesVisibleForRotations>\n"
    if a.get("shield"): extra_app += "      <countsAsClothingForNudity>false</countsAsClothingForNudity>\n"
    dev = "Adult" if a["worn"] and not a.get("head") else "Child, Adult"
    comps = ""
    tick = ""
    if a.get("shield"):
        comps = "    <comps>\n      <li Class=\"CompProperties_Shield\">\n        <startingTicksToReset>%d</startingTicksToReset>\n        <blocksRangedWeapons>false</blocksRangedWeapons>\n      </li>\n    </comps>\n" % [3200, 2400, 1600][i]
        tick = "    <tickerType>Normal</tickerType>\n"
    return """  <ThingDef ParentName="DNDM_Armory_ApparelBase">
    <defName>DNDM_Armory_%(id)s_Mk%(r)s</defName>
    <label>%(label)s</label>
    <description>%(desc)s</description>
    <graphicData>
      <texPath>Things/DNDM/Armory/App_%(id)s_Mk%(r)s</texPath>
      <drawSize>%(draw)s</drawSize>
    </graphicData>
%(tick)s    <thingCategories>
      <li>%(cat)s</li>
    </thingCategories>
    <statBases>
%(stats)s    </statBases>
%(offs)s    <apparel>
      <bodyPartGroups>
%(parts)s      </bodyPartGroups>
%(worn)s      <layers>
%(layers)s      </layers>
      <tags>
        <li>DNDM_Armory</li>
      </tags>
      <defaultOutfitTags>
%(tags)s      </defaultOutfitTags>
      <wearPerDay>0</wearPerDay>
      <careIfWornByCorpse>false</careIfWornByCorpse>
      <careIfDamaged>false</careIfDamaged>
      <canBeGeneratedToSatisfyWarmth>false</canBeGeneratedToSatisfyWarmth>
      <canBeGeneratedToSatisfyToxicEnvironmentResistance>false</canBeGeneratedToSatisfyToxicEnvironmentResistance>
      <canBeGeneratedToSatisfyVacuumResistance>false</canBeGeneratedToSatisfyVacuumResistance>
      <canBeDesiredForIdeo>false</canBeDesiredForIdeo>
      <scoreOffset>25</scoreOffset>
      <developmentalStageFilter>%(dev)s</developmentalStageFilter>
%(extra)s    </apparel>
    <colorGenerator Class="ColorGenerator_Options">
      <options>
        <li>
          <only>%(tint)s</only>
        </li>
      </options>
    </colorGenerator>
%(comps)s%(ext)s  </ThingDef>
""" % dict(id=a["id"], r=ROMAN[i], label=esc(label(a, i)), desc=esc(a["fl_en"]), draw=f(a["draw"]), tick=tick, cat=a["cat"], stats=stats,
           offs=offs_block, parts=parts, worn=worn, layers=layers, tags=tags, dev=dev, extra=extra_app, tint=TINT[i], comps=comps, ext=ext(t))


def apparel_file():
    out = ['<?xml version="1.0" encoding="utf-8"?>', "<Defs>", "",
           "  <!-- Generated by tools/defgen/armory.py: do not edit. Devil's apparel: own ground icons, vanilla worn graphics tinted by the Mk.\n"
           "       colour (copper, silver, gold). Balanced numbers here; ArmoryModule.Apply() blends in the Devil's numbers. -->",
           APPAREL_BASE]
    for a in APPAREL:
        for i in range(3): out.append(apparel_xml(a, i))
    out.append("</Defs>")
    return "\n".join(out) + "\n"


# ------------------------------------------------------------------------------------------------------------------- recipes file
def recipes_file():
    no = "".join("            <li>%s</li>\n" % n for n in item_names())
    no2 = "".join("        <li>%s</li>\n" % n for n in item_names())
    out = ['<?xml version="1.0" encoding="utf-8"?>', "<Defs>", "",
           "  <!-- Generated by tools/defgen/armory.py: do not edit. One recipe per piece: one item of anything (stone chunks and raw resources by\n"
           "       default, every item allowed), work 1. ArmoryModule.Apply() sets the price (setting) and the work; the family switches hide the bills. -->"]
    fams = [(w, "Smith", "Recipe_Smith", "weapon") for w in RANGED + MELEE] + [(a, a["work"], "Recipe_Tailor" if a["work"] == "Tailor" else "Recipe_Smith", "apparel") for a in APPAREL]
    for fam, eff, snd, kind in fams:
        for i in range(3):
            item = "DNDM_Armory_%s_Mk%s" % (fam["id"], ROMAN[i])
            out.append("""  <RecipeDef>
    <defName>DNDM_Armory_Make_%(id)s_Mk%(r)s</defName>
    <label>make %(lbl)s</label>
    <description>Makes a %(name)s out of one item of anything.</description>
    <jobString>Making a %(name)s.</jobString>
    <workAmount>1</workAmount>
    <workSpeedStat>GeneralLaborSpeed</workSpeedStat>
    <effectWorking>%(eff)s</effectWorking>
    <soundWorking>%(snd)s</soundWorking>
    <useIngredientsForColor>false</useIngredientsForColor>
    <displayPriority>%(prio)d</displayPriority>
    <recipeUsers>
      <li>DNDM_Armory_Bench_MkI</li>
      <li>DNDM_Armory_Bench_MkII</li>
      <li>DNDM_Armory_Bench_MkIII</li>
    </recipeUsers>
    <ingredients>
      <li>
        <filter>
          <categories>
            <li>Root</li>
          </categories>
          <disallowedThingDefs>
%(no)s          </disallowedThingDefs>
        </filter>
        <count>1</count>
      </li>
    </ingredients>
    <fixedIngredientFilter>
      <categories>
        <li>Root</li>
      </categories>
      <disallowedThingDefs>
%(no2)s      </disallowedThingDefs>
    </fixedIngredientFilter>
    <defaultIngredientFilter>
      <categories>
        <li>Chunks</li>
        <li>ResourcesRaw</li>
      </categories>
    </defaultIngredientFilter>
    <products>
      <%(item)s>1</%(item)s>
    </products>
%(ext)s  </RecipeDef>
""" % dict(id=fam["id"], r=ROMAN[i], lbl=esc(label(fam, i)).replace("Devil", "devil", 1), name=esc(label(fam, i)), eff=eff, snd=snd,
                prio=1000 - fam["prio"] * 10 - i, no=no, no2=no2, item=item, ext=ext(i + 1)))
    out.append("</Defs>")
    return "\n".join(out) + "\n"


# ------------------------------------------------------------------------------------------------------------------- presets
PRESETS = [
    dict(id="Squad_MkI", en="devil's squad Mk. I", de="Teufelstrupp Mk. I", tab="Kits", per=True, tiers=[0], fams=["Rifle", "Blade", "Shirt", "Duster", "Vest", "Helmet", "ShieldBelt"],
         den="A Devil's rifle, a hell edge and a full Mk. I wardrobe for every colonist. Basic training is optional.",
         dde="Ein Teufels-Sturmgewehr, eine Höllenklinge und eine komplette Garderobe Mk. I für jeden Kolonisten. Grundausbildung freiwillig."),
    dict(id="Squad_MkIII", en="devil's squad Mk. III", de="Teufelstrupp Mk. III", tab="Kits", per=True, tiers=[2], fams=["Rifle", "Blade", "Shirt", "MarineArmor", "Helmet", "ShieldBelt"],
         den="Mk. III rifle, blade, shirt, marine armour, helmet and shield belt for every colonist. The storyteller has left the chat.",
         dde="Sturmgewehr, Klinge, Hemd, Marinerüstung, Helm und Schildgürtel Mk. III für jeden Kolonisten. Der Erzähler hat den Chat verlassen."),
    dict(id="Ranged_MkIII", en="devil's guns Mk. III", de="Teufels-Schusswaffen Mk. III", tab="Weapons", per=False, tiers=[2], fams=["Pistol", "Rifle", "Sniper", "Minigun", "Launcher"],
         den="One of every Devil's gun in Mk. III. For collectors and for very short wars.",
         dde="Von jeder Teufels-Schusswaffe eine in Mk. III. Für Sammler und sehr kurze Kriege."),
    dict(id="Melee_MkIII", en="devil's blades Mk. III", de="Teufels-Nahkampfwaffen Mk. III", tab="Weapons", per=False, tiers=[2], fams=["Blade", "Hammer", "Spear", "Dagger"],
         den="Blade, hammer, spear and fang in Mk. III. Personal space, enforced.",
         dde="Klinge, Hammer, Speer und Fangdolch in Mk. III. Persönlicher Freiraum, durchgesetzt."),
    dict(id="Armor_MkIII", en="devil's full armour Mk. III", de="Teufels-Vollrüstung Mk. III", tab="Apparel", per=True, tiers=[2], fams=["Shirt", "MarineArmor", "Helmet", "ShieldBelt"],
         den="Shirt, marine armour, helmet and shield belt in Mk. III for every colonist. Raiders now arrive with a sense of dread.",
         dde="Hemd, Marinerüstung, Helm und Schildgürtel in Mk. III für jeden Kolonisten. Raider kommen jetzt mit einem mulmigen Gefühl."),
    dict(id="Armory_All", en="the whole Devil's Armory", de="die ganze Teufels-Waffenkammer", tab="Items", per=False, tiers=[0, 1, 2], fams=WEAPON_IDS + APPAREL_IDS,
         den="One of every piece in every Mk.: 45 items. Look, but do touch.",
         dde="Ein Stück von allem in jeder Mk.: 45 Gegenstände. Anschauen und ruhig anfassen."),
]


def presets_file():
    out = ['<?xml version="1.0" encoding="utf-8"?>', "<Defs>", "",
           "  <!-- Generated by tools/defgen/armory.py: do not edit. Creator presets of the Devil's Armory (no quality: the gear has none). -->"]
    for n, p in enumerate(PRESETS):
        items = "".join("      <li><thing>DNDM_Armory_%s_Mk%s</thing></li>\n" % (fam, ROMAN[t]) for t in p["tiers"] for fam in p["fams"])
        out.append("""  <DNDM.CreatorPresetDef>
    <defName>DNDM_CP_Armory_%(id)s</defName>
    <label>%(en)s</label>
    <description>%(den)s</description>
    <tab>%(tab)s</tab>
    <group>Devil's Armory</group>
    <order>%(order)d</order>
    <perColonist>%(per)s</perColonist>
    <maxItems>60</maxItems>
    <items>
%(items)s    </items>
  </DNDM.CreatorPresetDef>
""" % dict(id=p["id"], en=esc(p["en"]), den=esc(p["den"]), tab=p["tab"], order=900 + n, per="true" if p["per"] else "false", items=items))
    out.append("</Defs>")
    return "\n".join(out) + "\n"


# ------------------------------------------------------------------------------------------------------------------- texts
KEYED = {
    "Armory_Line_Damage": ("Damage {0} per shot x {1}, armour penetration {2}, range {3}, cooldown {4} s.",
                           "Schaden {0} pro Schuss x {1}, Panzerdurchschlag {2}, Reichweite {3}, Abklingzeit {4} s."),
    "Armory_Line_Rocket": ("Blast {0} damage in {1} cells, range {2}, cooldown {3} s.",
                           "Explosion mit {0} Schaden auf {1} Feldern, Reichweite {2}, Abklingzeit {3} s."),
    "Armory_Line_Melee": ("Hits x{0} harder and x{1} faster than the plain tool numbers.",
                          "Trifft x{0} härter und x{1} schneller als die nackten Werkzeugwerte."),
    "Armory_Line_Stats": ("Worn: {0}.", "Getragen: {0}."),
    "Armory_Line_NeverMiss": ("Never misses.", "Trifft immer."),
    "Armory_Line_NoFriendly": ("Spares your own people.", "Verschont deine Leute."),
    "Armory_Line_Cost": ("Price at the Devil's Armory: {0} x anything.", "Preis an der Teufels-Waffenkammer: {0} x irgendetwas."),
    "Armory_Line_Free": ("Costs nothing at the Devil's Armory.", "Kostet an der Teufels-Waffenkammer gar nichts."),
    "Armory_Removal": ("{0} references to the Devil's gear removed (storage, outfits, bills, wounds, battle log, tales)",
                       "{0} Verweise auf Teufels-Ausrüstung entfernt (Lager, Kleiderordnungen, Aufträge, Wunden, Kampflog, Geschichten)"),
}
for fam in RANGED + MELEE + APPAREL:
    KEYED["Armory_Flavor_" + fam["id"]] = (fam["fl_en"], fam["fl_de"])
for i in range(3):
    KEYED["Armory_Bench_Desc_Mk" + ROMAN[i]] = (BENCH["desc_en"][i], BENCH["desc_de"][i])


def lang_file(entries, comment=""):
    out = ['<?xml version="1.0" encoding="utf-8"?>', "<LanguageData>"]
    if comment: out.append("  <!-- %s -->" % comment)
    for k, v in entries: out.append("  <%s>%s</%s>" % (k, esc(v), k))
    out.append("</LanguageData>")
    return "\n".join(out) + "\n"


def write(path, text):
    p = R / path
    p.parent.mkdir(parents=True, exist_ok=True)
    p.write_text(text, encoding="utf-8")


def main():
    write("Common/Defs/Armory/Armory_Bench.xml", bench_file())
    write("Common/Defs/Armory/Armory_Weapons.xml", weapons_file())
    write("Common/Defs/Armory/Armory_Apparel.xml", apparel_file())
    write("Common/Defs/Armory/Armory_Recipes.xml", recipes_file())
    write("Common/Defs/Creator/Presets_ArmoryGear.xml", presets_file())
    for lang, idx in (("English", 0), ("German", 1)):
        write("Common/Languages/%s/Keyed/DNDM_Armory.xml" % lang,
              lang_file([("DNDM_" + k, v[idx]) for k, v in KEYED.items()], "Generated by tools/defgen/armory.py; the {n} are filled in by ArmoryModule."))
    things = []
    for i in range(3):
        n = "DNDM_Armory_Bench_Mk" + ROMAN[i]
        things += [(n + ".label", label(BENCH, i, True)), (n + ".description", BENCH["desc_de"][i])]
    for i in range(3):
        for p in ("Bullet", "Rocket"):
            things.append(("DNDM_Armory_%s_Mk%s.label" % (p, ROMAN[i]), PROJ_DE[p]))
    recipes = []
    for fam in RANGED + MELEE + APPAREL:
        for i in range(3):
            n = "DNDM_Armory_%s_Mk%s" % (fam["id"], ROMAN[i])
            things += [(n + ".label", label(fam, i, True)), (n + ".description", fam["fl_de"])]
            rn = "DNDM_Armory_Make_%s_Mk%s" % (fam["id"], ROMAN[i])
            recipes += [(rn + ".label", "%s herstellen" % label(fam, i, True)),
                        (rn + ".description", "Macht aus einem beliebigen Gegenstand ein Stück %s." % label(fam, i, True)),
                        (rn + ".jobString", "Stellt %s her." % label(fam, i, True))]
    write("Common/Languages/German/DefInjected/ThingDef/Armory.xml", lang_file(things))
    write("Common/Languages/German/DefInjected/RecipeDef/Armory.xml", lang_file(recipes))
    write("Common/Languages/German/DefInjected/WorkGiverDef/Armory.xml", lang_file([
        ("DNDM_Armory_DoBills.label", "Teufels-Ausrüstung herstellen"),
        ("DNDM_Armory_DoBills.verb", "Teufels-Ausrüstung herstellen an"),
        ("DNDM_Armory_DoBills.gerund", "stellt Teufels-Ausrüstung her an")]))
    write("Common/Languages/German/DefInjected/DesignatorDropdownGroupDef/Armory.xml", lang_file([
        ("DNDM_Group_Armory_Bench.label", BENCH["de"]), ("DNDM_Group_Armory_Bench.description", BENCH["grp_de"])]))
    pre = []
    for p in PRESETS:
        n = "DNDM_CP_Armory_" + p["id"]
        pre += [(n + ".label", p["de"]), (n + ".description", p["dde"]), (n + ".group", "Teufels-Waffenkammer")]
    write("Common/Languages/German/DefInjected/DNDM.CreatorPresetDef/Presets_ArmoryGear.xml", lang_file(pre))
    print("written: %d weapons, %d apparel, %d recipes, %d presets" % (len(WEAPON_IDS) * 3, len(APPAREL_IDS) * 3, (len(WEAPON_IDS) + len(APPAREL_IDS)) * 3, len(PRESETS)))


if __name__ == "__main__":
    main()
