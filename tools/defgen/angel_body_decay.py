#!/usr/bin/env python3
"""Writes the defs and texts of the Angel's areas AngelBody and AngelDecay (Definitely Not Dev Mode 2.1).

  python3 -I tools/defgen/angel_body_decay.py

Output (overwritten):
  Common/Defs/AngelBody/AngelBody.xml, AngelBody_Groups.xml          buildings, terrain, hediffs, dropdown groups
  Common/Defs/AngelDecay/AngelDecay.xml, AngelDecay_Groups.xml
  Common/Languages/{English,German}/Keyed/DNDM_AngelBody.xml, DNDM_AngelDecay.xml
  Common/Languages/German/DefInjected/<DefType>/AngelBody.xml, AngelDecay.xml

One source for the English def text, the German text and the Keyed templates the code fills with the live settings numbers
(AngelBodyModule / AngelDecayModule.UpdateTexts). The numbers in the def descriptions are the defaults of the settings
(tools/settings/parts/angelbody.py, angeldecay.py); the generator formats them the way the code does.
"""
from pathlib import Path
from xml.sax.saxutils import escape as esc

R = Path(__file__).resolve().parents[2]
ROMAN = ["I", "II", "III"]


def fmt(v, de, nd=2):
    s = ("%." + str(nd) + "f") % v
    if "." in s: s = s.rstrip("0").rstrip(".")
    return s.replace(".", ",") if de else s


def every(d, de):
    if abs(d - 1) < 0.001: return "jeden Tag" if de else "every day"
    return ("alle %s Tage" if de else "every %s days") % fmt(d, de)


def rng(r, de):
    if r > 0: return ("im Umkreis von %s Feldern" if de else "within %s tiles") % fmt(r, de, 1)
    return "überall auf der Karte" if de else "anywhere on the map"


# ----------------------------------------------------------------------------------------------------------------- data
# Defaults (must equal the module fields and tools/settings/parts/*.py)
D = dict(
    fragDamage=[1.5, 2.5, 5], fragHealing=[0.5, 0.25, 0.1], fragRadius=[10, 16, 0],
    clumsyWork=[0.75, 0.5, 0.25], clumsyManip=[0.10, 0.20, 0.35], clumsyQuality=[1, 2, 3], clumsyRadius=[10, 16, 0],
    plagueImmunity=[0.7, 0.5, 0.25], plagueDays=[5, 3, 1], plagueRadius=[10, 16, 0], plagueDeadlyFrom=3,
    stubDamage=[0.5, 1, 2], stubChance=[0.05, 0.10, 0.25],
    rustRadius=[10, 16, 24], rustDet=[3, 10, 30], rustRot=[2, 5, 10], rustBuild=0.5,
    blightRadius=[10, 16, 24], blightGrowth=[0.6, 0.3, 0.1], blightDays=[3, 2, 1],
    sparkRadius=[10, 14, 20], sparkDays=[5, 2, 1], sparkFireDays=1, sparkFireFrom=3,
    wildRadius=[10, 16, 24], wildDays=1, wildRevenge=[2, 5, 10], wildManhunter=0.02, wildManhunterFrom=3,
)

FAM = {
    "AngelBody": [
        dict(id="Fragility", kind="aura", en="Angel's Fragility Field", de="Engels-Zerbrechlichkeitsfeld",
             grp_en="Mk. I to III. Colonists nearby take more damage and heal slower. Character building.",
             grp_de="Mk. I bis III. Kolonisten in der Nähe erleiden mehr Schaden und heilen langsamer. Charakterbildend.",
             desc_en="Colonists {0} take x{1} damage and heal at x{2} speed. Pain is just the body learning. The Angels checked.",
             desc_de="Kolonisten {0} erleiden x{1} Schaden und heilen mit x{2} Tempo. Schmerz ist nur der Körper beim Lernen. Die Engel haben nachgefragt.",
             args=lambda i, de: [rng(D["fragRadius"][i], de), fmt(D["fragDamage"][i], de), fmt(D["fragHealing"][i], de)],
             hediff="DNDM_AngelBody_Fragility", ui=8401),
        dict(id="Clumsy", kind="aura", en="Angel's Clumsy Totem", de="Engels-Tollpatsch-Totem",
             grp_en="Mk. I to III. Colonists nearby work slower, fumble more and make worse things. Practice makes perfect, eventually.",
             grp_de="Mk. I bis III. Kolonisten in der Nähe arbeiten langsamer, sind fingerlahmer und fertigen Schlechteres. Übung macht den Meister, irgendwann.",
             desc_en="Colonists {0} work at x{1} speed, lose {2} % of their dexterity, and everything they craft or build comes out {3} quality level(s) worse. Practice makes perfect. Eventually. Possibly.",
             desc_de="Kolonisten {0} arbeiten mit x{1} Tempo, verlieren {2} % Fingerfertigkeit, und alles, was sie herstellen oder bauen, wird {3} Qualitätsstufe(n) schlechter. Übung macht den Meister. Irgendwann. Vielleicht.",
             args=lambda i, de: [rng(D["clumsyRadius"][i], de), fmt(D["clumsyWork"][i], de), fmt(D["clumsyManip"][i] * 100, de, 1), str(D["clumsyQuality"][i])],
             hediff="DNDM_AngelBody_Clumsy", ui=8411),
        dict(id="Plague", kind="aura+source", comp="DNDM.CompDNDMAngelPlague", en="Angel's Plague Censer", de="Engels-Seuchen-Räucherfass",
             grp_en="Mk. I to III. Immunity builds slowly, and every few days someone catches something. Immune systems need exercise.",
             grp_de="Mk. I bis III. Die Immunität baut sich träge auf, und alle paar Tage erwischt es jemanden. Abwehrkräfte brauchen Training.",
             desc_en="Colonists {0} build immunity at x{1} speed, and {2} one of them catches a disease.{3}",
             desc_de="Kolonisten {0} bauen Immunität mit x{1} Tempo auf, und {2} erwischt es einen von ihnen mit einer Krankheit.{3}",
             args=lambda i, de: [rng(D["plagueRadius"][i], de), fmt(D["plagueImmunity"][i], de), every(D["plagueDays"][i], de),
                                 ((" Pest und Malaria inklusive: Die Engel haben keine Lieblinge." if de else " Plague and malaria included: the Angels do not play favourites.")
                                  if i + 1 >= D["plagueDeadlyFrom"] else
                                  (" Nichts davon ist für sich allein tödlich. Wahrscheinlich." if de else " Nothing fatal on its own. Probably."))],
             hediff="DNDM_AngelBody_PlagueImmunity", ui=8421),
        dict(id="StubbingStone", kind="terrain", en="Angel's Stubbing Stones", de="Engels-Stolperpflaster",
             grp_en="Mk. I to III. Floor tiles that bruise the toes of colonists. Walking is a skill.",
             grp_de="Mk. I bis III. Bodenplatten, die Kolonisten die Zehen stoßen. Gehen will gelernt sein.",
             desc_en="Colonists who walk over it stub a toe: {0} blunt damage with a {1} % chance per tile. The floor is just very honest.",
             desc_de="Kolonisten, die darüber laufen, stoßen sich den Zeh: {0} Wuchtschaden mit {1} % Wahrscheinlichkeit pro Feld. Der Boden ist nur sehr ehrlich.",
             args=lambda i, de: [fmt(D["stubDamage"][i], de), fmt(D["stubChance"][i] * 100, de, 1)], ui=8431),
    ],
    "AngelDecay": [
        dict(id="Rust", kind="source", comp="DNDM.CompDNDMAngelRust", en="Angel's Rust Halo", de="Engels-Rostnimbus",
             grp_en="Mk. I to III. Items and buildings rust, food rots faster. Everything is temporary.",
             grp_de="Mk. I bis III. Gegenstände und Gebäude rosten, Essen verdirbt schneller. Alles ist vergänglich.",
             desc_en="Items {0} deteriorate x{1} (indoors too), buildings there lose {2} HP a day and food rots x{3} faster. Patina is just rust with a good publicist.",
             desc_de="Gegenstände {0} verfallen x{1} schneller (auch drinnen), Gebäude dort verlieren {2} TP pro Tag und Essen verdirbt x{3} schneller. Patina ist nur Rost mit gutem Management.",
             args=lambda i, de: [rng(D["rustRadius"][i], de), fmt(D["rustDet"][i], de), fmt(D["rustBuild"] * D["rustDet"][i], de), fmt(D["rustRot"][i], de)],
             family="AngelDecay.Rust", ui=8601),
        dict(id="Blight", kind="source", comp="DNDM.CompDNDMAngelBlight", en="Angel's Blight Lamp", de="Engels-Mehltaulampe",
             grp_en="Mk. I to III. Plants nearby grow slower and catch blight. Nature finds a way, just not a quick one.",
             grp_de="Mk. I bis III. Pflanzen in der Nähe wachsen langsamer und bekommen Mehltau. Die Natur findet einen Weg, nur keinen schnellen.",
             desc_en="Plants {0} grow at x{1} speed and {2} one of your crops catches blight. Photosynthesis, but character building.",
             desc_de="Pflanzen {0} wachsen mit x{1} Tempo, und {2} bekommt eine deiner Nutzpflanzen Mehltau. Photosynthese, aber charakterbildend.",
             args=lambda i, de: [rng(D["blightRadius"][i], de), fmt(D["blightGrowth"][i], de), every(D["blightDays"][i], de)],
             family="AngelDecay.Blight", ui=8611),
        dict(id="Spark", kind="source", comp="DNDM.CompDNDMAngelSpark", en="Angel's Spark Font", de="Engels-Funkenbrunnen",
             grp_en="Mk. I to III. Short circuits in your power grid, and from Mk. III small fires. Free light show.",
             grp_de="Mk. I bis III. Kurzschlüsse im Stromnetz und ab Mk. III kleine Brände. Lichtshow inklusive.",
             desc_en="Short-circuits your power grid {0}. Free light show.",
             desc_de="Löst {0} einen Kurzschluss in deinem Stromnetz aus. Lichtshow inklusive.",
             args=lambda i, de: [every(D["sparkDays"][i], de)],
             family="AngelDecay.Spark", ui=8621),
        dict(id="Wildness", kind="source", comp="DNDM.CompDNDMAngelWildness", en="Angel's Wildness Whistle", de="Engels-Wildnispfeife",
             grp_en="Mk. I to III. Tame animals forget their training and wild ones hold grudges. Nature, unfiltered.",
             grp_de="Mk. I bis III. Zahme Tiere vergessen ihre Dressur, wilde tragen nach. Natur, ungefiltert.",
             desc_en="Tame animals {0} forget a step of their training {1}, and the revenge chance of hurt wild animals is x{2} everywhere.",
             desc_de="Zahme Tiere {0} vergessen {1} einen Dressurschritt, und die Rachechance verletzter Wildtiere ist überall x{2}.",
             args=lambda i, de: [rng(D["wildRadius"][i], de), every(D["wildDays"], de), fmt(D["wildRevenge"][i], de)],
             family="AngelDecay.Wildness", ui=8631),
    ],
}

# extra sentences of the Decay descriptions (appended by the code when the setting allows it)
EXTRA = {
    "AngelDecay_Desc_SparkFire": ("Also starts a small fire within {0} tiles {1}.", "Entfacht außerdem {1} ein kleines Feuer im Umkreis von {0} Feldern."),
    "AngelDecay_Desc_WildnessManhunter": ("Each time, every animal also has a {0} % chance of going manhunter.",
                                          "Dabei besteht für jedes Tier eine Chance von {0} %, zum Menschenjäger zu werden."),
}

HEDIFFS = [
    dict(name="DNDM_AngelBody_Fragility", en="angel's fragility", de="Engels-Zerbrechlichkeit", color="(0.62, 0.78, 0.96)",
         desc_en="An Angel's Fragility Field is nearby. Blows land harder and wounds close slower. It is for your own good.",
         desc_de="Ein Engels-Zerbrechlichkeitsfeld ist in der Nähe. Schläge treffen härter und Wunden schließen sich langsamer. Das ist zu deinem Besten.",
         stages=lambda i: "<statFactors><IncomingDamageFactor>%s</IncomingDamageFactor><InjuryHealingFactor>%s</InjuryHealingFactor></statFactors>" % (
             fmt(D["fragDamage"][i], False), fmt(D["fragHealing"][i], False))),
    dict(name="DNDM_AngelBody_Clumsy", en="angel's clumsiness", de="Engels-Tollpatschigkeit", color="(0.86, 0.72, 0.52)",
         desc_en="An Angel's Clumsy Totem is nearby. Hands are slower, work is slower, and the results are what they are.",
         desc_de="Ein Engels-Tollpatsch-Totem ist in der Nähe. Die Hände sind langsamer, die Arbeit ist langsamer, und die Ergebnisse sind, wie sie sind.",
         stages=lambda i: "<statFactors><WorkSpeedGlobal>%s</WorkSpeedGlobal></statFactors><capMods><li><capacity>Manipulation</capacity><postFactor>%s</postFactor></li></capMods>" % (
             fmt(D["clumsyWork"][i], False), fmt(1 - D["clumsyManip"][i], False))),
    dict(name="DNDM_AngelBody_PlagueImmunity", en="angel's incense", de="Engels-Weihrauch", color="(0.62, 0.86, 0.66)",
         desc_en="An Angel's Plague Censer is nearby. The air smells holy and the immune system is not impressed.",
         desc_de="Ein Engels-Seuchen-Räucherfass ist in der Nähe. Die Luft riecht heilig, und das Immunsystem ist nicht beeindruckt.",
         stages=lambda i: "<statFactors><ImmunityGainSpeed>%s</ImmunityGainSpeed></statFactors>" % fmt(D["plagueImmunity"][i], False)),
]

KEYED = {   # key suffix -> (en, de); area prefix is added
    "AngelBody": {
        "RangeCells": ("within {0} tiles", "im Umkreis von {0} Feldern"),
        "RangeMap": ("anywhere on the map", "überall auf der Karte"),
        "Every1": ("every day", "jeden Tag"),
        "EveryN": ("every {0} days", "alle {0} Tage"),
        "Days1": ("1 day", "1 Tag"),
        "DaysN": ("{0} days", "{0} Tage"),
        "NextIn": ("Next one in {0}.", "Das nächste Mal in {0}."),
        "PlagueMsg": ("{0} caught {1} from the Angel's censer. Character building.", "{0} hat sich {1} beim Engels-Räucherfass geholt. Charakterbildend."),
        "Stub": ("Ouch!", "Aua!"),
    },
    "AngelDecay": {
        "BlightMsg": ("{0} caught blight from the Angel's lamp.", "{0} hat Mehltau von der Engelslampe bekommen."),
        "ManhunterReason": ("the Angel's whistle", "die Engelspfeife"),
        "ManhunterMsg": ("{0} heard the Angel's whistle and snapped.", "{0} hat die Engelspfeife gehört und ist durchgedreht."),
        "RustStat": ("Angel's Rust Halo", "Engels-Rostnimbus"),
    },
}
KEYED["AngelBody"].update({"PlagueDeadly": (" Plague and malaria included: the Angels do not play favourites.", " Pest und Malaria inklusive: Die Engel haben keine Lieblinge."),
                           "PlagueMild": (" Nothing fatal on its own. Probably.", " Nichts davon ist für sich allein tödlich. Wahrscheinlich.")})


def tmpl_keyed(area):
    out = {}
    for f in FAM[area]:
        out["%s_Label_%s" % (area, f["id"])] = (f["en"], f["de"])
        out["%s_Desc_%s" % (area, f["id"])] = (f["desc_en"], f["desc_de"])
    for k, v in KEYED[area].items(): out["%s_%s" % (area, k)] = v
    for k, v in EXTRA.items():
        if k.startswith(area + "_"): out[k] = v
    return out


def desc_of(f, i, de):
    t = f["desc_de"] if de else f["desc_en"]
    a = f["args"](i, de)
    for n, v in enumerate(a): t = t.replace("{%d}" % n, v)
    if f["id"] == "Spark" and i + 1 >= D["sparkFireFrom"] and D["sparkFireDays"] > 0:
        e = EXTRA["AngelDecay_Desc_SparkFire"][1 if de else 0]
        t += " " + e.replace("{0}", fmt(D["sparkRadius"][i], de)).replace("{1}", every(D["sparkFireDays"], de))
    if f["id"] == "Wildness" and i + 1 >= D["wildManhunterFrom"]:
        e = EXTRA["AngelDecay_Desc_WildnessManhunter"][1 if de else 0]
        t += " " + e.replace("{0}", fmt(D["wildManhunter"] * 100, de, 1))
    return t


# ----------------------------------------------------------------------------------------------------------------- defs
def thing_xml(area, f, i):
    t = i + 1
    name = "DNDM_%s_%s_Mk%s" % (area, f["id"], ROMAN[i])
    comps = ""
    if f["kind"] in ("aura", "aura+source"):
        comps += ('      <li Class="DNDM.CompProperties_DNDMAngelAura">\n        <family>%s.%s</family>\n        <hediff>%s</hediff>\n        <who>Colonists</who>\n        <radius>%s</radius>\n      </li>\n'
                  % (area, f["id"], f["hediff"], D[{"Fragility": "fragRadius", "Clumsy": "clumsyRadius", "Plague": "plagueRadius"}[f["id"]]][i]))
    if f["kind"] in ("source", "aura+source"):
        radius = {"Plague": D["plagueRadius"], "Rust": D["rustRadius"], "Blight": D["blightRadius"], "Spark": D["sparkRadius"], "Wildness": D["wildRadius"]}[f["id"]][i]
        comps += ('      <li Class="DNDM.CompProperties_DNDMAngelSource">\n        <compClass>%s</compClass>\n        <family>%s.%s</family>\n        <radius>%s</radius>\n      </li>\n'
                  % (f["comp"], area, f["id"], radius))
    return """  <ThingDef ParentName="DNDM_%(area)s_Base">
    <defName>%(name)s</defName>
    <designatorDropdown>DNDM_Group_%(area)s_%(id)s</designatorDropdown>
    <label>%(en)s Mk. %(r)s</label>
    <description>%(desc)s</description>
    <graphicData>
      <texPath>Things/DNDM/Angel/%(folder)s/%(id)s_Mk%(r)s</texPath>
    </graphicData>
    <statBases>
      <WorkToBuild>%(work)d</WorkToBuild>
      <MaxHitPoints>%(hp)d</MaxHitPoints>
    </statBases>
    <uiOrder>%(ui)d</uiOrder>
    <comps>
      <li Class="CompProperties_Flickable" />
%(comps)s    </comps>
    <modExtensions>
      <li Class="DNDM.DNDMDefExtension">
        <category>%(area)s</category>
        <tier>%(t)d</tier>
      </li>
    </modExtensions>
  </ThingDef>
""" % dict(area=area, name=name, id=f["id"], en=esc(f["en"]), r=ROMAN[i], desc=esc(desc_of(f, i, False)), folder=area.replace("Angel", ""),
           work=[100, 200, 400][i], hp=[200, 300, 500][i], ui=f["ui"] + i, comps=comps, t=t)


def terrain_xml(area, f, i):
    t = i + 1
    return """  <TerrainDef ParentName="DNDM_%(area)s_FloorBase">
    <defName>DNDM_%(area)s_%(id)s_Mk%(r)s</defName>
    <designatorDropdown>DNDM_Group_%(area)s_%(id)s</designatorDropdown>
    <label>%(en)s Mk. %(r)s</label>
    <description>%(desc)s</description>
    <texturePath>Things/DNDM/Angel/%(folder)s/%(id)s</texturePath>
    <uiIconPath>Things/DNDM/Angel/%(folder)s/%(id)s_Mk%(r)s_MenuIcon</uiIconPath>
    <color>%(color)s</color>
    <renderPrecedence>%(rp)d</renderPrecedence>
    <uiOrder>%(ui)d</uiOrder>
    <statBases>
      <WorkToBuild>%(work)d</WorkToBuild>
      <Beauty>-%(beauty)d</Beauty>
      <Cleanliness>-1</Cleanliness>
    </statBases>
    <modExtensions>
      <li Class="DNDM.DNDMDefExtension"><category>%(area)s</category><tier>%(t)d</tier></li>
    </modExtensions>
  </TerrainDef>
""" % dict(area=area, id=f["id"], en=esc(f["en"]), r=ROMAN[i], desc=esc(desc_of(f, i, False)), folder=area.replace("Angel", ""),
           rp=326 + i, ui=f["ui"] + i, work=[40, 60, 100][i], beauty=[2, 4, 8][i], t=t, color=TERRAIN_COLORS[f["id"]][i])


# 2.2: one grayscale texture per floor family, the tier is the tint (= tools/art/dndmart/floors.py FLOOR_COLORS; that file draws the
# texture and the menu icons)
TERRAIN_COLORS = {"StubbingStone": ["(150,142,128)", "(140,132,120)", "(128,120,110)"]}


def defs_file(area):
    out = ['<?xml version="1.0" encoding="utf-8"?>', "<Defs>", ""]
    out.append("""  <!-- Generated by tools/defgen/angel_body_decay.py: do not edit. Angel's %s: buildings of three tiers in the Angel's architect tab.
       Descriptions carry the default numbers; the code rewrites label and description from the Keyed templates with the live settings. -->
  <ThingDef Name="DNDM_%s_Base" ParentName="BuildingBase" Abstract="True">
    <minifiedDef>MinifiedThing</minifiedDef>
    <thingCategories>
      <li>BuildingsMisc</li>
    </thingCategories>
    <designationCategory>DNDM_Angels</designationCategory>
    <altitudeLayer>Building</altitudeLayer>
    <passability>PassThroughOnly</passability>
    <fillPercent>0.2</fillPercent>
    <pathCost>30</pathCost>
    <size>(1,1)</size>
    <rotatable>false</rotatable>
    <defaultPlacingRot>South</defaultPlacingRot>
    <canOverlapZones>false</canOverlapZones>
    <leaveResourcesWhenKilled>false</leaveResourcesWhenKilled>
    <resourcesFractionWhenDeconstructed>0</resourcesFractionWhenDeconstructed>
    <tradeability>None</tradeability>
    <tickerType>Rare</tickerType>
    <uiIconScale>0.85</uiIconScale>
    <statBases>
      <MaxHitPoints>200</MaxHitPoints>
      <WorkToBuild>100</WorkToBuild>
      <Flammability>0</Flammability>
      <Beauty>0</Beauty>
      <Mass>8</Mass>
    </statBases>
    <graphicData>
      <texPath>Things/DNDM/Angel/%s/%s_MkI</texPath>
      <graphicClass>Graphic_Single</graphicClass>
      <shadowData>
        <volume>(0.5, 0.5, 0.4)</volume>
        <offset>(0, 0, -0.1)</offset>
      </shadowData>
    </graphicData>
    <building>
      <destroySound>BuildingDestroyed_Stone_Small</destroySound>
    </building>
  </ThingDef>
""" % (area[5:].lower(), area, area.replace("Angel", ""), FAM[area][0]["id"]))
    if area == "AngelBody":
        out.append("""  <TerrainDef Name="DNDM_AngelBody_FloorBase" ParentName="DNDM_FloorBase" Abstract="True">
    <designationCategory>DNDM_Angels</designationCategory>
    <edgeType>Hard</edgeType>
    <constructEffect>ConstructDirt</constructEffect>
    <takeFootprints>false</takeFootprints>
  </TerrainDef>
""")
    for f in FAM[area]:
        for i in range(3):
            out.append(terrain_xml(area, f, i) if f["kind"] == "terrain" else thing_xml(area, f, i))
    if area == "AngelBody":
        for h in HEDIFFS:
            stages = ""
            for i in range(3):
                stages += "      <li>\n%s        <label>Mk. %s</label>\n        %s\n      </li>\n" % (
                    "" if i == 0 else "        <minSeverity>%s</minSeverity>\n" % ["0", "1.5", "2.5"][i], ROMAN[i], h["stages"](i))
            out.append("""  <!-- Aura hediff of the %s: severity = tier of the strongest building in range (1 / 2 / 3), wears off 600 ticks after the last refresh.
       The stage numbers are the defaults; the code writes the live settings into them. -->
  <HediffDef>
    <defName>%s</defName>
    <label>%s</label>
    <description>%s</description>
    <hediffClass>HediffWithComps</hediffClass>
    <defaultLabelColor>%s</defaultLabelColor>
    <isBad>true</isBad>
    <everCurableByItem>false</everCurableByItem>
    <initialSeverity>1</initialSeverity>
    <maxSeverity>3</maxSeverity>
    <comps>
      <li Class="HediffCompProperties_Disappears">
        <disappearsAfterTicks>600~600</disappearsAfterTicks>
        <showRemainingTime>false</showRemainingTime>
      </li>
    </comps>
    <stages>
%s    </stages>
  </HediffDef>
""" % (h["name"].split("_")[-1].lower(), h["name"], esc(h["en"]), esc(h["desc_en"]), h["color"], stages))
    out.append("</Defs>")
    return "\n".join(out) + "\n"


def groups_file(area):
    out = ['<?xml version="1.0" encoding="utf-8"?>', "<Defs>"]
    for f in FAM[area]:
        out.append("""  <DesignatorDropdownGroupDef>
    <defName>DNDM_Group_%s_%s</defName>
    <label>%s</label>
    <description>%s</description>
    <iconSource>Placed</iconSource>
  </DesignatorDropdownGroupDef>""" % (area, f["id"], esc(f["en"]), esc(f["grp_en"])))
    out.append("</Defs>")
    return "\n".join(out) + "\n"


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


for area in ("AngelBody", "AngelDecay"):
    write("Common/Defs/%s/%s.xml" % (area, area), defs_file(area))
    write("Common/Defs/%s/%s_Groups.xml" % (area, area), groups_file(area))
    kt = tmpl_keyed(area)
    for lang, idx in (("English", 0), ("German", 1)):
        write("Common/Languages/%s/Keyed/DNDM_%s.xml" % (lang, area),
              lang_file([("DNDM_" + k, v[idx]) for k, v in kt.items()], "Generated by tools/defgen/angel_body_decay.py; the {n} are filled in by %sModule.UpdateTexts." % area[5:]))
    # German DefInjected
    things, terr = [], []
    for f in FAM[area]:
        for i in range(3):
            n = "DNDM_%s_%s_Mk%s" % (area, f["id"], ROMAN[i])
            tgt = terr if f["kind"] == "terrain" else things
            tgt.append((n + ".label", "%s Mk. %s" % (f["de"], ROMAN[i])))
            tgt.append((n + ".description", desc_of(f, i, True)))
    write("Common/Languages/German/DefInjected/ThingDef/%s.xml" % area, lang_file(things))
    if terr: write("Common/Languages/German/DefInjected/TerrainDef/%s.xml" % area, lang_file(terr))
    groups = []
    for f in FAM[area]:
        groups.append(("DNDM_Group_%s_%s.label" % (area, f["id"]), f["de"]))
        groups.append(("DNDM_Group_%s_%s.description" % (area, f["id"]), f["grp_de"]))
    write("Common/Languages/German/DefInjected/DesignatorDropdownGroupDef/%s.xml" % area, lang_file(groups))
    if area == "AngelBody":
        hed = []
        for h in HEDIFFS:
            hed.append((h["name"] + ".label", h["de"]))
            hed.append((h["name"] + ".description", h["desc_de"]))
        write("Common/Languages/German/DefInjected/HediffDef/%s.xml" % area, lang_file(hed))
print("written")
