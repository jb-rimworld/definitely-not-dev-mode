#if JB_TESTS
// dndm.angelfaith: Angel's Heresy Pulpit and Angel's Schism Stone (Ideology). Real effects: certainty of a colonist over game ticks,
// the conversion attempt weight vanilla rolls with, the mood offset of a precept thought and the quality of a ritual.
//   JBFramework/tools/jbmod <DNDM> test dndm.angelfaith <label>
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
    sealed class AngelFaithSuite : KitTestSuite
    {
        public override string Name => "dndm.angelfaith";
        public override int MaxTicks => 20000;

        readonly List<Thing> made = new List<Thing>();
        Thing Keep(Thing x) { if (x != null) made.Add(x); return x; }
        static ThingDef D(string fam, int tier) => AngelDlcAKit.Def("AngelFaith", fam, tier);

        public override IEnumerable<int> Run(TestContext t)
        {
            DNDMTestKit.Calm(t, t.Map);
            if (!ModsConfig.IdeologyActive) { t.Check(AngelFaithModule.Instance == null || !AngelFaithModule.Instance.Available, "without Ideology the area is absent"); yield break; }
            var g = new SettingsGuard();
            try { foreach (var y in Body(t, g)) yield return y; }
            finally
            {
                g.Restore();
                foreach (var x in Enumerable.Reverse(made)) Gone(x);
                made.Clear();
                AngelFamilyTier.ResetAll();
            }
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            var m = AngelFaithModule.Instance;
            var map = t.Map;
            t.Check(m != null && m.Available, "AngelFaith module registered");
            if (m == null) yield break;
            if (Find.IdeoManager.classicMode) { t.Note("classic mode: certainty and conversions do not exist; only the defs are checked"); }
            AngelDlcAKit.CheckDefs(t, "AngelFaith", "Heresy", "Schism");
            t.Check(Patched(typeof(InteractionWorker_ConvertIdeoAttempt), "RandomSelectionWeight") && Patched(typeof(RitualOutcomeEffectWorker_FromQuality), "GetQuality")
                    && Patched(typeof(Dialog_BeginRitual), "PopulateQualityFactors"), "conversion weight, ritual quality and the ritual window are patched");
            bool en = !(LanguageDatabase.activeLanguage?.folderName ?? "").StartsWith("German");
            t.Check(D("Heresy", 3).description.Contains("12 %") && D("Schism", 2).description.Contains("25") && D("Heresy", 1).description.Contains("x2"),
                "descriptions carry the numbers of the settings (12 %, 25 points, x2 conversions)");
            if (!Field(map, 12, 10, out var r)) { t.Check(false, "a free 12x10 area"); yield break; }
            Clear(map, r);
            var center = r.CenterCell;
            var p = Keep(Colonist(map, center)) as Pawn;
            yield return 2;
            var ideo = p.Ideo;
            t.Check(ideo != null, "the colonist has an ideoligion (" + ideo?.name + ")");
            if (ideo == null || Find.IdeoManager.classicMode) yield break;

            // ---------------- baselines ---------------------------------------------------------------------------------------------
            var other = Find.IdeoManager.IdeosListForReading.FirstOrDefault(i => i != ideo);
            Pawn preacher = null;
            float w0 = 0f;
            var worker = InteractionDefOf.ConvertIdeoAttempt?.Worker;
            for (int i = 0; i < 6 && other != null && worker != null; i++)
            {
                var c = Colonist(map, center, null, null, false);
                c.ideo.SetIdeo(other);
                if (!c.skills.GetSkill(SkillDefOf.Social).TotallyDisabled) { preacher = c; break; }
                c.Destroy();
            }
            if (preacher != null) w0 = worker.RandomSelectionWeight(preacher, p);
            t.Check(preacher != null && w0 > 0f, "a believer of " + other?.name + " who would try to convert (weight " + w0.ToString("0.####") + ")");
            Thought_Memory th = null; float v0 = 0f;
            var precept = ideo.PreceptsListForReading.FirstOrDefault();
            foreach (var td in new[] { ThoughtDefOf.AteWithoutTable, ThoughtDefOf.SleptOutside, ThoughtDefOf.SleptInCold, ThoughtDefOf.AteRawFood })
            {
                if (td == null || precept == null) continue;
                var x = ThoughtMaker.MakeThought(td, precept);
                x.pawn = p;
                float v = x.MoodOffset();
                if (v < 0f) { th = x; v0 = v; break; }
            }
            t.Check(th != null, "a negative thought sourced from a precept of the colonist's own ideoligion (" + th?.def.defName + " " + v0 + ", precept " + precept?.def.defName + ")");
            Thought_Memory foreignTh = null; float f0 = 0f;
            var otherPrecept = other?.PreceptsListForReading.FirstOrDefault();
            if (th != null && otherPrecept != null) { foreignTh = ThoughtMaker.MakeThought(th.def, otherPrecept); foreignTh.pawn = p; f0 = foreignTh.MoodOffset(); }
            Thought_Memory noPrecept = null; float n0 = 0f;
            if (th != null) { noPrecept = ThoughtMaker.MakeThought(th.def) as Thought_Memory; noPrecept.pawn = p; n0 = noPrecept.MoodOffset(); }
            // ritual
            var ritual = ideo.PreceptsListForReading.OfType<Precept_Ritual>().FirstOrDefault(x => x.outcomeEffect is RitualOutcomeEffectWorker_FromQuality);
            LordJob_Ritual job = null;
            var gq = AccessTools.Method(typeof(RitualOutcomeEffectWorker_FromQuality), "GetQuality");
            float Q()
            {
                try { return (float)gq.Invoke(ritual.outcomeEffect, new object[] { job, 1f }); }
                catch (Exception e)
                {
                    t.Note("GetQuality with a hand-made ritual job threw (" + (e.InnerException ?? e).Message + "); checking the postfix on 0.60 instead");
                    object[] a = { ritual.outcomeEffect, job, 0.60f };
                    AccessTools.Method(typeof(Patch_AngelSchismRitual), "Postfix").Invoke(null, a);
                    return (float)a[2];
                }
            }
            // the vanilla quality of the same tick with the stone switched off: vanilla's own part moves with the colony's wealth
            // expectations (ExtremelyLow +50 %, VeryLow +30 % ...), and the map wealth is recounted every 5,000 ticks, so after earlier
            // suites a recount during this one shifts it (full run 29.11.2026: 0.50 -> 0.30). Recounted here, compared in the same tick.
            float QVanilla(Thing stoneNow)
            {
                map.wealthWatcher.ForceRecount();
                var fl = stoneNow?.TryGetComp<CompFlickable>();
                if (fl == null) return Q();
                fl.SwitchIsOn = false;
                try { return Q(); } finally { fl.SwitchIsOn = true; }
            }
            float q0 = float.NaN;
            if (ritual != null)
            {
                job = new LordJob_Ritual { lord = new Lord { lordManager = map.lordManager } };
                SetField(job, "ritual", ritual);
                var tgt = new TargetInfo(center, map);
                SetField(job, "selectedTarget", tgt);
                try { SetField(job, "assignments", new RitualRoleAssignments(ritual, tgt)); } catch (Exception e) { t.Note("assignments: " + e.Message); }
                q0 = Q();
            }
            t.Note("ritual used: " + ritual?.LabelCap.ToString() + ", base quality " + q0.ToString("0.00"));

            // ---------------- Heresy Pulpit ------------------------------------------------------------------------------------------
            var pulpit = Keep(AngelDlcAKit.Place(map, D("Heresy", 1), center));
            t.Check(m.HeresyOn(map) == 1, "Heresy Pulpit Mk. I counts");
            float w1 = worker.RandomSelectionWeight(preacher, p);
            t.Check(Mathf.Abs(w1 - w0 * 2f) < 0.0001f, "conversion attempt weight " + w0.ToString("0.####") + " → " + w1.ToString("0.####") + " (x2)");
            g.Set("dndm.angelfaithConvertOften", false); Apply();
            t.Check(Mathf.Abs(worker.RandomSelectionWeight(preacher, p) - w0) < 0.0001f, "setting off: conversion weight back to vanilla");
            g.Set("dndm.angelfaithConvertOften", true); Apply();
            // the pulse itself, exact: one day of Mk. II takes 5 %
            FaithUtil.SetCertainty(p, 0.8f);
            m.HeresyPulse(map, 2, 60000);
            t.Check(Mathf.Abs(p.ideo.Certainty - 0.75f) < 0.0005f, "one day of Mk. II: certainty 80 % → " + p.ideo.Certainty.ToStringPercent("0.0") + " (-5 %)");
            // real ticks: Mk. III at 100 % a day (setting), a second pulpit Mk. I must not add anything
            var pulpit3 = KitTiers.Swap(pulpit, KitTiers.SiblingAt(pulpit.def, 3)); made.Remove(pulpit); Keep(pulpit3);
            var second = Keep(AngelDlcAKit.Place(map, D("Heresy", 1), center));
            g.Set("dndm.angelfaithCertaintyMk3", 1f); Apply();
            FaithUtil.SetCertainty(p, 0.8f);
            float c0 = p.ideo.Certainty;
            yield return 2500;
            float c1 = p.ideo.Certainty;
            float want = 2500f / 60000f;
            t.Check(c0 - c1 > want * 0.75f && c0 - c1 < want * 1.4f, "2500 ticks next to Mk. III (100 %/day) and a Mk. I: " + c0.ToStringPercent("0.0") + " → " + c1.ToStringPercent("0.0") + " (about -" + want.ToStringPercent("0.0") + ", no stacking; vanilla mood drift included)");
            FaithUtil.SetCertainty(p, m.certaintyFloor + 0.002f);
            yield return 1000;
            t.Check(p.ideo.Certainty >= m.certaintyFloor - 0.003f, "the floor holds: " + p.ideo.Certainty.ToStringPercent("0.0") + " (floor " + m.certaintyFloor.ToStringPercent() + ")");
            // the off switch: both pulpits off, nothing falls and conversions are vanilla; on again, Mk. III counts
            t.Check(Flick(pulpit3, false) && Flick(second, false), "the pulpits have an off switch");
            t.Check(m.HeresyOn(map) == 0 && Mathf.Abs(worker.RandomSelectionWeight(preacher, p) - w0) < 0.0001f, "switched off: conversion weight back to vanilla");
            FaithUtil.SetCertainty(p, 0.8f);
            yield return 1000;
            t.Check(Mathf.Abs(p.ideo.Certainty - 0.8f) < 0.01f, "switched off: certainty only drifts as in vanilla (" + p.ideo.Certainty.ToStringPercent("0.0") + ")");
            Flick(pulpit3, true); Flick(second, true);
            t.Check(m.HeresyOn(map) == 3, "switched on again: Mk. III counts");
            Gone(pulpit3); Gone(second);
            t.Check(m.HeresyOn(map) == 0 && Mathf.Abs(worker.RandomSelectionWeight(preacher, p) - w0) < 0.0001f, "pulpits gone: conversion weight back to vanilla");
            FaithUtil.SetCertainty(p, 0.8f);
            yield return 1000;
            t.Check(Mathf.Abs(p.ideo.Certainty - 0.8f) < 0.01f, "pulpits gone: certainty only drifts as in vanilla (" + p.ideo.Certainty.ToStringPercent("0.0") + ")");

            // ---------------- Schism Stone -------------------------------------------------------------------------------------------
            var stone = Keep(AngelDlcAKit.Place(map, D("Schism", 1), center));
            t.Check(m.SchismOn(map) == 1, "Schism Stone Mk. I counts");
            if (th != null)
            {
                float v1 = th.MoodOffset();
                t.Check(Mathf.Abs(v1 - Mathf.Min(v0, Mathf.Max(v0 * 3f, -m.moodCap))) < 0.01f, "own precept thought " + th.def.defName + ": " + v0.ToString("0.##") + " → " + v1.ToString("0.##") + " (x3)");
                t.Check(foreignTh == null || Mathf.Abs(foreignTh.MoodOffset() - f0) < 0.001f, "the same thought from another ideoligion's precept is untouched (" + f0 + ")");
                t.Check(Mathf.Abs(noPrecept.MoodOffset() - n0) < 0.001f, "the same thought without a precept is untouched (" + n0 + ")");
            }
            if (ritual != null)
            {
                float qv = QVanilla(stone);
                if (Mathf.Abs(qv - q0) > 0.001f) t.Note("vanilla quality moved from " + q0.ToString("0.00") + " to " + qv.ToString("0.00") + " (wealth expectations " + ExpectationsUtility.CurrentExpectationFor(map)?.defName + "); compared against the vanilla value of this tick");
                float q1 = Q();
                float min = ((RitualOutcomeEffectWorker_FromQuality)ritual.outcomeEffect).def.minQuality;
                bool ok = Mathf.Abs(q1 - Mathf.Max(min, qv - 0.10f)) < 0.001f;
                t.Check(ok, "ritual quality " + qv.ToString("0.00") + " → " + q1.ToString("0.00") + " (-10 points, min " + min + ")");
                var w = (RitualOutcomeEffectWorker_FromQuality)ritual.outcomeEffect;
                var dlg = (Dialog_BeginRitual)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Dialog_BeginRitual));
                var list = new List<QualityFactor>();
                var args = new object[] { map, ritual, w.def, new FloatRange(0.6f, 0.7f), list };
                AccessTools.Method(typeof(Patch_AngelSchismPreview), "Postfix").Invoke(null, args);
                var range = (FloatRange)args[3];
                t.Check(list.Any(x => !x.positive && x.label.Contains("Mk. I")) && Mathf.Abs(range.min - Mathf.Max(w.def.minQuality, 0.5f)) < 0.001f,
                    "ritual window: own line \"" + list.FirstOrDefault()?.label + " " + list.FirstOrDefault()?.qualityChange + "\", expected quality 60 % → " + range.min.ToStringPercent());
            }
            var stone3 = KitTiers.Swap(stone, KitTiers.SiblingAt(stone.def, 3)); made.Remove(stone); Keep(stone3);
            if (th != null) t.Check(Mathf.Abs(th.MoodOffset() - Mathf.Min(v0, Mathf.Max(v0 * 10f, -30f))) < 0.01f, "Mk. III: x10 with cap 30 (" + th.MoodOffset().ToString("0.##") + ")");
            if (ritual != null) { float qv3 = QVanilla(stone3); float q3 = Q(); float mn = ((RitualOutcomeEffectWorker_FromQuality)ritual.outcomeEffect).def.minQuality; t.Check(Mathf.Abs(q3 - Mathf.Max(mn, qv3 - 0.5f)) < 0.001f, "Mk. III ritual quality " + qv3.ToString("0.00") + " → " + q3.ToString("0.00") + " (-50 points, min " + mn + ")"); }
            stone3.TryGetComp<CompFlickable>().SwitchIsOn = false;
            t.Check(m.SchismOn(map) == 0 && (th == null || Mathf.Abs(th.MoodOffset() - v0) < 0.001f), "switched off: mood back to vanilla");
            stone3.TryGetComp<CompFlickable>().SwitchIsOn = true;
            float qGone = ritual != null ? QVanilla(stone3) : 0f;   // recounted now: removing the stone in this tick changes no expectation
            Gone(stone3);
            t.Check(m.SchismOn(map) == 0 && (th == null || Mathf.Abs(th.MoodOffset() - v0) < 0.001f) && (ritual == null || Mathf.Abs(Q() - qGone) < 0.001f), "stone gone: mood and ritual quality back to vanilla" + (ritual != null ? " (" + Q().ToString("0.00") + ", vanilla " + qGone.ToString("0.00") + ")" : ""));
            preacher?.Destroy();
        }
    }
}
#endif
