#if JB_TESTS
// dndm.anomaly: area Anomaly, merged handoff DNDM_Areas_merged.md tests 47-57, plus the unverified points of DNDM_Gravship.md
// (ritual focus = full final quality, entity ejection paths).
//   JBFramework/tools/jbmod DefinitelyNotDevMode test dndm.anomaly <label>
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using JBFramework;
using JBFramework.Testing;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI.Group;
using static DNDM.Testing.DNDMTestKit;
using static DNDM.Testing.AreaKit;

namespace DNDM.Testing
{
    sealed class AnomalySuite : KitTestSuite
    {
        public override string Name => "dndm.anomaly";
        public override int MaxTicks => 20000;

        readonly List<Thing> made = new List<Thing>();
        Thing Keep(Thing x) { if (x != null) made.Add(x); return x; }
        static ThingDef A(string fam, int tier = 0) => T("DNDM_Anomaly_" + fam + (tier > 0 ? "_Mk" + KitTiers.Roman(tier) : ""));

        static Pawn Entity(string kind)
        {
            var k = DefDatabase<PawnKindDef>.GetNamedSilentFail(kind);
            if (k == null) return null;
            return PawnGenerator.GeneratePawn(new PawnGenerationRequest(k, Faction.OfEntities, forceGenerateNewPawn: true));
        }

        static bool Hold(Building_HoldingPlatform plat, Pawn p)
        {
            if (plat == null || p == null) return false;
            if (p.Spawned) p.DeSpawn();
            bool ok = plat.innerContainer.TryAdd(p);
            p.TryGetComp<CompHoldingPlatformTarget>()?.Notify_HeldOnPlatform(plat.innerContainer);
            return ok && plat.Occupied;
        }

        public override IEnumerable<int> Run(TestContext t)
        {
            if (!ModsConfig.AnomalyActive) { t.Check(AnomalyModule.Instance == null || !AnomalyModule.Instance.Available, "without Anomaly the area is absent"); yield break; }
            var g = new SettingsGuard();
            try { foreach (var y in Body(t, g)) yield return y; }
            finally
            {
                g.Restore();
                foreach (var x in Enumerable.Reverse(made)) Gone(x);
                made.Clear();
            }
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            var m = AnomalyModule.Instance;
            var map = t.Map;
            t.Check(m != null, "Anomaly module registered");
            if (m == null) yield break;
            if (!Field(map, 22, 14, out var r)) { t.Check(false, "a free 22x14 area"); yield break; }
            Clear(map, r);

            // 47. platforms: buildable before monolith level 1, strength -----------------------------------------------------------
            var p1d = A("HoldingPlatform", 1);
            t.Check(p1d != null && p1d.researchPrerequisites.NullOrEmpty() && p1d.minMonolithLevel == 0 && p1d.IsResearchFinished, "Devil's Holding Platform: no research, monolith level 0 (" + p1d?.minMonolithLevel + "), current level " + Find.Anomaly.Level);
            var gate = p1d?.PlaceWorkers?.OfType<PlaceWorker_DNDMGate>().FirstOrDefault();
            t.Check(gate == null || gate.IsBuildDesignatorVisible(p1d), "visible in the architect");
            var van = Keep(Put(map, ThingDef.Named("HoldingPlatform"), r.Min + new IntVec3(2, 0, 2))) as Building_HoldingPlatform;
            var pl1 = Keep(Put(map, p1d, r.Min + new IntVec3(6, 0, 2))) as Building_HoldingPlatform;
            var pl2 = Keep(Put(map, A("HoldingPlatform", 2), r.Min + new IntVec3(10, 0, 2))) as Building_HoldingPlatform;
            var pl3 = Keep(Put(map, A("HoldingPlatform", 3), r.Min + new IntVec3(14, 0, 2))) as Building_HoldingPlatform;
            float sv = van.GetStatValue(StatDefOf.ContainmentStrength), s1 = pl1.GetStatValue(StatDefOf.ContainmentStrength), s2 = pl2.GetStatValue(StatDefOf.ContainmentStrength);
            t.Check(Mathf.Abs(s1 - sv - 50f) < 1f && Mathf.Abs(s2 - sv - 150f) < 1f, "containment strength vanilla " + sv + ", Mk. I " + s1 + " (+50), Mk. II " + s2 + " (+150)");

            // 48. Mk. III absolute --------------------------------------------------------------------------------------------------
            var rev = Entity("Revenant");
            t.Check(Hold(pl3, rev), "a revenant is held on the Mk. III platform");
            var sb = new System.Text.StringBuilder();
            float mtb3 = ContainmentUtility.InitiateEscapeMtbDays(rev, sb);
            t.Check(mtb3 < 0f && sb.ToString().Contains("DNDM_Anomaly_EscapeNever".Translate().ToString()), "Mk. III: escape MTB " + mtb3 + " (never), explained: \"" + "DNDM_Anomaly_EscapeNever".Translate().ToString() + "\"");
            yield return 2500 * 3;
            t.Check(pl3.HeldPawn == rev, "still held after 3 escape checks (7500 ticks; vanilla rolls every 2500)");
            // the one direct ejection path in vanilla (besides releasing, a player choice) is the platform leaving the map: destroyed or
            // deconstructed (Building_HoldingPlatform.DeSpawn → EjectContents). Escape rolls, joining an escape and going active are patched.
            pl3.TakeDamage(new DamageInfo(DamageDefOf.Bomb, 99999f));
            t.Check(pl3.Spawned && pl3.HeldPawn == rev && !pl3.def.useHitPoints, "Mk. III takes no damage: a 99,999 bomb hit leaves it standing, the revenant held");
            g.Set("dndm.anomalyMk3Absolute", false); Apply();
            float mtbOff = ContainmentUtility.InitiateEscapeMtbDays(rev);
            t.Check(mtbOff > 0f, "mk3Absolute off: vanilla escape rules for Mk. III (revenant MTB " + mtbOff.ToString("0.0") + " days)");
            g.Set("dndm.anomalyMk3Absolute", true); Apply();
            var noc = Entity("Nociosphere");
            if (noc != null)
            {
                var act = noc.TryGetComp<CompActivity>();
                Gone(rev);
                Hold(pl3, noc);
                act?.SetActivity(0.9f);
                t.Check(act != null && act.ActivityLevel <= 0.001f, "nociosphere on Mk. III: activity pinned at 0 (" + act?.ActivityLevel + ")");
                act?.AdjustActivity(0.5f);
                t.Check(act != null && act.ActivityLevel <= 0.001f, "also after a push (" + act?.ActivityLevel + ")");
                Gone(noc);
            }
            else Gone(rev);

            // 49. warden ---------------------------------------------------------------------------------------------------------
            var fb1 = Entity("Fingerspike") ?? Entity("Toughspike");
            t.Check(Hold(van, fb1), "an entity (" + fb1?.def.label + ") on a vanilla platform");
            float mtbVan = ContainmentUtility.InitiateEscapeMtbDays(fb1);
            var warden = Keep(Put(map, AnomalyModule.WardenDef, r.Min + new IntVec3(18, 0, 2)));
            float mtbW = ContainmentUtility.InitiateEscapeMtbDays(fb1);
            t.Check(mtbVan > 0f && mtbW < 0f, "Warden on the map: vanilla platform MTB " + mtbVan.ToString("0.0") + " d → never (" + mtbW + ")");
            Gone(warden);
            float mtbBack = ContainmentUtility.InitiateEscapeMtbDays(fb1);
            t.Check(Mathf.Abs(mtbBack - mtbVan) < 0.01f, "Warden gone: the vanilla MTB is back (" + mtbBack.ToString("0.0") + ")");

            // 50. tier change of an occupied platform --------------------------------------------------------------------------------
            var fb2 = Entity("Fingerspike") ?? Entity("Toughspike");
            Hold(pl1, fb2);
            string change = "JBF.Tier.Change".Translate().ToString();
            bool tierGizmo = pl1.GetGizmos().OfType<Command>().Any(c => c.Label == change);
            bool emptyHas = pl2.GetGizmos().OfType<Command>().Any(c => c.Label == change);
            t.Check(emptyHas && !tierGizmo, "an empty Devil's platform offers \"" + change + "\" (" + emptyHas + "), an occupied one does not (" + tierGizmo + ")");
            t.Check(pl1.Spawned && pl1.HeldPawn == fb2, "the entity stays held");

            // 51. bioferrite harvester ------------------------------------------------------------------------------------------------
            var bio = Keep(Put(map, A("BioferriteHarvester", 1), r.Min + new IntVec3(2, 0, 8)));
            var bc = bio.TryGetComp<CompDevilsBioferrite>();
            float vanillaRate = AnomalyModule.OccupiedPlatforms(map).Sum(p => CompProducesBioferrite.BioferritePerDay(p.HeldPawn));
            yield return 260;
            float perDay = bc.PerDay(map);
            t.Check(vanillaRate > 0f && Mathf.Abs(perDay - vanillaRate * 3f) < 0.01f, "Bioferrite Harvester Mk. I with 2 held fleshbeasts: " + perDay.ToString("0.##") + "/day = 3 x " + vanillaRate.ToString("0.##"));
            AreaKit.SetField(bc, "stored", 0.999f);
            int ferr0 = map.listerThings.ThingsOfDef(ThingDefOf.Bioferrite).Sum(x => x.stackCount);
            yield return 260;
            int ferr1 = map.listerThings.ThingsOfDef(ThingDefOf.Bioferrite).Sum(x => x.stackCount);
            t.Check(ferr1 > ferr0, "bioferrite is dropped beside it (" + ferr0 + " → " + ferr1 + ")");
            foreach (var x in map.listerThings.ThingsOfDef(ThingDefOf.Bioferrite).Where(x => x.Position.InHorDistOf(bio.Position, 5f)).ToList()) x.Destroy();

            // 52. electroharvester --------------------------------------------------------------------------------------------------
            var el = Keep(Put(map, A("Electroharvester", 1), r.Min + new IntVec3(6, 0, 8)));
            var pp = el.TryGetComp<CompPowerPlantDevilsElectro>();
            float body = AnomalyModule.OccupiedPlatforms(map).Sum(p => p.HeldPawn.BodySize);
            var desired = AccessTools.PropertyGetter(typeof(CompPowerPlantDevilsElectro), "DesiredPowerOutput");
            float w1 = (float)desired.Invoke(pp, null);
            t.Check(Mathf.Abs(w1 - body * 200f * 3f) < 1f, "Electroharvester Mk. I: " + w1 + " W for body size " + body + " (200 x 3 per body size)");
            float hp0 = fb1.health.summaryHealth.SummaryHealthPercent;
            g.Set("dndm.anomalyElectroWattsPerBodySize", 400f); Apply();
            yield return 260;
            float w1b = (float)desired.Invoke(pp, null);
            t.Check(Mathf.Abs(w1b - body * 400f * 3f) < 1f, "setting change applies within 250 ticks (" + w1b + " W at 400 W/body size)");
            g.Set("dndm.anomalyElectroWattsPerBodySize", 200f); Apply();
            var el3 = KitTiers.Swap(el, KitTiers.SiblingAt(el.def, 3)); made.Remove(el); Keep(el3);
            yield return 260;
            float w3 = (float)desired.Invoke(el3.TryGetComp<CompPowerPlantDevilsElectro>(), null);
            t.Check(Mathf.Abs(w3 - body * 200f * 100f) < 1f, "Mk. III: " + w3 + " W (x100)");
            t.Check(fb1.health.summaryHealth.SummaryHealthPercent >= hp0 - 0.001f, "no damage to the entity");

            // 53. research lectern -----------------------------------------------------------------------------------------------------
            var lec2 = Keep(Put(map, A("ResearchLectern", 2), r.Min + new IntVec3(10, 0, 8)));
            t.Check(Mathf.Abs(AnomalyModule.LecternFactor(map) - 10f) < 0.01f, "Research Lectern Mk. II: knowledge x" + AnomalyModule.LecternFactor(map));
            var lec1 = Keep(Put(map, A("ResearchLectern", 1), r.Min + new IntVec3(12, 0, 8)));
            t.Check(Mathf.Abs(AnomalyModule.LecternFactor(map) - 10f) < 0.01f, "Mk. I next to it does not stack (x" + AnomalyModule.LecternFactor(map) + ")");
            t.Check(Patched(typeof(StudyManager), "StudyAnomaly"), "StudyManager.StudyAnomaly is patched");
            var pre = AccessTools.Method(typeof(Patch_DNDMLecternKnowledge), "Prefix");
            var args = new object[] { fb1, 2f };
            pre.Invoke(null, args);
            t.Check(Mathf.Abs((float)args[1] - 20f) < 0.01f, "a study worth 2 knowledge gives " + args[1]);
            Gone(lec1); Gone(lec2);

            // 55. ritual focus ----------------------------------------------------------------------------------------------------------
            var spot = Keep(Put(map, ThingDefOf.PsychicRitualSpot, r.Min + new IntVec3(16, 0, 9)));
            var rdef = DefDatabase<PsychicRitualDef>.AllDefsListForReading.OfType<PsychicRitualDef_InvocationCircle>().FirstOrDefault(d => d.GetType() != typeof(PsychicRitualDef_SummonFleshbeasts));
            float Power()
            {
                try { var asg = new PsychicRitualRoleAssignments(rdef.Roles, new TargetInfo(spot)); rdef.CalculateMaxPower(asg, null, out float pw); return pw; }
                catch (Exception e) { t.Note("CalculateMaxPower threw: " + e.Message); return float.NaN; }
            }
            float pw0 = Power();
            var focus = Keep(Put(map, A("RitualFocus", 3), spot.Position + new IntVec3(3, 0, 0)));
            yield return 10;
            float pw3 = Power();
            t.Check(pw3 >= 0.999f, rdef?.defName + ": ritual power without focus " + pw0.ToStringPercent() + ", with Mk. III " + pw3.ToStringPercent() + " (final quality = this value at the end, InvokeHorax toil)");
            int playerTypes = DefDatabase<PsychicRitualDef>.AllDefsListForReading.Count(d => d is PsychicRitualDef_InvocationCircle && !(d is PsychicRitualDef_SummonFleshbeasts) && d.defName.IndexOf("Cultist", StringComparison.OrdinalIgnoreCase) < 0);
            t.Note("player psychic rituals that inherit the facility offset (InvocationCircle): " + playerTypes);
            var mgr = Current.Game.GetComponent<GameComponent_PsychicRitualManager>();
            mgr.RegisterCooldown(rdef);
            bool cd0 = mgr.GetAvailableTick(rdef) > Find.TickManager.TicksGame;
            yield return 260;
            bool cd1 = mgr.GetAvailableTick(rdef) > Find.TickManager.TicksGame;
            t.Check(cd0 && !cd1, "cooldown cleared within 250 ticks (" + cd0 + " → " + cd1 + ")");
            g.Set("dndm.anomalyNoRitualCooldown", false); Apply();
            mgr.RegisterCooldown(rdef);
            yield return 260;
            t.Check(mgr.GetAvailableTick(rdef) > Find.TickManager.TicksGame, "noRitualCooldown off: vanilla cooldown stays");
            g.Set("dndm.anomalyNoRitualCooldown", true); Apply();
            mgr.ClearCooldown(rdef);

            // 56. ghoul trough ------------------------------------------------------------------------------------------------------------
            var trough = Keep(Put(map, A("GhoulTrough"), r.Min + new IntVec3(2, 0, 11)));
            var ghoul = Keep(Colonist(map, trough.Position)) as Pawn;
            MutantUtility.SetPawnAsMutantInstantly(ghoul, MutantDefOf.Ghoul);
            ghoul.needs.AddOrRemoveNeedsAsAppropriate();
            if (ghoul.needs.food != null) ghoul.needs.food.CurLevel = 0.05f;
            yield return 260;
            t.Check(ghoul.IsGhoul && ghoul.needs.food != null && ghoul.needs.food.CurLevelPercentage >= 0.97f, "Ghoul Trough: ghoul food full with no meat (" + ghoul.needs.food?.CurLevelPercentage.ToStringPercent() + ")");

            // switch-off rule (warden family) ----------------------------------------------------------------------------------------------
            var warden2 = Keep(Put(map, AnomalyModule.WardenDef, r.Min + new IntVec3(18, 0, 2)));
            g.Set("dndm.anomalyOnWarden", false); Apply();
            t.Check(ContainmentUtility.InitiateEscapeMtbDays(fb1) < 0f, "Warden family off: the standing Warden keeps holding");
            g.Set("dndm.offStopsStanding", true); Apply();
            t.Check(ContainmentUtility.InitiateEscapeMtbDays(fb1) > 0f, "with \"switched-off areas also stop\": vanilla escape rules again");
            g.Set("dndm.offStopsStanding", false); g.Set("dndm.anomalyOnWarden", true); Apply();
            Gone(warden2);

            // 57. creator presets -------------------------------------------------------------------------------------------------------
            var tabs = DefDatabase<CreatorPresetDef>.AllDefsListForReading.Select(d => d.tab).Distinct().ToList();
            t.Check(tabs.Contains("Anomaly") && (!ModsConfig.OdysseyActive || tabs.Contains("Odyssey")), "Creator tabs Odyssey and Anomaly present (with their DLC)");
            var spare = DefDatabase<CreatorPresetDef>.AllDefsListForReading.FirstOrDefault(d => d.tab == "Odyssey" && d.items.Any(i => i.thing == "GravEngine"));
            var lines = spare?.Resolve(null, 1, false, false, map);
            t.Check(spare == null && !ModsConfig.OdysseyActive || lines != null && lines.Any(l => l.def == ThingDefOf.GravEngine), "\"" + spare?.LabelCap.ToString() + "\" resolves to a grav engine (" + string.Join(", ", lines?.Select(l => l.def.defName + "x" + l.target) ?? new string[0]) + ")");
            var kit = DefDatabase<CreatorPresetDef>.AllDefsListForReading.FirstOrDefault(d => d.tab == "Anomaly" && d.defName.ToLower().Contains("contain"));
            var kl = kit?.Resolve(null, 1, false, false, map);
            t.Check(kl != null && kl.Count > 0 && kl.All(l => l.def != null), "\"" + kit?.LabelCap.ToString() + "\": " + string.Join(", ", kl?.Select(l => l.def.defName + "x" + l.target) ?? new string[0]));

            // 54. monolith dial (last: advancing changes the game) ------------------------------------------------------------------------
            var mono = Find.Anomaly.monolith;
            var dial = Keep(Put(map, A("MonolithDial"), r.Min + new IntVec3(6, 0, 11)));
            var dc = dial.TryGetComp<CompDevilsMonolithDial>();
            if (mono == null || !mono.Spawned || mono.Map != map) { t.Note("no void monolith on this map: dial checks skipped (Advance disabled: " + (Gizmo(dial, "DNDM_Anomaly_DialAdvance".Translate())?.Disabled) + ")"); yield break; }
            var hold = dial.GetGizmos().OfType<Command_Toggle>().FirstOrDefault();
            hold?.toggleAction();
            var box = Find.WindowStack.Windows.OfType<Dialog_MessageBox>().LastOrDefault();
            t.Check(box != null, "Hold asks for confirmation");
            box?.buttonAAction?.Invoke(); box?.Close(false);
            t.Check(dc.hold, "Hold is on");
            var autoRef = AccessTools.Field(typeof(Building_VoidMonolith), "autoActivateTick");
            autoRef.SetValue(mono, Find.TickManager.TicksGame + 100000);
            yield return 260;
            t.Check((int)autoRef.GetValue(mono) < 0, "Hold clears the monolith's auto-activation (" + autoRef.GetValue(mono) + ")");
            int savedTick = dc.heldAutoTick;
            hold?.toggleAction();
            int back = (int)autoRef.GetValue(mono);
            t.Check(!dc.hold && savedTick > 0 && back == Mathf.Max(savedTick, Find.TickManager.TicksGame + GenDate.TicksPerDay), "letting go gives the quest's countdown back (" + savedTick + " → " + back + ")");
            autoRef.SetValue(mono, -99999);
            var adv = Gizmo(dial, "DNDM_Anomaly_DialAdvance".Translate()) as Command_Action;
            int lvl0 = Find.Anomaly.Level;
            if (Find.Anomaly.NextLevelDef == null) t.Check(adv?.Disabled == true, "no next level: Advance disabled (" + adv?.disabledReason + ")");
            else
            {
                adv?.action();
                var box2 = Find.WindowStack.Windows.OfType<Dialog_MessageBox>().LastOrDefault();
                t.Check(box2 != null, "Advance asks for confirmation");
                box2?.buttonAAction?.Invoke(); box2?.Close(false);
                yield return 60;
                var w = new Wait();
                foreach (var y in w.Until(() => Find.Anomaly.Level > lvl0, 3000)) yield return y;
                t.Check(w.Ok, "Advance raises the monolith level (" + lvl0 + " → " + Find.Anomaly.Level + ", " + w.Ticks + " ticks)");
            }
        }
    }
}
#endif
