#if JB_TESTS
// In-game suites of the Angel's areas for other mods (2.1, W7). Every suite is explicit: it needs its mod as an extra of the run
// (lowercase packageIds!), e.g.
//   jbmod <worktree> test dndm.angeldbh,dndm.angelvpe,dndm.angelce <label> dubwise.dubsbadhygiene oskarpotocki.vanillafactionsexpanded.core
//         vanillaexpanded.vpsycastse brrainz.harmony ceteam.combatextended
// (VPE needs VFE Core in the run, else the game hangs while it starts the new game; CE's packageId is ceteam.combatextended.)
// Combat Extended has no 1.7 build yet (it loads on 1.7 without content): its suite uses a stand-in stat and stand-in ammunition for what
// only CE itself can provide, and says so in the check texts.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using JBFramework.Testing;
using RimWorld;
using UnityEngine;
using Verse;
using static DNDM.Testing.DNDMTestKit;
using static DNDM.Testing.AreaKit;

namespace DNDM.Testing
{
    internal static class AngelKit
    {
        /// <summary>The Angel's tab entry that places <paramref name="def"/> (a family dropdown or a single build designator).</summary>
        public static Designator Entry(BuildableDef def)
        {
            var tab = DNDMArchitect.Angels;
            if (tab == null) return null;
            foreach (var d in tab.AllResolvedDesignators)
            {
                if (d is Designator_Place p && p.PlacingDef == def) return d;
                if (d is Designator_Dropdown dd && dd.Elements.Any(e => (e as Designator_Place)?.PlacingDef == def)) return d;
            }
            return null;
        }

        public static bool Near(float a, float b, float tol = 0.02f) => Mathf.Abs(a - b) <= Mathf.Max(0.0005f, Mathf.Abs(b) * tol);

        /// <summary>Checks of a tiered Angel's family: the three defs exist, sit in the Angel's tab, are cheap, not tradeable, minifiable, carry the extension; switching the area off hides the entry.</summary>
        public static void Family(TestContext t, SettingsGuard g, string section, string area, string family)
        {
            var defs = DNDMAngel.Tiers(area, family);
            for (int i = 0; i < 3; i++)
            {
                var d = defs[i];
                t.Check(d != null, area + " " + family + " Mk. " + (i + 1) + " exists");
                if (d == null) continue;
                var ext = d.GetModExtension<DNDMDefExtension>();
                t.Check(ext != null && ext.category == area && ext.tier == i + 1, d.defName + ": extension category " + area + ", tier " + (i + 1));
                t.Check(d.designationCategory == DNDMArchitect.Angels, d.defName + ": in the Angel's tab");
                t.Check(d.tradeability == Tradeability.None && (d.tradeTags == null || d.tradeTags.Count == 0), d.defName + ": not tradeable");
                t.Check(d.costList != null && d.costList.Count > 0 && d.costList.All(c => c.thingDef == ThingDefOf.Steel) && d.GetStatValueAbstract(StatDefOf.WorkToBuild) is float w && w >= 100f && w <= 400f, d.defName + ": cheap (steel, work 100-400)");
                t.Check(d.label.StartsWith("Angel's ") && d.label.EndsWith("Mk. " + new[] { "I", "II", "III" }[i]), d.defName + ": label \"" + d.label + "\"");
                var e = Entry(d);
                t.Check(e != null && e.Visible, d.defName + ": an entry in the Angel's tab");
            }
            var grp = defs[0]?.designatorDropdown;
            t.Check(grp != null && grp.defName == "DNDM_Group_" + area + "_" + family && !grp.label.NullOrEmpty() && !grp.description.NullOrEmpty(), "dropdown group DNDM_Group_" + area + "_" + family + " with label and description");
            g.Section(section, false); DNDMTestKit.Apply();
            t.Check(defs.Where(d => d != null).All(d => Entry(d) != null && !Entry(d).Visible), section + " off: the entries are hidden");
            g.Section(section, true); DNDMTestKit.Apply();
            t.Check(defs.Where(d => d != null).All(d => Entry(d) != null && Entry(d).Visible), section + " on again: the entries are back");
        }
    }

    // ------------------------------------------------------------------------------------------------ Dubs Bad Hygiene
    sealed class AngelDbhSuite : OtherModSuite
    {
        public override string Name => "dndm.angeldbh";
        public override int MaxTicks => 14000;

        protected override IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            if (OtherKit.Absent(t, AngelDBHModule.Instance, "Dubs Bad Hygiene")) yield break;
            var map = t.Map;
            AngelKit.Family(t, g, "angeldbh", "AngelDBH", "LeakyPipe");
            if (!Field(map, 26, 16, out var r)) { t.Check(false, "a free field"); yield break; }
            Clear(map, r); Calm(t, map);
            var bladder = DefDatabase<StatDef>.GetNamedSilentFail("BladderRateMultiplier");
            var hygiene = DefDatabase<StatDef>.GetNamedSilentFail("HygieneRateMultiplier");
            t.Check(bladder != null && hygiene != null, "DBH's stats BladderRateMultiplier and HygieneRateMultiplier exist");
            if (bladder == null || hygiene == null) yield break;
            var col = Keep(Colonist(map, r.Min + new IntVec3(4, 0, 4)));
            col.jobs.StopAll(); if (col.drafter != null) col.drafter.Drafted = true;
            float V(Pawn p, StatDef s) => p.GetStatValue(s, true, -1);
            float b0 = V(col, bladder), h0 = V(col, hygiene);
            t.Check(b0 > 0f && h0 > 0f, "baseline without a pipe: bladder " + b0.ToString("0.##") + ", hygiene " + h0.ToString("0.##"));

            // the real effect on the need over time, before and with a Mk. I pipe (1500 ticks = 10 need intervals each)
            var bn = DefDatabase<NeedDef>.GetNamedSilentFail("Bladder") is NeedDef bd ? col.needs.TryGetNeed(bd) : null;
            float dropA = 0f, dropB = 0f;
            if (bn != null)
            {
                bn.CurLevelPercentage = 1f;
                yield return 1500;
                dropA = 1f - bn.CurLevelPercentage;
            }
            else t.Note("colonists have no bladder need in this run (DBH option?): need drop not measured, the stat rule is checked instead");
            var pipe1 = Keep(Put(map, T("DNDM_AngelDBH_LeakyPipe_MkI"), r.Min + new IntVec3(18, 0, 10)));
            t.Check(AngelKit.Near(V(col, bladder), b0 * 1.5f) && AngelKit.Near(V(col, hygiene), h0 * 1.5f), "Mk. I: bladder and hygiene rate x1.5 at once (" + V(col, bladder).ToString("0.##") + " / " + V(col, hygiene).ToString("0.##") + ")");
            if (bn != null)
            {
                bn.CurLevelPercentage = 1f;
                yield return 1500;
                dropB = 1f - bn.CurLevelPercentage;
                t.Check(dropA > 0.005f && dropB / dropA > 1.3f && dropB / dropA < 1.75f, "the bladder really falls about 1.5 times as fast (drop " + dropA.ToString("0.0000") + " -> " + dropB.ToString("0.0000") + ", x" + (dropB / Mathf.Max(dropA, 1e-6f)).ToString("0.##") + ")");
            }

            // strongest wins, removing it lowers again
            var pipe3 = Keep(Put(map, T("DNDM_AngelDBH_LeakyPipe_MkIII"), r.Min + new IntVec3(20, 0, 10)));
            var pipe2 = Keep(Put(map, T("DNDM_AngelDBH_LeakyPipe_MkII"), r.Min + new IntVec3(22, 0, 10)));
            t.Check(AngelKit.Near(V(col, bladder), b0 * 4f), "Mk. III next to Mk. I and II: x4, they never add up (" + V(col, bladder).ToString("0.##") + ")");
            Gone(pipe3);
            t.Check(AngelKit.Near(V(col, bladder), b0 * 2.5f), "Mk. III gone: Mk. II counts, x2.5");
            Gone(pipe2);
            t.Check(AngelKit.Near(V(col, bladder), b0 * 1.5f), "Mk. II gone: Mk. I, x1.5");
            t.Check(!string.IsNullOrEmpty(pipe1.GetInspectString()) && pipe1.GetInspectString().Contains("1.5"), "inspect pane says what it does: " + pipe1.GetInspectString().Replace("\n", " / "));

            // who it does not reach
            var hostile = ConsoleKit.Hostile();
            var raider = hostile != null ? Keep(ConsoleKit.Member(map, hostile, r.Min + new IntVec3(10, 0, 12))) : null;
            if (raider != null) t.Check(V(raider, bladder) < b0 * 1.4f, "a hostile pawn is not touched (" + V(raider, bladder).ToString("0.##") + ")");
            var friend = ConsoleKit.Friendly();
            var vis = friend != null ? Keep(ConsoleKit.Member(map, friend, r.Min + new IntVec3(12, 0, 12))) : null;
            if (vis != null) t.Check(V(vis, bladder) < b0 * 1.4f, "a visitor is not touched (" + V(vis, bladder).ToString("0.##") + ")");

            // settings: factor and the two switches
            g.Set("dndm.angeldbhLeakFactor1", 2f); Apply();
            t.Check(AngelKit.Near(V(col, bladder), b0 * 2f) && AngelKit.Near(V(col, hygiene), h0 * 2f), "setting Mk. I factor 2: x2 on both");
            g.Set("dndm.angeldbhLeakBladder", false); Apply();
            t.Check(AngelKit.Near(V(col, bladder), b0) && AngelKit.Near(V(col, hygiene), h0 * 2f), "bladder switch off: only hygiene is faster");
            g.Set("dndm.angeldbhLeakBladder", true); g.Set("dndm.angeldbhLeakHygiene", false); Apply();
            t.Check(AngelKit.Near(V(col, bladder), b0 * 2f) && AngelKit.Near(V(col, hygiene), h0), "hygiene switch off: only the bladder is faster");
            g.Set("dndm.angeldbhLeakHygiene", true); g.Set("dndm.angeldbhLeakFactor1", 1.5f); Apply();

            // its own switch, then the area switch (with "also stop what stands")
            var fl = pipe1.TryGetComp<CompFlickable>();
            t.Check(fl != null, "the pipe has an on/off switch");
            if (fl != null) fl.SwitchIsOn = false;
            yield return 70;
            t.Check(AngelKit.Near(V(col, bladder), b0), "switched off: back to normal within a second (" + V(col, bladder).ToString("0.##") + ")");
            if (fl != null) fl.SwitchIsOn = true;
            yield return 70;
            t.Check(AngelKit.Near(V(col, bladder), b0 * 1.5f), "switched on again: x1.5");
            g.Set("dndm.offStopsStanding", true); g.Section("angeldbh", false); Apply();
            yield return 70;
            t.Check(AngelKit.Near(V(col, bladder), b0), "area off with \"also stop what stands\": the pipe stops (" + V(col, bladder).ToString("0.##") + ")");
            g.Section("angeldbh", true); g.Set("dndm.offStopsStanding", false); Apply();
            Gone(pipe1);
            t.Check(AngelKit.Near(V(col, bladder), b0), "pipe removed: everything back to " + b0.ToString("0.##"));
        }
    }

    // ------------------------------------------------------------------------------------------------ Vanilla Psycasts Expanded
    sealed class AngelVpeSuite : OtherModSuite
    {
        public override string Name => "dndm.angelvpe";
        public override int MaxTicks => 6000;

        protected override IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            if (OtherKit.Absent(t, AngelVPEModule.Instance, "Vanilla Psycasts Expanded")) yield break;
            var map = t.Map;
            t.Check(VPEBridge.Ok, "VPE bridge ready");
            t.Check(AngelVPEModule.XpHooked && AngelVPEModule.HeatHooked, "both hooks are in VPE (experience " + AngelVPEModule.XpHooked + ", heat " + AngelVPEModule.HeatHooked + ")");
            var tHediff = AccessTools.TypeByName("VanillaPsycastsExpanded.Hediff_PsycastAbilities");
            var gain = AccessTools.Method(tHediff, "GainExperience", new[] { typeof(float), typeof(bool) });
            t.Check(AreaKit.Patched(gain), "GainExperience carries our patch");
            var tExt = AccessTools.TypeByName("VanillaPsycastsExpanded.AbilityExtension_Psycast");
            var heatM = AccessTools.Method(tExt, "GetEntropyUsedByPawn", new[] { typeof(Pawn) });
            t.Check(AreaKit.Patched(heatM), "GetEntropyUsedByPawn carries our patch");
            AngelKit.Family(t, g, "angelvpe", "AngelVPE", "Censor");
            if (!Field(map, 24, 14, out var r)) { t.Check(false, "a free field"); yield break; }
            Clear(map, r); Calm(t, map);
            var col = Keep(Colonist(map, r.Min + new IntVec3(4, 0, 4)));
            col.jobs.StopAll(); if (col.drafter != null) col.drafter.Drafted = true;
            col.ChangePsylinkLevel(1, false);
            var h = VPEBridge.Psycasts(col);
            t.Check(h != null, "the colonist is a VPE psycaster (level " + col.GetPsylinkLevel() + ")");
            if (h == null) yield break;
            var fxp = AccessTools.Field(h.GetType(), "experience");
            float Xp() => Convert.ToSingle(fxp.GetValue(h));
            float Gain(float amount) { float a = Xp(); gain.Invoke(h, new object[] { amount, false }); return Xp() - a; }
            // an ability with neural heat
            // VPE's psycasts are VEF abilities (their own AbilityDef class), so look through every ability def type of the game
            Def psycast = null; FieldInfo fHeat = null; object ext = null;
            var fEntropy = AccessTools.Field(tExt, "entropyGain");
            foreach (var tDef in AppDomain.CurrentDomain.GetAssemblies().SelectMany(a => { try { return a.GetTypes(); } catch { return new Type[0]; } })
                         .Where(ty => ty.Name == "AbilityDef" && typeof(Def).IsAssignableFrom(ty)))
            {
                var all = typeof(DefDatabase<>).MakeGenericType(tDef).GetProperty("AllDefsListForReading")?.GetValue(null) as IEnumerable;
                if (all == null) continue;
                foreach (Def d in all)
                {
                    var e = d.modExtensions?.FirstOrDefault(x => x != null && tExt.IsInstanceOfType(x));
                    if (e != null && fEntropy != null && Convert.ToSingle(fEntropy.GetValue(e)) > 0.5f) { psycast = d; fHeat = fEntropy; ext = e; break; }
                }
                if (ext != null) break;
            }
            t.Check(ext != null, "a psycast with neural heat exists (" + psycast?.defName + ")");
            float Heat(Pawn p) => (float)heatM.Invoke(ext, new object[] { p });

            float x0 = Gain(10f), e0 = ext != null ? Heat(col) : 0f;
            t.Check(AngelKit.Near(x0, 10f, 0.01f), "baseline: 10 experience give 10 (" + x0.ToString("0.##") + "), a psycast makes " + e0.ToString("0.##") + " heat");
            var c1 = Keep(Put(map, T("DNDM_AngelVPE_Censor_MkI"), r.Min + new IntVec3(16, 0, 8)));
            float x1 = Gain(10f);
            t.Check(AngelKit.Near(x1, 5f, 0.01f), "Mk. I: experience x0.5 (" + x1.ToString("0.##") + " for 10)");
            if (ext != null) t.Check(AngelKit.Near(Heat(col), e0 * 1.5f), "Mk. I: neural heat x1.5 (" + e0.ToString("0.##") + " -> " + Heat(col).ToString("0.##") + ")");
            var c3 = Keep(Put(map, T("DNDM_AngelVPE_Censor_MkIII"), r.Min + new IntVec3(18, 0, 8)));
            float x3 = Gain(10f);
            t.Check(AngelKit.Near(x3, 1f, 0.01f), "Mk. III beside Mk. I: experience x0.1, the strongest counts (" + x3.ToString("0.##") + " for 10)");
            if (ext != null) t.Check(AngelKit.Near(Heat(col), e0 * 3f), "Mk. III: neural heat x3 (" + Heat(col).ToString("0.##") + ")");
            Gone(c3);
            t.Check(AngelKit.Near(Gain(10f), 5f, 0.01f), "Mk. III gone: back to x0.5");
            // who it does not reach
            var friend = ConsoleKit.Friendly();
            var vis = friend != null ? Keep(ConsoleKit.Member(map, friend, r.Min + new IntVec3(10, 0, 10))) : null;
            if (vis != null && ext != null) t.Check(AngelKit.Near(Heat(vis), e0, 0.01f), "a visitor's psycasts run at normal heat (" + Heat(vis).ToString("0.##") + ")");
            // settings
            g.Set("dndm.angelvpeXpFactor1", 0.2f); g.Set("dndm.angelvpeHeatFactor1", 4f); Apply();
            t.Check(AngelKit.Near(Gain(10f), 2f, 0.01f) && (ext == null || AngelKit.Near(Heat(col), e0 * 4f)), "settings: experience x0.2 and heat x4 take effect");
            g.Set("dndm.angelvpeXpFactor1", 0.5f); g.Set("dndm.angelvpeHeatFactor1", 1.5f); Apply();
            // switch and area
            var fl = c1.TryGetComp<CompFlickable>();
            if (fl != null) fl.SwitchIsOn = false;
            yield return 70;
            t.Check(AngelKit.Near(Gain(10f), 10f, 0.01f) && (ext == null || AngelKit.Near(Heat(col), e0, 0.01f)), "switched off: normal again");
            if (fl != null) fl.SwitchIsOn = true;
            yield return 70;
            t.Check(AngelKit.Near(Gain(10f), 5f, 0.01f), "switched on: x0.5");
            Gone(c1);
            t.Check(AngelKit.Near(Gain(10f), 10f, 0.01f), "censor removed: normal experience");
        }
    }

    // ------------------------------------------------------------------------------------------------ Combat Extended
    sealed class AngelCeSuite : OtherModSuite
    {
        public override string Name => "dndm.angelce";
        public override int MaxTicks => 6000;

        protected override IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            if (OtherKit.Absent(t, AngelCEModule.Instance, "Combat Extended")) yield break;
            var map = t.Map;
            var stand = ThingDefOf.Steel;
            AngelCEModule.IsAmmoTest = d => d == stand;
            DNDMQuartermaster.ResetForTests();
            StatDef fake = null;
            try
            {
                AngelKit.Family(t, g, "angelce", "AngelCE", "Quartermaster");
                if (!Field(map, 24, 14, out var r)) { t.Check(false, "a free field"); yield break; }
                Clear(map, r); Calm(t, map);
                t.Note("Combat Extended has no 1.7 build: ammunition is stood in for by steel, ReloadSpeed by a test stat. CE's own AmmoDef check is " + (AngelCEModule.IsAmmoTest == null ? "live" : "replaced") + ".");
                t.Check(!AngelCEModule.IsAmmo(ThingDefOf.Silver), "a def that is not ammunition is left alone");

                // ---- the audit
                var qm = Keep(Put(map, T("DNDM_AngelCE_Quartermaster_MkII"), r.Min + new IntVec3(16, 0, 8)));
                var a = Keep(Drop(map, ThingDefOf.Steel, 75, r.Min + new IntVec3(4, 0, 4)));
                var a2 = Keep(Drop(map, ThingDefOf.Steel, 75, r.Min + new IntVec3(6, 0, 4)));
                var other = Keep(Drop(map, ThingDefOf.Silver, 100, r.Min + new IntVec3(8, 0, 4)));
                int total0 = map.listerThings.ThingsOfDef(ThingDefOf.Steel).Sum(x => x.stackCount);
                // every stack is rounded at random (the map's own steel too): allow 2 sigma of that rounding
                int stacks0 = map.listerThings.ThingsOfDef(ThingDefOf.Steel).Count;
                int tol = 2 + Mathf.CeilToInt(Mathf.Sqrt(stacks0));
                int gone = DNDMQuartermaster.Audit(map, 0.08f, qm);
                int total1 = map.listerThings.ThingsOfDef(ThingDefOf.Steel).Sum(x => x.stackCount);
                t.Check(gone == total0 - total1 && gone >= (int)(total0 * 0.08f) - tol && gone <= (int)(total0 * 0.08f) + tol && gone > 0, "audit of 8 %: " + total0 + " ammunition in " + stacks0 + " stacks -> " + total1 + " (" + gone + " gone, expected about " + (total0 * 0.08f).ToString("0.#") + " ± " + tol + ")");
                t.Check(other.stackCount == 100, "things that are not ammunition keep every unit");
                var tiny = Keep(Drop(map, ThingDefOf.Steel, 1, r.Min + new IntVec3(10, 0, 4)));
                for (int i = 0; i < 400; i++) { var one = ThingMaker.MakeThing(ThingDefOf.Steel); one.stackCount = 1; GenPlace.TryPlaceThing(one, r.Min + new IntVec3(12, 0, 6), map, ThingPlaceMode.Near); }
                int before = map.listerThings.ThingsOfDef(ThingDefOf.Steel).Sum(x => x.stackCount);
                DNDMQuartermaster.Audit(map, 0.5f, qm);
                int after = map.listerThings.ThingsOfDef(ThingDefOf.Steel).Sum(x => x.stackCount);
                t.Check(before - after > before * 0.4f && before - after < before * 0.6f, "small stacks lose their share on average too: 50 % audit took " + (before - after) + " of " + before);

                // ---- the clock: once per day, at midnight
                DNDMQuartermaster.ResetForTests();
                var pile = Keep(Drop(map, ThingDefOf.Steel, 75, r.Min + new IntVec3(14, 0, 4)));
                t.Check(DNDMQuartermaster.Pulse(map, 5, qm) == -1, "at 05:00 nothing is audited");
                int p1 = DNDMQuartermaster.Pulse(map, 0, qm);
                t.Check(p1 >= 0, "at midnight the audit runs (" + p1 + " taken)");
                t.Check(DNDMQuartermaster.Pulse(map, 0, qm) == -1, "a second pulse in the same night does nothing");
                DNDMQuartermaster.Forget();   // what a load (or another game) does to the per-session table
                t.Check(DNDMQuartermaster.Pulse(map, 0, qm) == -1 && qm.TryGetComp<CompDNDMQuartermaster>()?.auditedDay >= 0,
                    "a load in the same night: the day saved on the quartermaster stops a second audit");
                // settings: Mk. II share
                DNDMQuartermaster.ResetForTests();
                g.Set("dndm.angelceAuditShare2", 0.5f); Apply();
                var big = Keep(Drop(map, ThingDefOf.Steel, 60, r.Min + new IntVec3(2, 0, 10)));
                int b0 = map.listerThings.ThingsOfDef(ThingDefOf.Steel).Sum(x => x.stackCount);
                DNDMQuartermaster.Pulse(map, 0, qm);
                int b1 = map.listerThings.ThingsOfDef(ThingDefOf.Steel).Sum(x => x.stackCount);
                t.Check(b0 - b1 > b0 * 0.4f, "setting Mk. II share 50 %: " + b0 + " -> " + b1);
                g.Set("dndm.angelceAuditShare2", 0.08f); Apply();
                // its switch and the area switch stop the audit
                DNDMQuartermaster.ResetForTests();
                var fl = qm.TryGetComp<CompFlickable>();
                if (fl != null) fl.SwitchIsOn = false;
                AngelModSources.Reset();
                t.Check(DNDMQuartermaster.Pulse(map, 0, qm) == -1, "switched off: no audit");
                if (fl != null) fl.SwitchIsOn = true;
                AngelModSources.Reset();
                g.Set("dndm.offStopsStanding", true); g.Section("angelce", false); Apply();
                t.Check(DNDMQuartermaster.Pulse(map, 0, qm) == -1, "area off with \"also stop what stands\": no audit");
                g.Section("angelce", true); g.Set("dndm.offStopsStanding", false); Apply();

                // ---- the real building ticks the audit by itself at midnight
                // (its CompTickRare asks the real local hour; the pulse logic above is what it calls)
                var tick = qm.TryGetComp<CompDNDMQuartermaster>();
                t.Check(tick != null && qm.def.tickerType == TickerType.Rare, "the building ticks rarely and carries the audit comp");
                t.Check(!string.IsNullOrEmpty(qm.GetInspectString()) && qm.GetInspectString().Contains("8"), "inspect pane: " + qm.GetInspectString().Replace("\n", " / "));

                // ---- slower reloads: CE's ReloadSpeed (a stand-in stat here)
                fake = new StatDef { defName = "DNDM_TestReloadSpeed", label = "test reload speed", category = StatCategoryDefOf.BasicsPawn, defaultBaseValue = 1f, workerClass = typeof(StatWorker), toStringStyle = ToStringStyle.FloatTwo, alwaysHide = true };
                AngelCEModule.HookReload(fake);
                var col = Keep(Colonist(map, r.Min + new IntVec3(4, 0, 8)));
                col.jobs.StopAll(); if (col.drafter != null) col.drafter.Drafted = true;
                AngelModSources.Reset();
                t.Check(AngelKit.Near(col.GetStatValue(fake, true, -1), 1f / 2f), "Mk. II: reload speed x1/2 (reloading takes twice as long): " + col.GetStatValue(fake, true, -1).ToString("0.###"));
                var q1 = Keep(Put(map, T("DNDM_AngelCE_Quartermaster_MkIII"), r.Min + new IntVec3(18, 0, 8)));
                t.Check(AngelKit.Near(col.GetStatValue(fake, true, -1), 1f / 3f), "Mk. III beside Mk. II: x1/3, the strongest counts");
                Gone(q1);
                g.Set("dndm.angelceReloadSlower2", 4f); Apply();
                t.Check(AngelKit.Near(col.GetStatValue(fake, true, -1), 0.25f), "setting Mk. II slowdown 4: x0.25");
                g.Set("dndm.angelceReloadSlower2", 2f); Apply();
                var hostile = ConsoleKit.Hostile();
                var raider = hostile != null ? Keep(ConsoleKit.Member(map, hostile, r.Min + new IntVec3(10, 0, 10))) : null;
                if (raider != null) t.Check(AngelKit.Near(raider.GetStatValue(fake, true, -1), 1f), "a hostile pawn reloads at normal speed");
                Gone(qm);
                t.Check(AngelKit.Near(col.GetStatValue(fake, true, -1), 1f), "Quartermaster removed: normal reload speed");
            }
            finally
            {
                AngelCEModule.IsAmmoTest = null;
                if (fake != null) DNDMStatRules.Remove("AngelCE.Reload");
                AngelModSources.Reset();
            }
        }
    }
}
#endif
