#!/usr/bin/env python3
"""Writes the Devil's genes of the Genes area (Biotech) for Definitely Not Dev Mode.

  python3 -I tools/defgen/genes.py

Output (overwritten):
  Areas/Genes/Defs/Genes_DevilsGenes.xml                            GeneCategoryDef, GeneDefs, hunger HediffDef, mood ThoughtDef
  Areas/Genes/Languages/German/DefInjected/<Type>/DNDM_Genes_*.xml  German labels and descriptions

Rules every gene follows (see handoff/DNDM_Genes.md):
  biostatCpx / Met / Arc 0 (never costs xenotype budget), selectionWeight 0 and canGenerateInGeneSet false (the two flags
  vanilla reads when it rolls random genes for genepacks, traders, quests and appearance), marketValueFactor 0 (no wealth),
  own display category, one exclusion tag per family (only one tier is active at a time), no stat from another mod.
Numbers live here, in the def; the game's gene tooltip lists them, so descriptions carry no numbers.
"""
from pathlib import Path
from xml.sax.saxutils import escape as e

R = Path(__file__).resolve().parents[2]
DEFS = R / "Areas/Genes/Defs/Genes_DevilsGenes.xml"
DI = R / "Areas/Genes/Languages/German/DefInjected"
ROMAN = ["I", "II", "III"]

# family, EN name, DE name, EN adj, EN text, DE text, xml per tier (callable tier value -> xml)
def factors(stat):
    return lambda v: "<statFactors><%s>%s</%s></statFactors>" % (stat, v, stat)


def offsets(stat):
    return lambda v: "<statOffsets><%s>%s</%s></statOffsets>" % (stat, v, stat)


TIERED = [
    ("Work", "Devil's hands", "Teufelshände", "devil-handed",
     "Work goes faster. Nobody asks how.", "Arbeit geht schneller. Niemand fragt, wie.",
     factors("WorkSpeedGlobal"), [3, 10, 100]),
    ("Learning", "Devil's wit", "Teufelswitz", "devil-witted",
     "Learns everything at a speed teachers find insulting.", "Lernt alles in einem Tempo, das Lehrer als Beleidigung empfinden.",
     factors("GlobalLearningFactor"), [3, 10, 100]),
    ("Immunity", "Devil's blood", "Teufelsblut", "devil-blooded",
     "Builds immunity faster. Diseases lose the race more often.", "Baut schneller Immunität auf. Krankheiten verlieren das Rennen öfter.",
     factors("ImmunityGainSpeed"), [3, 10, 100]),
    ("Healing", "Devil's flesh", "Teufelsfleisch", "devil-fleshed",
     "Wounds close faster. Doctors feel underused.", "Wunden schließen sich schneller. Ärzte fühlen sich unterfordert.",
     factors("InjuryHealingFactor"), [3, 10, 100]),
    ("Carry", "Devil's back", "Teufelsrücken", "devil-backed",
     "Carries more. The back does not complain, which is suspicious.", "Trägt mehr. Der Rücken beschwert sich nicht, was verdächtig ist.",
     factors("CarryingCapacity"), [3, 10, 100]),
    ("Hunger", "Devil's stomach", "Teufelsmagen", "devil-bellied",
     "Gets hungry less often. Still eats, out of politeness.", "Wird seltener hungrig. Isst trotzdem, aus Höflichkeit.",
     None, [0.75, 0.5, 0.01]),
    ("Sleep", "Devil's eyes", "Teufelsaugen", "devil-eyed",
     "Gets tired less often. Bedtime becomes a suggestion.", "Wird seltener müde. Schlafenszeit wird zur Empfehlung.",
     factors("RestFallRateFactor"), [0.75, 0.5, 0.01]),
    ("Pain", "Devil's nerves", "Teufelsnerven", "devil-nerved",
     "Feels less pain. Feels the same about it.", "Spürt weniger Schmerz. Und findet das auch nicht weiter schlimm.",
     lambda v: "<painFactor>%s</painFactor>" % v, [0.75, 0.5, 0.01]),
    ("PsyDown", "Devil's calm", "Teufelsruhe", "devil-calm",
     "Psychic sensitivity goes down. Psychic drones get a busy signal.", "Psychische Empfindlichkeit sinkt. Psychische Drohnen bekommen ein Besetztzeichen.",
     factors("PsychicSensitivity"), [0.75, 0.5, 0.01]),
    ("PsyUp", "Devil's ear", "Teufelsohr", "devil-eared",
     "Psychic sensitivity goes up. So does everything that comes with it, good and bad.", "Psychische Empfindlichkeit steigt. Mit allem, was dazugehört, Gutes wie Schlechtes.",
     offsets("PsychicSensitivity"), [0.25, 0.5, 0.99]),
    ("Move", "Devil's legs", "Teufelsbeine", "devil-legged",
     "Moves faster. Arrives before the excuse.", "Bewegt sich schneller. Ist da, bevor die Ausrede fertig ist.",
     factors("MoveSpeed"), [1.25, 1.5, 1.99]),
    ("Aim", "Devil's aim", "Teufelsauge", "devil-aimed",
     "Shoots better, counted in skill levels. Aims faster too.", "Schießt besser, gerechnet in Fertigkeitsstufen. Zielt auch schneller.",
     lambda v: "<statOffsets><ShootingAccuracyPawn>%s</ShootingAccuracyPawn></statOffsets><statFactors><AimingDelayFactor>%s</AimingDelayFactor></statFactors>"
     % (v[0], v[1]), [(5, 0.75), (10, 0.5), (20, 0.25)]),
    ("Melee", "Devil's fists", "Teufelsfäuste", "devil-fisted",
     "Hits more often in melee, counted in skill levels, and harder.", "Trifft im Nahkampf öfter, gerechnet in Fertigkeitsstufen, und härter.",
     lambda v: "<statOffsets><MeleeHitChance>%s</MeleeHitChance></statOffsets><statFactors><MeleeDamageFactor>%s</MeleeDamageFactor></statFactors>"
     % (v[0], v[1]), [(5, 1.25), (10, 1.5), (20, 1.99)]),
    ("Beauty", "Devil's face", "Teufelsgesicht", "devil-faced",
     "Looks better, whatever the market says. People like that, mostly.", "Sieht besser aus, egal was der Markt sagt. Die Leute mögen das, meistens.",
     offsets("PawnBeauty"), [2, 4, 8]),
    ("Mood", "Devil's grin", "Teufelsgrinsen", "devil-grinning",
     "A permanent good mood that does not depend on anything. Not even on reasons.", "Dauerhaft gute Laune, die von nichts abhängt. Nicht einmal von Gründen.",
     None, [10, 25, 50]),
]

SINGLE = [
    ("Youth", "Devil's youth", "Teufelsjugend", "ageless",
     "Ages normally until adulthood, then stops. No archites, no capsules, no questions.",
     "Altert normal, bis die Person erwachsen ist, dann nicht mehr. Ohne Architen, ohne Kapseln, ohne Fragen.",
     "<biologicalAgeTickFactorFromAgeCurve><points><li>(13, 1)</li><li>(18.5, 0)</li></points></biologicalAgeTickFactorFromAgeCurve>"),
    ("Immortal", "Devil's deal", "Teufelspakt", "deathless",
     "Can only die when the brain is destroyed. The free version of deathless, minus the archites.",
     "Stirbt nur, wenn das Gehirn zerstört wird. Die kostenlose Fassung von „unsterblich“, ohne die Architen.",
     "<geneClass>Gene_Deathless</geneClass><customEffectDescriptions><li>Can only die from destruction of brain.</li></customEffectDescriptions>"),
    ("Disease", "Devil's immunity", "Teufelsimmunität", "plague-proof",
     "Immune to the usual illnesses, like perfect immunity, without the archite bill.",
     "Immun gegen die üblichen Krankheiten, wie perfekte Immunität, ohne die Architen-Rechnung.",
     "<makeImmuneTo><li>Flu</li><li>Malaria</li><li>SleepingSickness</li><li>Plague</li><li>WoundInfection</li><li>LungRot</li>"
     "<li>GutWorms</li><li>MuscleParasites</li><li>OrganDecay</li></makeImmuneTo>"),
    ("Senescence", "Devil's bones", "Teufelsknochen", "unaging",
     "Never gets cancer, bad backs, cataracts, dementia or the other gifts of old age.",
     "Bekommt nie Krebs, Rückenleiden, grauen Star, Demenz oder die anderen Geschenke des Alters.",
     "<hediffGiversCannotGive><li>Carcinoma</li><li>HeartAttack</li><li>BadBack</li><li>Frail</li><li>Cataract</li><li>Dementia</li>"
     "<li>Alzheimers</li><li>Asthma</li><li>HeartArteryBlockage</li></hediffGiversCannotGive>"),
    ("Toxic", "Devil's lungs", "Teufelslunge", "tox-proof",
     "Toxic buildup, toxic gas and polluted air do nothing. The lungs consider them seasoning.",
     "Giftaufbau, Giftgas und verschmutzte Luft bewirken nichts. Die Lunge hält sie für Gewürz.",
     "<statOffsets><ToxicResistance>1</ToxicResistance><ToxicEnvironmentResistance>1</ToxicEnvironmentResistance></statOffsets>"
     "<immuneToToxGasExposure>true</immuneToToxGasExposure>"),
    ("Temperature", "Devil's skin", "Teufelshaut", "weatherproof",
     "Comfortable from deep frost to open flame, and in vacuum the skin does not burn. Clothes become a fashion choice.",
     "Behaglich von tiefem Frost bis zur offenen Flamme, und im Vakuum verbrennt die Haut nicht. Kleidung wird zur Stilfrage.",
     "<statOffsets><ComfyTemperatureMin>-200</ComfyTemperatureMin><ComfyTemperatureMax>200</ComfyTemperatureMax></statOffsets>"
     "<immuneToVacuumBurns>true</immuneToVacuumBurns>"),
    ("Unbreakable", "Devil's will", "Teufelswille", "unbreakable",
     "The mental break threshold drops to the floor. Bad days stay days.",
     "Die Schwelle für Nervenzusammenbrüche sinkt auf den Boden. Schlechte Tage bleiben Tage.",
     "<statOffsets><MentalBreakThreshold>-1</MentalBreakThreshold></statOffsets>"),
    ("Scars", "Devil's hide", "Teufelsfell", "scarless",
     "Wounds never leave permanent damage. The skin has a short memory.",
     "Wunden hinterlassen nie bleibende Schäden. Die Haut hat ein kurzes Gedächtnis.",
     "<preventPermanentWounds>true</preventPermanentWounds>"),
    ("Fast", "Devil's fast", "Teufelsfasten", "foodless",
     "Has no food need at all. Fair warning: meals, feasts and food thoughts stop mattering to this one.",
     "Hat überhaupt kein Hungerbedürfnis. Fairer Hinweis: Mahlzeiten, Feste und Essensgedanken sind dieser Person dann egal.",
     "<disablesNeeds><li>Food</li></disablesNeeds>"),
    ("Insomnia", "Devil's insomnia", "Teufelsschlaflosigkeit", "sleepless",
     "Has no rest need at all. Fair warning: beds become furniture.",
     "Hat überhaupt kein Schlafbedürfnis. Fairer Hinweis: Betten werden zu Möbeln.",
     "<disablesNeeds><li>Rest</li></disablesNeeds>"),
]


def gene_xml(defname, label, adj, desc, icon, order, tag, body, tier):
    ext = "<modExtensions><li Class=\"DNDM.DNDMDefExtension\"><category>Genes</category><tier>%d</tier></li></modExtensions>" % tier
    tags = "<exclusionTags><li>%s</li></exclusionTags>" % tag if tag else ""
    return ("  <GeneDef ParentName=\"DNDM_GeneBase\">\n    <defName>%s</defName>\n    <label>%s</label>\n    <labelShortAdj>%s</labelShortAdj>\n"
            "    <description>%s</description>\n    <iconPath>%s</iconPath>\n    <displayOrderInCategory>%d</displayOrderInCategory>\n"
            "    %s\n    %s\n    %s\n  </GeneDef>\n") % (defname, e(label), e(adj), e(desc), icon, order, tags, body, ext)


def main():
    out = ['<?xml version="1.0" encoding="utf-8"?>',
           "<!-- Generated by tools/defgen/genes.py. Edit the generator, not this file. -->",
           "<Defs>", "",
           "  <GeneCategoryDef>\n    <defName>DNDM_DevilsGenes</defName>\n    <label>Devil's genes</label>\n"
           "    <displayPriorityInXenotype>1100</displayPriorityInXenotype>\n    <displayPriorityInGenepack>1100</displayPriorityInGenepack>\n  </GeneCategoryDef>\n",
           "  <!-- Base: free, never rolled for anyone (vanilla reads selectionWeight and canGenerateInGeneSet when it rolls genes),\n"
           "       worth nothing, own category. -->\n"
           "  <GeneDef Name=\"DNDM_GeneBase\" Abstract=\"True\">\n    <displayCategory>DNDM_DevilsGenes</displayCategory>\n"
           "    <biostatCpx>0</biostatCpx>\n    <biostatMet>0</biostatMet>\n    <biostatArc>0</biostatArc>\n"
           "    <selectionWeight>0</selectionWeight>\n    <canGenerateInGeneSet>false</canGenerateInGeneSet>\n"
           "    <marketValueFactor>0</marketValueFactor>\n  </GeneDef>\n"]
    de = {"GeneDef": [], "GeneCategoryDef": ["  <DNDM_DevilsGenes.label>Teufelsgene</DNDM_DevilsGenes.label>"],
          "HediffDef": [], "ThoughtDef": []}
    order = 0
    for fam, en, dn, adj, ten, tde, fn, vals in TIERED:
        for t in (1, 2, 3):
            order += 1
            dname = "DNDM_Gene_%s_Mk%s" % (fam, ROMAN[t - 1])
            v = vals[t - 1]
            if fam == "Hunger":
                body = "<geneClass>DNDM.Gene_DNDMHunger</geneClass><customEffectDescriptions><li>Hunger rate: x%s</li></customEffectDescriptions>" % v
            elif fam == "Mood":
                body = "<customEffectDescriptions><li>Mood: +%s</li></customEffectDescriptions>" % v
            else:
                body = fn(v)
            out.append(gene_xml(dname, "%s Mk. %s" % (en, ROMAN[t - 1]), adj, ten, "DNDM/Genes/Icons/Gene_%s_Mk%s" % (fam, ROMAN[t - 1]),
                                order, "DNDM_" + fam, body, t))
            de["GeneDef"].append("  <%s.label>%s Mk. %s</%s.label>" % (dname, e(dn), ROMAN[t - 1], dname))
            de["GeneDef"].append("  <%s.description>%s</%s.description>" % (dname, e(tde), dname))
            if fam == "Hunger":
                de["GeneDef"].append("  <%s.customEffectDescriptions.0>Hungerrate: x%s</%s.customEffectDescriptions.0>" % (dname, str(v).replace(".", ","), dname))
            if fam == "Mood":
                de["GeneDef"].append("  <%s.customEffectDescriptions.0>Stimmung: +%s</%s.customEffectDescriptions.0>" % (dname, v, dname))
    for fam, en, dn, adj, ten, tde, body in SINGLE:
        order += 1
        dname = "DNDM_Gene_%s" % fam
        out.append(gene_xml(dname, en, adj, ten, "DNDM/Genes/Icons/Gene_%s" % fam, order, "DNDM_" + fam, body, 0))
        de["GeneDef"].append("  <%s.label>%s</%s.label>" % (dname, e(dn), dname))
        de["GeneDef"].append("  <%s.description>%s</%s.description>" % (dname, e(tde), dname))
        if "customEffectDescriptions" in body:
            de["GeneDef"].append("  <%s.customEffectDescriptions.0>Kann nur durch Zerstörung des Gehirns sterben.</%s.customEffectDescriptions.0>" % (dname, dname))

    # hunger hediff: stage factor is written by Hediff_DNDMHunger from the gene's tier (factors below, same order as the genes)
    out.append("  <!-- Devil's stomach: kept on the pawn by Gene_DNDMHunger, removes itself when no active Devil's stomach gene is left.\n"
               "       Hunger is not a stat in 1.7 (Need_Food multiplies hediff stages), hence the hediff. -->\n"
               "  <HediffDef>\n    <defName>DNDM_Genes_DevilsStomach</defName>\n    <hediffClass>DNDM.Hediff_DNDMHunger</hediffClass>\n"
               "    <label>Devil's stomach</label>\n    <description>Hunger slowed down by a Devil's stomach gene.</description>\n"
               "    <isBad>false</isBad>\n    <everCurableByItem>false</everCurableByItem>\n"
               "    <modExtensions><li Class=\"DNDM.DNDMGeneHunger\"><factors><li>%s</li><li>%s</li><li>%s</li></factors></li></modExtensions>\n"
               "  </HediffDef>\n" % tuple(TIERED[5][7]))
    de["HediffDef"] += ["  <DNDM_Genes_DevilsStomach.label>Teufelsmagen</DNDM_Genes_DevilsStomach.label>",
                        "  <DNDM_Genes_DevilsStomach.description>Hunger, verlangsamt durch ein Teufelsmagen-Gen.</DNDM_Genes_DevilsStomach.description>"]
    mood = TIERED[14][7]
    out.append("  <!-- Devil's grin: stage = tier of the best active mood gene (ThoughtWorker_DNDMGeneMood). -->\n"
               "  <ThoughtDef>\n    <defName>DNDM_Genes_DevilsGrin</defName>\n    <workerClass>DNDM.ThoughtWorker_DNDMGeneMood</workerClass>\n"
               "    <validWhileDespawned>true</validWhileDespawned>\n    <stages>\n"
               + "".join("      <li><label>Devil's grin</label><description>Everything is fine. It just is.</description><baseMoodEffect>%d</baseMoodEffect></li>\n" % m for m in mood)
               + "    </stages>\n  </ThoughtDef>\n")
    for i in range(3):
        de["ThoughtDef"] += ["  <DNDM_Genes_DevilsGrin.stages.%d.label>Teufelsgrinsen</DNDM_Genes_DevilsGrin.stages.%d.label>" % (i, i),
                             "  <DNDM_Genes_DevilsGrin.stages.%d.description>Alles ist gut. Einfach so.</DNDM_Genes_DevilsGrin.stages.%d.description>" % (i, i)]
    out.append("</Defs>\n")
    DEFS.parent.mkdir(parents=True, exist_ok=True)
    DEFS.write_text("\n".join(out), encoding="utf-8")
    for typ, lines in de.items():
        f = DI / typ / ("DNDM_Genes_%s.xml" % typ.replace("Def", "s"))
        f.parent.mkdir(parents=True, exist_ok=True)
        f.write_text('<?xml version="1.0" encoding="utf-8"?>\n<!-- Generated by tools/defgen/genes.py -->\n<LanguageData>\n' + "\n".join(lines) + "\n</LanguageData>\n", encoding="utf-8")
    print("genes:", order, "->", DEFS.relative_to(R))


if __name__ == "__main__":
    main()
