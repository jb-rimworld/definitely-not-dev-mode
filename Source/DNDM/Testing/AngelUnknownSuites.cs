#if JB_TESTS
// dndm.angelunknown: area AngelUnknown (Anomaly, Angel's side): Containment Breach (strength, escape MTB) and Void Lure (direct and scheduled call).
//   JBFramework/tools/jbmod DefinitelyNotDevMode test dndm.angelunknown <label>
using System;
using System.Collections.Generic;
using System.Linq;
using JBFramework;
using JBFramework.Testing;
using RimWorld;
using UnityEngine;
using Verse;
using static DNDM.Testing.DNDMTestKit;
using static DNDM.Testing.AreaKit;

namespace DNDM.Testing
{
    sealed class AngelUnknownSuite : KitTestSuite
    {
        public override string Name => "dndm.angelunknown";
        public override int MaxTicks => 6000;

        readonly List<Thing> made = new List<Thing>();
        Thing Keep(Thing x) { if (x != null) made.Add(x); return x; }
        static ThingDef U(string fam, int tier) => T("DNDM_AngelUnknown_" + fam + "_Mk" + KitTiers.Roman(tier));

        static Pawn Entity(string kind)
        {
            var k = DefDatabase<PawnKindDef>.GetNamedSilentFail(kind);
            return k == null ? null : PawnGenerator.GeneratePawn(new PawnGenerationRequest(k, Faction.OfEntities, forceGenerateNewPawn: true));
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
            if (!ModsConfig.AnomalyActive) { t.Check(AngelUnknownModule.Instance == null || !AngelUnknownModule.Instance.Available, "without Anomaly the area is absent"); yield break; }
            var g = new SettingsGuard();
            var pawnsBefore = new HashSet<int>(t.Map.mapPawns.AllPawns.Select(p => p.thingIDNumber));
            try { foreach (var y in Body(t, g)) yield return y; }
            finally
            {
                g.Restore();
                foreach (var x in Enumerable.Reverse(made)) Gone(x);
                made.Clear();
                // whatever the lure called (shamblers, cultists) leaves with the test
                foreach (var p in t.Map.mapPawns.AllPawns.ToList())
                    if (!pawnsBefore.Contains(p.thingIDNumber) && !p.Destroyed && (p.HostileTo(Faction.OfPlayer) || p.Faction == null || p.Faction == Faction.OfEntities)) Gone(p);
                AngelDlcbTiers.Clear();
            }
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            var m = AngelUnknownModule.Instance;
            var map = t.Map;
            t.Check(m != null && m.Available, "AngelUnknown module registered with Anomaly");
            if (m == null) yield break;
            foreach (var f in AngelUnknownModule.Families)
                for (int tier = 1; tier <= 3; tier++)
                {
                    var d = U(f, tier);
                    t.Check(d != null && d.designationCategory?.defName == "DNDM_Angels" && d.tradeability == Tradeability.None && d.GetModExtension<DNDMDefExtension>()?.tier == tier,
                        f + " Mk. " + tier + ": in the Angel's tab, never traded, tier " + tier);
                }
            if (!Field(map, 16, 10, out var r)) { t.Check(false, "a free 16x10 field"); yield break; }
            Clear(map, r);

            // ---------------- Containment Breach --------------------------------------------------------------------------------------
            var plat = Keep(Put(map, T("DNDM_Anomaly_HoldingPlatform_MkI") ?? ThingDef.Named("HoldingPlatform"), r.Min + new IntVec3(2, 0, 2))) as Building_HoldingPlatform;   // +50 strength, so the factor shows
            var ent = Entity("Fingerspike") ?? Entity("Toughspike");
            t.Check(Hold(plat, ent), "an entity (" + ent?.def.label + ") on " + plat?.def.defName);
            AngelDlcbTiers.Clear();
            float s0 = plat.GetStatValue(StatDefOf.ContainmentStrength);
            float mtb0 = ContainmentUtility.InitiateEscapeMtbDays(ent);
            var b2 = Keep(Put(map, U("Breach", 2), r.Min + new IntVec3(8, 0, 2)));
            AngelDlcbTiers.Clear();
            float s2 = plat.GetStatValue(StatDefOf.ContainmentStrength);
            t.Check(s0 > 1f && Mathf.Abs(s2 - s0 * 0.5f) < 0.05f + Mathf.Abs(s0) * 0.001f, "Breach Mk. II: containment strength " + s0.ToString("0.0") + " → " + s2.ToString("0.0") + " (x0.5)");
            var cb = b2.TryGetComp<CompDNDMAngelBreach>();
            t.Check(cb != null && !cb.CompInspectStringExtra().NullOrEmpty(), "inspect: " + cb?.CompInspectStringExtra());
            g.Set("dndm.angelunknownBreachStrength2", 1f); Apply();
            var sb = new System.Text.StringBuilder();
            float mtb2 = ContainmentUtility.InitiateEscapeMtbDays(ent, sb);
            t.Check(mtb0 > 0f && Mathf.Abs(mtb2 * 4f - mtb0) < 0.01f * mtb0, "with full strength: escape MTB " + mtb0.ToString("0.00") + " → " + mtb2.ToString("0.00") + " days (4 times as often)");
            t.Check(sb.ToString().Contains("DNDM_AngelUnknown_BreachLabel".Translate().ToString()), "the escape explanation names the breach");
            g.Set("dndm.angelunknownBreachStrength2", 0.5f); Apply();
            float mtbBoth = ContainmentUtility.InitiateEscapeMtbDays(ent);
            t.Check(mtbBoth <= mtb2 + 0.0001f, "with the weaker strength too, escapes come at least as often (" + mtbBoth.ToString("0.00") + " days)");
            var b3 = Keep(Put(map, U("Breach", 3), r.Min + new IntVec3(10, 0, 2)));
            AngelDlcbTiers.Clear();
            float s3 = plat.GetStatValue(StatDefOf.ContainmentStrength);
            t.Check(Mathf.Abs(s3 - s0 * 0.25f) < 0.05f + Mathf.Abs(s0) * 0.001f, "Mk. III beside it: the strongest counts (" + s3.ToString("0.0") + ", x0.25)");
            // the off switch: the flick alone refreshes the cached tier (no Clear here)
            t.Check(Flick(b3, false), "the breach has an off switch");
            yield return 20;
            float sF3 = plat.GetStatValue(StatDefOf.ContainmentStrength);
            Flick(b2, false);
            yield return 20;
            float sF0 = plat.GetStatValue(StatDefOf.ContainmentStrength), mtbF0 = ContainmentUtility.InitiateEscapeMtbDays(ent);
            t.Check(Mathf.Abs(sF3 - s0 * 0.5f) < 0.05f + Mathf.Abs(s0) * 0.001f && Mathf.Abs(sF0 - s0) < 0.01f && Mathf.Abs(mtbF0 - mtb0) < 0.001f * mtb0,
                "Mk. III switched off: Mk. II counts (" + sF3.ToString("0.0") + "); both off: strength " + sF0.ToString("0.0") + " and MTB " + mtbF0.ToString("0.00") + " back");
            Flick(b2, true); Flick(b3, true);
            yield return 20;
            t.Check(Mathf.Abs(plat.GetStatValue(StatDefOf.ContainmentStrength) - s0 * 0.25f) < 0.05f + Mathf.Abs(s0) * 0.001f, "both on again: Mk. III counts again");
            Gone(b2); Gone(b3);
            AngelDlcbTiers.Clear();
            float sBack = plat.GetStatValue(StatDefOf.ContainmentStrength), mtbBack = ContainmentUtility.InitiateEscapeMtbDays(ent);
            t.Check(Mathf.Abs(sBack - s0) < 0.01f && Mathf.Abs(mtbBack - mtb0) < 0.001f * mtb0, "breaches gone: strength " + sBack.ToString("0.0") + ", MTB " + mtbBack.ToString("0.00") + " back");
            Gone(ent); Gone(plat);

            // a vanilla platform (no strength of its own) in a walled, roofed room: the walls, the light and the roof are what the breach
            // scales too (review 2.1 thought a stat part would only see the base value; parts run in FinalizeValue, after the room's sum)
            var vdef = ThingDef.Named("HoldingPlatform");
            var inner = CellRect.CenteredOn(r.Min + new IntVec3(4, 0, 6), 3, 3);
            Clear(map, inner.ExpandedBy(1));
            BuildRoom(map, inner, made);
            var vplat = Keep(Put(map, vdef, inner.CenterCell)) as Building_HoldingPlatform;
            map.regionAndRoomUpdater.TryRebuildDirtyRegionsAndRooms();
            yield return 20;   // the stat is cached for 15 ticks
            AngelDlcbTiers.Clear();
            float v0 = vplat.GetStatValue(StatDefOf.ContainmentStrength);
            float vBase = vdef.statBases?.GetStatValueFromList(StatDefOf.ContainmentStrength, 0f) ?? 0f;
            var vb = Keep(Put(map, U("Breach", 3), r.Min + new IntVec3(12, 0, 6)));
            AngelDlcbTiers.Clear();
            yield return 20;
            float v3 = vplat.GetStatValue(StatDefOf.ContainmentStrength);
            t.Check(v0 > vBase + 5f && Mathf.Abs(v3 - v0 * 0.25f) < 0.05f + v0 * 0.002f,
                "Breach Mk. III on a vanilla platform in a walled room: " + v0.ToString("0.0") + " (own base " + vBase.ToString("0") + ", the rest from walls, light and roof) → " + v3.ToString("0.0") + " (x0.25 of all of it)");
            Gone(vb);
            AngelDlcbTiers.Clear();
            yield return 20;
            t.Check(Mathf.Abs(vplat.GetStatValue(StatDefOf.ContainmentStrength) - v0) < 0.05f, "breach gone: the room's strength is back (" + vplat.GetStatValue(StatDefOf.ContainmentStrength).ToString("0.0") + ")");
            Gone(vplat);
            foreach (var x in made.Where(x => x.def == ThingDefOf.Wall).ToList()) { Gone(x); made.Remove(x); }
            foreach (var c in inner.ExpandedBy(1)) map.roofGrid.SetRoof(c, null);

            // ---------------- Void Lure -----------------------------------------------------------------------------------------------
            var pool = AngelUnknownLure.Pool;
            t.Check(pool.Count >= 8 && pool.Any(x => x.defName == "ShamblerSwarm") && pool.All(x => x.IsAnomalyIncident), "lure pool: " + pool.Count + " Anomaly threats (" + string.Join(", ", pool.Take(6).Select(x => x.defName)) + " ...)");
            t.Note("monolith level " + Find.Anomaly.Level + " (threat tier " + Find.Anomaly.LevelDef.anomalyThreatTier + ")");
            int hostile0 = map.mapPawns.AllPawnsSpawned.Count(x => x.HostileTo(Faction.OfPlayer));
            int letters0 = Find.LetterStack.LettersListForReading.Count;
            var fired = AngelUnknownLure.Fire(map);
            if (fired == null)
            {
                t.Note("nothing could answer at this monolith level; trying with \"ignore the monolith level\"");
                g.Set("dndm.angelunknownLureIgnoreMonolith", true); Apply();
                fired = AngelUnknownLure.Fire(map);
            }
            yield return 60;
            int hostile1 = map.mapPawns.AllPawnsSpawned.Count(x => x.HostileTo(Faction.OfPlayer));
            int letters1 = Find.LetterStack.LettersListForReading.Count;
            t.Check(fired != null && fired.IsAnomalyIncident && (hostile1 > hostile0 || letters1 > letters0 || map.gameConditionManager.ActiveConditions.Count > 0),
                "a direct call: " + fired?.defName + " fired (hostiles " + hostile0 + " → " + hostile1 + ", letters " + letters0 + " → " + letters1 + ")");
            // the scheduled call: Mk. I every 0.01 days (600 ticks) for the test
            g.Set("dndm.angelunknownLureDays1", 0.01f); Apply();
            var lure = Keep(Put(map, U("VoidLure", 1), r.Min + new IntVec3(4, 0, 6)));
            var lc = lure.TryGetComp<CompDNDMAngelVoidLure>();
            t.Check(lc != null && lc.CompInspectStringExtra().Contains("0"), "inspect: " + lc?.CompInspectStringExtra());
            int calls0 = AngelUnknownLure.Calls;
            var w = new Wait();
            foreach (var y in w.Until(() => AngelUnknownLure.Calls > calls0, 1500)) yield return y;
            t.Check(w.Ok, "the lure called by itself within " + w.Ticks + " ticks (" + AngelUnknownLure.LastFired?.defName + ")");
            // the off switch: no call while off, calls again when on
            t.Check(Flick(lure, false), "the lure has an off switch");
            int callsOff = AngelUnknownLure.Calls;
            yield return 1300;
            t.Check(AngelUnknownLure.Calls == callsOff, "switched off: no call in 1,300 ticks (" + callsOff + " → " + AngelUnknownLure.Calls + ")");
            Flick(lure, true);
            // (no further real call here: with "ignore the monolith level" a call can pick a horror vanilla cannot place yet)
            t.Check(AngelDlcbComp.Works(lure) && AngelDlcbComp.IsLeader(lure, AngelDlcbTiers.Defs("AngelUnknown", "VoidLure")),
                "switched on again: it works and leads the map's lures again");
            // a second lure of a lower tier is not the leader
            var lure2 = Keep(Put(map, U("VoidLure", 1), r.Min + new IntVec3(6, 0, 6)));
            t.Check(AngelDlcbComp.IsLeader(lure, AngelDlcbTiers.Defs("AngelUnknown", "VoidLure")) && !AngelDlcbComp.IsLeader(lure2, AngelDlcbTiers.Defs("AngelUnknown", "VoidLure")),
                "two lures: only the older one calls");
            Gone(lure); Gone(lure2);
            int calls1 = AngelUnknownLure.Calls;
            yield return 1300;
            t.Check(AngelUnknownLure.Calls == calls1, "lures gone: no more calls (" + calls1 + " → " + AngelUnknownLure.Calls + ")");
        }
    }
}
#endif
