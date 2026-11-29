#!/usr/bin/env python3
"""Writes the three Angel's other-mod areas of Definitely Not Dev Mode 2.1 (W7): defs, area Keyed texts, German DefInjected.

  python3 -I tools/defgen/angel_othermods.py

Output (overwritten):
  Areas/AngelDBH|AngelVPE|AngelCE/Defs/<Area>.xml
  Areas/<Area>/Languages/{English,German}/Keyed/DNDM_<Area>.xml
  Areas/<Area>/Languages/German/DefInjected/{ThingDef,DesignatorDropdownGroupDef}/DNDM_<Area>.xml
Numbers in the descriptions are the defaults of tools/settings/parts/angel{dbh,vpe,ce}.py (keep them in step).
"""
from pathlib import Path
from xml.sax.saxutils import escape as x

R = Path(__file__).resolve().parents[2]
ROMAN = ["I", "II", "III"]

AREAS = [
    dict(area="AngelDBH", short="DBH", family="LeakyPipe", uiorder=7210, tick="Never", comp="",
         en="Angel's Leaky Pipe", de="Engels-Leckrohr", need="Dubs Bad Hygiene", need_de="Dubs Bad Hygiene",
         group_en="Mk. I to III. Colonists need the toilet and the shower far more often. Only with Dubs Bad Hygiene.",
         group_de="Mk. I bis III. Kolonisten müssen viel öfter aufs Klo und unter die Dusche. Nur mit Dubs Bad Hygiene.",
         desc_en=[
             "Bladder and hygiene of every colonist on the map fall 1.5 times as fast while this stands. The plumbing finally gets the attention the developers always meant it to have. The strongest pipe counts, pipes never add up. Only with Dubs Bad Hygiene.",
             "Bladder and hygiene of every colonist on the map fall 2.5 times as fast while this stands. There is a queue now, and it is part of the colony's character. The strongest pipe counts. Only with Dubs Bad Hygiene.",
             "Bladder and hygiene of every colonist on the map fall 4 times as fast while this stands. Nobody leaves the bathroom for long, nobody stays clean for long, and the Angels call this a routine. The strongest pipe counts. Only with Dubs Bad Hygiene.",
         ],
         desc_de=[
             "Blase und Hygiene jedes Kolonisten auf der Karte fallen 1,5-mal so schnell, solange das hier steht. Die Rohrleitungen bekommen endlich die Aufmerksamkeit, die die Entwickler immer für sie vorgesehen hatten. Das stärkste Rohr zählt, Rohre addieren sich nie. Nur mit Dubs Bad Hygiene.",
             "Blase und Hygiene jedes Kolonisten auf der Karte fallen 2,5-mal so schnell, solange das hier steht. Es gibt jetzt eine Schlange, und sie gehört zum Charakter der Kolonie. Das stärkste Rohr zählt. Nur mit Dubs Bad Hygiene.",
             "Blase und Hygiene jedes Kolonisten auf der Karte fallen 4-mal so schnell, solange das hier steht. Keiner verlässt das Bad für lange, keiner bleibt lange sauber, und die Engel nennen das Routine. Das stärkste Rohr zählt. Nur mit Dubs Bad Hygiene.",
         ],
         keyed=[
             ("Label", "Angel's Leaky Pipe", "Engels-Leckrohr"),
             ("Toggle", "Switch on/off", "Ein-/ausschalten"),
             ("Toggle_Desc", "Switch this Angel's thing on or off. A colonist has to walk over and do it. The Angels call that free will.",
              "Dieses Engels-Ding ein- oder ausschalten. Ein Kolonist muss hinlaufen und es tun. Die Engel nennen das freien Willen."),
             ("Status", "Your colonists' {1} fall {0} times as fast.", "{1} deiner Kolonisten fallen {0}-mal so schnell."),
             ("Bladder", "bladder", "Blase"),
             ("Hygiene", "hygiene", "Hygiene"),
         ],
         ),
    dict(area="AngelVPE", short="VPE", family="Censor", uiorder=7220, tick="Never", comp="",
         en="Angel's Psychic Censor", de="Engels-Psychozensor", need="Vanilla Psycasts Expanded", need_de="Vanilla Psycasts Expanded",
         group_en="Mk. I to III. Psycasters learn slower and run hot. Only with Vanilla Psycasts Expanded.",
         group_de="Mk. I bis III. Psycaster lernen langsamer und laufen heiß. Nur mit Vanilla Psycasts Expanded.",
         desc_en=[
             "Your psycasters gain experience at 50 % of the usual speed and every psycast produces 1.5 times the neural heat while this stands. Power should be earned slowly and paid for in heat. The strongest censor counts. Only with Vanilla Psycasts Expanded.",
             "Your psycasters gain experience at 25 % of the usual speed and every psycast produces 2 times the neural heat while this stands. Sanctioned by the Angels as a humility exercise. The strongest censor counts. Only with Vanilla Psycasts Expanded.",
             "Your psycasters gain experience at 10 % of the usual speed and every psycast produces 3 times the neural heat while this stands. Mind powers were never meant to be convenient. The strongest censor counts. Only with Vanilla Psycasts Expanded.",
         ],
         desc_de=[
             "Deine Psycaster sammeln mit 50 % der üblichen Geschwindigkeit Erfahrung und jeder Psycast erzeugt 1,5-mal so viel Neuralhitze, solange das hier steht. Macht soll langsam verdient und in Hitze bezahlt werden. Der stärkste Zensor zählt. Nur mit Vanilla Psycasts Expanded.",
             "Deine Psycaster sammeln mit 25 % der üblichen Geschwindigkeit Erfahrung und jeder Psycast erzeugt 2-mal so viel Neuralhitze, solange das hier steht. Von den Engeln als Demutsübung genehmigt. Der stärkste Zensor zählt. Nur mit Vanilla Psycasts Expanded.",
             "Deine Psycaster sammeln mit 10 % der üblichen Geschwindigkeit Erfahrung und jeder Psycast erzeugt 3-mal so viel Neuralhitze, solange das hier steht. Geisteskräfte waren nie als bequem gedacht. Der stärkste Zensor zählt. Nur mit Vanilla Psycasts Expanded.",
         ],
         keyed=[
             ("Label", "Angel's Psychic Censor", "Engels-Psychozensor"),
             ("Toggle", "Switch on/off", "Ein-/ausschalten"),
             ("Toggle_Desc", "Switch this Angel's thing on or off. A colonist has to walk over and do it. The Angels call that free will.",
              "Dieses Engels-Ding ein- oder ausschalten. Ein Kolonist muss hinlaufen und es tun. Die Engel nennen das freien Willen."),
             ("Status", "Psycaster experience x{0}, neural heat per psycast x{1}.", "Psycaster-Erfahrung x{0}, Neuralhitze je Psycast x{1}."),
         ],
         ),
    dict(area="AngelCE", short="CE", family="Quartermaster", uiorder=7230, tick="Rare",
         comp="<compClass>DNDM.CompDNDMQuartermaster</compClass>",
         en="Angel's Quartermaster", de="Engels-Quartiermeister", need="Combat Extended", need_de="Combat Extended",
         group_en="Mk. I to III. Ammunition goes missing for audit, and reloading takes longer. Only with Combat Extended.",
         group_de="Mk. I bis III. Munition verschwindet zur Prüfung, und Nachladen dauert länger. Nur mit Combat Extended.",
         desc_en=[
             "Every day at midnight 3 % of every ammunition stack on the map is taken for audit, and your colonists need 1.5 times as long to reload. Somebody has to count the bullets. The strongest quartermaster counts. Only with Combat Extended.",
             "Every day at midnight 8 % of every ammunition stack on the map is taken for audit, and your colonists need 2 times as long to reload. The paperwork is thorough. The strongest quartermaster counts. Only with Combat Extended.",
             "Every day at midnight 20 % of every ammunition stack on the map is taken for audit, and your colonists need 3 times as long to reload. The auditors keep what they find, in a manner of speaking. The strongest quartermaster counts. Only with Combat Extended.",
         ],
         desc_de=[
             "Jeden Tag um Mitternacht werden 3 % jedes Munitionsstapels auf der Karte zur Prüfung eingezogen, und deine Kolonisten brauchen 1,5-mal so lange zum Nachladen. Irgendwer muss die Kugeln zählen. Der stärkste Quartiermeister zählt. Nur mit Combat Extended.",
             "Jeden Tag um Mitternacht werden 8 % jedes Munitionsstapels auf der Karte zur Prüfung eingezogen, und deine Kolonisten brauchen 2-mal so lange zum Nachladen. Der Papierkram ist gründlich. Der stärkste Quartiermeister zählt. Nur mit Combat Extended.",
             "Jeden Tag um Mitternacht werden 20 % jedes Munitionsstapels auf der Karte zur Prüfung eingezogen, und deine Kolonisten brauchen 3-mal so lange zum Nachladen. Die Prüfer behalten, was sie finden, sozusagen. Der stärkste Quartiermeister zählt. Nur mit Combat Extended.",
         ],
         keyed=[
             ("Label", "Angel's Quartermaster", "Engels-Quartiermeister"),
             ("Toggle", "Switch on/off", "Ein-/ausschalten"),
             ("Toggle_Desc", "Switch this Angel's thing on or off. A colonist has to walk over and do it. The Angels call that free will.",
              "Dieses Engels-Ding ein- oder ausschalten. Ein Kolonist muss hinlaufen und es tun. Die Engel nennen das freien Willen."),
             ("Status", "Takes {0} % of every ammunition stack at midnight. Reloading takes {1} times as long.", "Zieht um Mitternacht {0} % jedes Munitionsstapels ein. Nachladen dauert {1}-mal so lange."),
             ("Audited", "Quartermaster audit: {0} rounds of ammunition went missing for the good of the paperwork.", "Prüfung des Quartiermeisters: {0} Schuss Munition sind zugunsten des Papierkrams verschwunden."),
         ],
         ),
]

HP = {1: 300, 2: 400, 3: 500}
WORK = {1: 100, 2: 200, 3: 400}
STEEL = {1: 10, 2: 20, 3: 40}


def thing(a, t):
    fam, area = a["family"], a["area"]
    name = "DNDM_%s_%s_Mk%s" % (area, fam, ROMAN[t - 1])
    return """  <ThingDef ParentName="BuildingBase">
    <defName>%(name)s</defName>
    <label>%(label)s Mk. %(r)s</label>
    <designatorDropdown>DNDM_Group_%(area)s_%(fam)s</designatorDropdown>
    <description>%(desc)s</description>
    <thingClass>Building</thingClass>
    <graphicData>
      <texPath>Things/DNDM/Angel/%(short)s/%(fam)s_Mk%(r)s</texPath>
      <graphicClass>Graphic_Single</graphicClass>
      <drawSize>(1,1)</drawSize>
      <shadowData>
        <volume>(0.45, 0.5, 0.40)</volume>
      </shadowData>
    </graphicData>
    <size>(1,1)</size>
    <rotatable>false</rotatable>
    <minifiedDef>MinifiedThing</minifiedDef>
    <thingCategories>
      <li>BuildingsMisc</li>
    </thingCategories>
    <tradeability>None</tradeability>
    <designationCategory>DNDM_Angels</designationCategory>
    <altitudeLayer>Building</altitudeLayer>
    <passability>PassThroughOnly</passability>
    <fillPercent>0.4</fillPercent>
    <pathCost>30</pathCost>
    <canOverlapZones>false</canOverlapZones>
    <leaveResourcesWhenKilled>false</leaveResourcesWhenKilled>
    <resourcesFractionWhenDeconstructed>0</resourcesFractionWhenDeconstructed>
    <tickerType>%(tick)s</tickerType>
    <uiOrder>%(ui)d</uiOrder>
    <costList>
      <Steel>%(steel)d</Steel>
    </costList>
    <statBases>
      <MaxHitPoints>%(hp)d</MaxHitPoints>
      <WorkToBuild>%(work)d</WorkToBuild>
      <Flammability>0</Flammability>
      <Mass>15</Mass>
    </statBases>
    <building>
      <destroySound>BuildingDestroyed_Metal_Medium</destroySound>
    </building>
    <comps>
      <li Class="CompProperties_Flickable">
        <commandLabelKey>DNDM_%(area)s_Toggle</commandLabelKey>
        <commandDescKey>DNDM_%(area)s_Toggle_Desc</commandDescKey>
      </li>
      <li Class="DNDM.CompProperties_DNDMAngelModSource">
        %(comp)s
        <area>%(area)s</area>
        <family>%(fam)s</family>
      </li>
    </comps>
    <modExtensions>
      <li Class="DNDM.DNDMDefExtension">
        <category>%(area)s</category>
        <tier>%(t)d</tier>
      </li>
    </modExtensions>
  </ThingDef>
""" % dict(name=name, label=x(a["en"]), r=ROMAN[t - 1], area=area, fam=fam, short=a["short"], desc=x(a["desc_en"][t - 1]),
           tick=a["tick"], ui=a["uiorder"] + t, steel=STEEL[t], hp=HP[t], work=WORK[t], comp=a["comp"], t=t)


def write(path, text):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(text, encoding="utf-8")


for a in AREAS:
    area, fam = a["area"], a["family"]
    base = R / "Areas" / area
    defs = ['<?xml version="1.0" encoding="utf-8"?>', "<Defs>", "",
            "  <!-- ===== Area \"%s\": Angel's things for %s (generated by tools/defgen/angel_othermods.py). Loaded only when %s is active (LoadFolders IfModActive). ===== -->" % (area, a["need"], a["need"]), "",
            "  <DesignatorDropdownGroupDef>",
            "    <defName>DNDM_Group_%s_%s</defName>" % (area, fam),
            "    <label>%s</label>" % x(a["en"]),
            "    <description>%s</description>" % x(a["group_en"]),
            "    <iconSource>Placed</iconSource>",
            "  </DesignatorDropdownGroupDef>", ""]
    for t in (1, 2, 3):
        defs.append(thing(a, t))
    defs.append("</Defs>")
    write(base / "Defs" / (area + ".xml"), "\n".join(defs) + "\n")

    for lang, idx in (("English", 1), ("German", 2)):
        k = ['<?xml version="1.0" encoding="utf-8"?>', "<LanguageData>", "  <!-- generated by tools/defgen/angel_othermods.py -->"]
        for key, *txt in a["keyed"]:
            k.append("  <DNDM_%s_%s>%s</DNDM_%s_%s>" % (area, key, x(txt[idx - 1]), area, key))
        k.append("</LanguageData>")
        write(base / "Languages" / lang / "Keyed" / ("DNDM_%s.xml" % area), "\n".join(k) + "\n")

    g = ['<?xml version="1.0" encoding="utf-8"?>', "<LanguageData>",
         "  <DNDM_Group_%s_%s.label>%s</DNDM_Group_%s_%s.label>" % (area, fam, x(a["de"]), area, fam),
         "  <DNDM_Group_%s_%s.description>%s</DNDM_Group_%s_%s.description>" % (area, fam, x(a["group_de"]), area, fam), "</LanguageData>"]
    write(base / "Languages/German/DefInjected/DesignatorDropdownGroupDef" / ("DNDM_%s.xml" % area), "\n".join(g) + "\n")
    th = ['<?xml version="1.0" encoding="utf-8"?>', "<LanguageData>"]
    for t in (1, 2, 3):
        n = "DNDM_%s_%s_Mk%s" % (area, fam, ROMAN[t - 1])
        th.append("  <%s.label>%s Mk. %s</%s.label>" % (n, x(a["de"]), ROMAN[t - 1], n))
        th.append("  <%s.description>%s</%s.description>" % (n, x(a["desc_de"][t - 1]), n))
    th.append("</LanguageData>")
    write(base / "Languages/German/DefInjected/ThingDef" / ("DNDM_%s.xml" % area), "\n".join(th) + "\n")

# the one shared key of the three areas lives in Common (the comp is compiled in the main assembly)
for lang, txt in (("English", "Switched off."), ("German", "Ausgeschaltet.")):
    write(R / "Common/Languages" / lang / "Keyed" / "DNDM_AngelOtherMods.xml",
          '<?xml version="1.0" encoding="utf-8"?>\n<LanguageData>\n  <!-- 2.1: shared text of the Angel\'s areas for other mods -->\n  <DNDM_AngelSource_Off>%s</DNDM_AngelSource_Off>\n</LanguageData>\n' % txt)
print("wrote", ", ".join(a["area"] for a in AREAS))
