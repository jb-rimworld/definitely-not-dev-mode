#if JB_TESTS
// dndm.ideology: area Ideology, merged handoff DNDM_Areas_merged.md tests 20-28, 34 (Ideology part), 35, plus the unverified points
// of DNDM_Faith.md (inlined reform getter, Lectern bonus in the start window, relic delivery).
//   JBFramework/tools/jbmod DefinitelyNotDevMode test dndm.ideology <label>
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
    sealed class IdeologySuite : KitTestSuite
    {
        public override string Name => "dndm.ideology";
        public override int MaxTicks => 30000;

        readonly List<Thing> made = new List<Thing>();
        Thing Keep(Thing x) { if (x != null) made.Add(x); return x; }
        static ThingDef D(IdeologyModule.Fam f, int tier = 1) => IdeologyModule.Instance?.Defs(f)?[Mathf.Clamp(tier, 1, IdeologyModule.Instance.Defs(f).Length) - 1];

        public override IEnumerable<int> Run(TestContext t)
        {
            if (!ModsConfig.IdeologyActive) { t.Check(IdeologyModule.Instance == null || !IdeologyModule.Instance.Available, "without Ideology the area is absent"); yield break; }
            var g = new SettingsGuard();
            bool classic = Find.IdeoManager.classicMode;
            try { foreach (var y in Body(t, g)) yield return y; }
            finally
            {
                Find.IdeoManager.classicMode = classic;
                g.Restore();
                foreach (var x in made) Gone(x);
                made.Clear();
                Spy.Unpatch();
            }
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            var m = IdeologyModule.Instance;
            var map = t.Map;
            var ideo = Faction.OfPlayer.ideos?.PrimaryIdeo;
            t.Check(m != null && ideo != null, "Ideology module and a primary ideoligion (" + ideo?.name + ", classic " + Find.IdeoManager.classicMode + ")");
            if (m == null || ideo == null) yield break;
            Find.IdeoManager.classicMode = false;
            if (!Field(map, 14, 10, out var r)) { t.Check(false, "a free 14x10 area"); yield break; }
            var other = Find.IdeoManager.IdeosListForReading.FirstOrDefault(i => i != ideo);
            t.Check(other != null, "another ideoligion exists (" + other?.name + ")");

            // 20. altar aura ---------------------------------------------------------------------------------------------------
            var altar = Keep(Spawn(map, D(IdeologyModule.Fam.Altar, 1), null, r.Min + new IntVec3(1, 0, 1), Rot4.North));
            var near = Keep(Colonist(map, altar.Position)) as Pawn;
            var farCell = CellFinder.RandomClosewalkCellNear((altar.Position + new IntVec3(30, 0, 0)).ClampInsideMap(map), map, 4);
            var far = Keep(Colonist(map, farCell)) as Pawn;
            foreach (var p in new[] { near, far }) { p.ideo.SetIdeo(ideo); FaithUtil.SetCertainty(p, 0.5f); }
            foreach (var p in new[] { near, far }) { p.jobs.StopAll(); p.mindState.priorityWork.ClearPrioritizedWorkAndJobQueue(); }
            int ticks = 2500;
            yield return ticks;
            float dn = near.ideo.Certainty - 0.5f, df = far.Position.InHorDistOf(altar.Position, 9.9f) ? 0f : far.ideo.Certainty - 0.5f;
            float expect = 0.25f * ticks / 60000f;
            t.Check(Mathf.Abs(dn - expect) < expect * 0.5f + 0.003f, "Altar Mk. I: a believer in 9.9 cells gains " + (dn * 100f).ToString("0.00") + " % in " + ticks + " ticks (≈" + (expect * 100f).ToString("0.00") + " % = 25 %/day)");
            t.Check(Mathf.Abs(df) < 0.01f, "outside the range: no gain from the altar (" + (df * 100f).ToString("0.00") + " %, vanilla drift only)");
            var altar3 = KitTiers.Swap(altar, KitTiers.SiblingAt(altar.def, 3));
            made.Remove(altar); Keep(altar3);
            t.Check(altar3?.def == D(IdeologyModule.Fam.Altar, 3), "tier change Altar Mk. I → Mk. III");
            FaithUtil.SetCertainty(far, 0.5f);
            yield return ticks;
            float df3 = far.ideo.Certainty - 0.5f;
            t.Check(Mathf.Abs(df3 - 0.99f * ticks / 60000f) < 0.01f, "Altar Mk. III works map-wide at 99 %/day (" + (df3 * 100f).ToString("0.00") + " % in " + ticks + " ticks)");

            // 21. certainty 100 % ------------------------------------------------------------------------------------------------
            var prisoner = Keep(Colonist(map, altar3.Position, faction: Find.FactionManager.RandomEnemyFaction())) as Pawn;
            prisoner.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Prisoner);
            prisoner.ideo.SetIdeo(other);
            FaithUtil.SetCertainty(prisoner, 0.4f);
            var sure = Gizmo(altar3, LabelStart("DNDM_Ideology_Cmd_Certainty")) as Command_Action;
            t.Check(sure != null && !sure.Disabled, "\"Certainty 100 %\" gizmo enabled: " + sure?.Label);
            sure?.action();
            t.Check(near.ideo.Certainty >= 0.999f && far.ideo.Certainty >= 0.999f, "every believer on the map at 100 %");
            t.Check(Mathf.Abs(prisoner.ideo.Certainty - 0.4f) < 0.01f && prisoner.Ideo == other, "the prisoner of another ideo is unchanged");
            Find.IdeoManager.classicMode = true;
            var sureC = Gizmo(altar3, LabelStart("DNDM_Ideology_Cmd_Certainty"));
            var convC = Gizmo(altar3, LabelStart("DNDM_Ideology_Cmd_Convert"));
            t.Check(sureC?.Disabled == true && convC?.Disabled == true && sureC.disabledReason == "DNDM_Ideology_Off_Classic".Translate().ToString(), "classic mode: both gizmos disabled with the reason");
            Find.IdeoManager.classicMode = false;

            // 22. convert ---------------------------------------------------------------------------------------------------------
            var conv = Gizmo(altar3, LabelStart("DNDM_Ideology_Cmd_Convert")) as Command_Action;
            CloseMenus();
            conv?.action();
            var opt = Options(TopMenu()).FirstOrDefault(o => o.Label.Contains(prisoner.LabelShortCap));
            t.Check(opt != null, "\"Convert...\" lists the prisoner");
            opt?.action?.Invoke();
            CloseMenus();
            t.Check(prisoner.Ideo == ideo && prisoner.ideo.Certainty >= 0.999f, "converted: primary ideo at 100 % certainty");

            // 23. lectern quality + best outcome ----------------------------------------------------------------------------------
            var ritual = ideo.PreceptsListForReading.OfType<Precept_Ritual>().FirstOrDefault(x => x.outcomeEffect is RitualOutcomeEffectWorker_FromQuality && x.outcomeEffect.GetType() == typeof(RitualOutcomeEffectWorker_FromQuality) || x.outcomeEffect?.GetType().BaseType == typeof(RitualOutcomeEffectWorker_FromQuality));
            t.Note("ritual used: " + ritual?.LabelCap.ToString() + " (" + ritual?.outcomeEffect?.GetType().Name + ")");
            t.Check(Patched(typeof(RitualOutcomeEffectWorker_FromQuality), "GetQuality") && Patched(typeof(RitualOutcomeEffectWorker_FromQuality), "GetOutcome"), "GetQuality and GetOutcome are patched");
            if (ritual != null)
            {
                var job = new LordJob_Ritual { lord = new Lord { lordManager = map.lordManager } };
                AreaKit.SetField(job, "ritual", ritual);
                var tgt = new TargetInfo(r.CenterCell, map);
                AreaKit.SetField(job, "selectedTarget", tgt);
                try { AreaKit.SetField(job, "assignments", new RitualRoleAssignments(ritual, tgt)); } catch (Exception e) { t.Note("assignments: " + e.Message); }
                var gq = AccessTools.Method(typeof(RitualOutcomeEffectWorker_FromQuality), "GetQuality");
                float Q()
                {
                    try { return (float)gq.Invoke(ritual.outcomeEffect, new object[] { job, 1f }); }
                    catch (Exception e)
                    {
                        t.Note("GetQuality with a hand-made ritual job threw (" + (e.InnerException ?? e).Message + "); checking the DNDM postfix on a base quality of 0.30 instead");
                        object[] a = { ritual.outcomeEffect, job, 0.30f };
                        AccessTools.Method(typeof(Patch_DevilsLecternQuality), "Postfix").Invoke(null, a);
                        return (float)a[2];
                    }
                }
                float q0 = Q();
                var lec1 = Keep(Spawn(map, D(IdeologyModule.Fam.Lectern, 1), null, r.Min + new IntVec3(5, 0, 1), Rot4.North));
                float q1 = Q();
                var w = (RitualOutcomeEffectWorker_FromQuality)ritual.outcomeEffect;
                float cap = w.def.maxQuality;
                t.Check(!float.IsNaN(q1) && Mathf.Abs(q1 - Mathf.Min(cap, q0 + 0.25f)) < 0.001f || Mathf.Abs(q0 - 0.30f) < 0.001f && Mathf.Abs(q1 - Mathf.Min(cap, 0.55f)) < 0.001f, "Lectern Mk. I raises the final quality " + q0.ToString("0.00") + " → " + q1.ToString("0.00") + " (+25 %, cap " + cap + ")");
                var lec3 = KitTiers.Swap(lec1, KitTiers.SiblingAt(lec1.def, 3));
                made.Remove(lec1); Keep(lec3);
                t.Check(lec3?.def == D(IdeologyModule.Fam.Lectern, 3), "tier change Lectern Mk. I → Mk. III");
                int bestIdx = w.def.outcomeChances.Max(o => o.positivityIndex);
                bool allBest = true;
                for (int i = 0; i < 3; i++) { var o = w.GetOutcome(0.05f, job); if (o == null || o.positivityIndex != bestIdx) allBest = false; }
                t.Check(allBest, "Lectern Mk. III: three rolls at 5 % quality all give the best outcome (positivity " + bestIdx + ")");
                // unverified point: the bonus in the ritual's start window
                t.Check(Patched(typeof(Dialog_BeginRitual), "PopulateQualityFactors"), "the ritual start window's quality list is patched");
                var dlg = (Dialog_BeginRitual)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Dialog_BeginRitual));
                AreaKit.SetField(dlg, "map", map); AreaKit.SetField(dlg, "ritual", ritual); AreaKit.SetField(dlg, "outcome", w.def);
                var pop = AccessTools.Method(typeof(Patch_DevilsLecternPreview), "Postfix");
                var list = new List<QualityFactor>();
                var range = new FloatRange(0.3f, 0.4f);
                var args = new object[] { map, ritual, w.def, range, list };
                pop.Invoke(null, args);
                range = (FloatRange)args[3];
                t.Check(list.Any(x => x.label.Contains("Mk. III")) && Mathf.Abs(range.min - Mathf.Min(cap, 1.29f)) < 0.001f, "start window: own line \"" + list.FirstOrDefault()?.label + " " + list.FirstOrDefault()?.qualityChange + "\", expected quality 30 % → " + range.min.ToStringPercent());
                // 24. resets
                ritual.lastFinishedTick = Find.TickManager.TicksGame - 100;
                ritual.abilityOnCooldownUntilTick = Find.TickManager.TicksGame + 60000;
                var rr = Gizmo(lec3, LabelStart("DNDM_Ideology_Cmd_ResetRituals")) as Command_Action;
                rr?.action();
                t.Check(ritual.lastFinishedTick == -1 && ritual.abilityOnCooldownUntilTick == -1 && !ritual.RepeatPenaltyActive, "\"Reset ritual cooldowns\": last performance forgotten (the repeat penalty counts from it), ability cooldown cleared");
                var role = ideo.RolesListForReading.FirstOrDefault(x => (x.AbilitiesFor(near)?.Any() == true || x.def.grantedAbilities?.Any() == true) && x.RequirementsMet(near));   // a role the pawn may hold (Grand Governor needs a title: run dfin_all)
                if (role != null)
                {
                    role.Unassign(role.ChosenPawnSingle(), false);
                    role.Assign(near, false);
                    near.abilities.Notify_TemporaryAbilitiesChanged();
                    var ab = near.abilities.AllAbilitiesForReading.FirstOrDefault(a => a.sourcePrecept == role);
                    ab?.StartCooldown(60000);
                    var rl = Gizmo(lec3, LabelStart("DNDM_Ideology_Cmd_ResetRoles")) as Command_Action;
                    rl?.action();
                    t.Check(ab != null && !ab.OnCooldown, "\"Reset role abilities\" makes the " + role.LabelCap + "'s " + ab?.def.label + " ready again");
                    role.Unassign(near, false);
                }
                else t.Note("no role with an ability in this ideoligion: role reset not checked");
                Gone(lec3);
            }

            // 25. scriptorium ------------------------------------------------------------------------------------------------------
            var scr = Keep(Spawn(map, D(IdeologyModule.Fam.Scriptorium), null, r.Min + new IntVec3(7, 0, 1), Rot4.North));
            bool wasFluid = ideo.Fluid;
            if (!ideo.Fluid)
            {
                var mf = Gizmo(scr, LabelStart("DNDM_Ideology_Cmd_MakeFluid")) as Command_Action;
                mf?.action();
                var box = Find.WindowStack.Windows.OfType<Dialog_MessageBox>().LastOrDefault();
                t.Check(box != null, "\"Make fluid\" asks for confirmation");
                box?.buttonAAction?.Invoke(); box?.Close(false);
                t.Check(ideo.Fluid, "confirmed: the ideoligion is fluid");
            }
            else t.Note("the ideoligion was already fluid: \"Make fluid\" confirmation not checked here");
            var dev = ideo.development;
            dev.points = 0;
            (Gizmo(scr, LabelStart("DNDM_Ideology_Cmd_FillPoints")) as Command_Action)?.action();
            t.Check(dev.CanReformNow, "development points gizmo: a reform is ready (" + dev.Points + "/" + dev.NextReformationDevelopmentPoints + ")");
            dev.reformCount = 3;
            int costHigh = dev.NextReformationDevelopmentPoints;
            (Gizmo(scr, LabelStart("DNDM_Ideology_Cmd_ResetReformCost")) as Command_Action)?.action();
            t.Check(dev.reformCount == 0 && dev.NextReformationDevelopmentPoints < costHigh, "\"Reset reform cost\": next cost " + costHigh + " → " + dev.NextReformationDevelopmentPoints);
            // unverified point: is the AnyChooseOneChanges patch effective where vanilla reads it (inlining)?
            var dlgR = new Dialog_ReformIdeo(ideo) { forcePause = false, absorbInputAroundWindow = false, closeOnClickedOutside = false };
            var newIdeo = Field<Ideo>(dlgR, "newIdeo");
            var style = DefDatabase<StyleCategoryDef>.AllDefsListForReading.FirstOrDefault(s => newIdeo.thingStyleCategories.All(c => c.category != s));
            if (style != null) newIdeo.thingStyleCategories.Add(new ThingStyleCategoryWithPriority(style, 1f));
            t.Check(dlgR.StylesChanged, "reform dialog: a style changed");
            t.Check(!dlgR.AnyChooseOneChanges, "with a Scriptorium the getter says \"no one-change limit\" (direct call)");
            Spy.Patch();
            Find.WindowStack.Add(dlgR);
            foreach (var y in t.Frames(4)) yield return y;
            var structMode = Spy.Modes.Where(x => x.Key == newIdeo.StructureMeme).Select(x => x.Value).ToList();
            t.Check(structMode.Count > 0 && structMode.All(x => x == IdeoEditMode.Reform), "drawn reform window: the structure meme stays editable after a style change (modes: " + string.Join(",", structMode.Distinct()) + ") — the patch is not inlined away");
            Gone(scr);
            Spy.Modes.Clear();
            foreach (var y in t.Frames(4)) yield return y;
            structMode = Spy.Modes.Where(x => x.Key == newIdeo.StructureMeme).Select(x => x.Value).ToList();
            t.Check(dlgR.AnyChooseOneChanges && structMode.Count > 0 && structMode.All(x => x == IdeoEditMode.None), "Scriptorium removed: the one-change limit is back (structure meme greyed: " + string.Join(",", structMode.Distinct()) + ")");
            dlgR.Close(false);
            Spy.Unpatch();
            if (!wasFluid) t.Note("the test made the ideoligion fluid (test game only)");

            // 26. reliquary ---------------------------------------------------------------------------------------------------------
            var relic = ideo.PreceptsListForReading.OfType<Precept_Relic>().FirstOrDefault();
            bool addedRelic = false;
            if (relic == null)
            {
                relic = (Precept_Relic)PreceptMaker.MakePrecept(PreceptDefOf.IdeoRelic);
                ideo.AddPrecept(relic, true);
                addedRelic = true;
            }
            var oldCopy = relic.GeneratedRelic != null && !relic.GeneratedRelic.Destroyed ? relic.GeneratedRelic : relic.GenerateRelic();   // an "old copy" that is not in the colony
            t.Check(!relic.RelicInPlayerPossession, "relic \"" + relic.LabelCap + "\" is not in the colony's hands");
            var rel = Keep(Spawn(map, D(IdeologyModule.Fam.Reliquary), null, r.Min + new IntVec3(9, 0, 1), Rot4.North));
            int missing0 = ideo.PreceptsListForReading.OfType<Precept_Relic>().Count(x => !x.RelicInPlayerPossession);
            var del = Gizmo(rel, LabelStart("DNDM_Ideology_Cmd_Relic")) as Command_Action;
            t.Check(del != null && !del.Disabled, "\"Deliver a relic\" enabled: " + del?.Label);
            CloseMenus();
            del?.action();
            Options(TopMenu()).FirstOrDefault()?.action?.Invoke();
            CloseMenus();
            var delivered = relic.GeneratedRelic;
            if (delivered != null) Keep(delivered);
            t.Check(delivered != null && delivered.Spawned && delivered.Position.InHorDistOf(rel.Position, 4f), "the relic lies next to the Reliquary (" + delivered?.LabelCap.ToString() + ")");
            var q = delivered?.TryGetComp<CompQuality>();
            t.Check(q == null || q.Quality == QualityCategory.Legendary, "legendary where it has quality (" + (q == null ? "no quality" : q.Quality.ToString()) + ")");
            t.Check(relic.RelicInPlayerPossession, "RelicInPlayerPossession is true now");
            var del2 = Gizmo(rel, LabelStart("DNDM_Ideology_Cmd_Relic"));
            int missing1 = ideo.PreceptsListForReading.OfType<Precept_Relic>().Count(x => !x.RelicInPlayerPossession);
            t.Check(missing1 == missing0 - 1 && (missing1 > 0 ? del2 != null && !del2.Disabled : del2?.Disabled == true), "missing relics " + missing0 + " → " + missing1 + "; the gizmo no longer offers this one (" + del2?.Label + (del2?.Disabled == true ? ", disabled: " + del2.disabledReason : "") + ")");
            t.Check(oldCopy == null || oldCopy.StyleSourcePrecept == null, "the old copy became an ordinary item (no relic precept on it)");
            if (oldCopy != null && !oldCopy.Destroyed) oldCopy.Destroy();
            if (addedRelic) ideo.RemovePrecept(relic);

            // 27. overseer ------------------------------------------------------------------------------------------------------------
            var ov = Keep(Spawn(map, D(IdeologyModule.Fam.Overseer, 1), null, r.Min + new IntVec3(11, 0, 1), Rot4.North));
            var slave = Keep(Colonist(map, ov.Position)) as Pawn;
            slave.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Slave);
            slave.needs.AddOrRemoveNeedsAsAppropriate();
            var sup = slave.needs.TryGetNeed<Need_Suppression>();
            if (sup != null) sup.CurLevel = 0.2f;
            yield return 260;
            t.Check(sup != null && sup.CurLevel >= 0.97f, "Overseer Mk. I: a slave at 20 % suppression in range reaches 100 % within 250 ticks (" + sup?.CurLevel.ToStringPercent() + ")");
            var ov2 = KitTiers.Swap(ov, KitTiers.SiblingAt(ov.def, 2)); made.Remove(ov); Keep(ov2);
            t.Check(ov2?.def == D(IdeologyModule.Fam.Overseer, 2), "tier change Overseer Mk. I → Mk. II");

            // 28. hourglass -----------------------------------------------------------------------------------------------------------
            var reactor = Keep(Put(map, ThingDef.Named("DNDM_Reactor_MkI"), r.Min + new IntVec3(1, 0, 6)));
            var pod = Keep(Put(map, ThingDef.Named("BiosculpterPod"), r.Min + new IntVec3(4, 0, 6)));
            var sc = Keep(Put(map, ThingDef.Named("NeuralSupercharger"), r.Min + new IntVec3(8, 0, 6)));
            yield return 300;
            var podC = pod.TryGetComp<CompBiosculpterPod>();
            AreaKit.SetField(podC, "liquifiedNutrition", 5f);
            var sculpted = Keep(Colonist(map, pod.Position)) as Pawn;
            sculpted.DeSpawn();
            var cycle = podC.AvailableCycles.FirstOrDefault();
            bool accepted = cycle != null && podC.TryAcceptPawn(sculpted, cycle);
            t.Check(accepted && podC.State == BiosculpterPodState.Occupied, "a powered biosculpter pod runs a " + cycle?.Props.durationDays + "-day cycle (power " + podC.PowerOn + ")");
            var scC = sc.TryGetComp<CompRechargeable>();
            scC.Discharge();
            var hg = Keep(Spawn(map, D(IdeologyModule.Fam.Hourglass, 1), null, r.Min + new IntVec3(6, 0, 8), Rot4.North));
            var w2 = new Wait();
            foreach (var y in w2.Until(() => podC.State != BiosculpterPodState.Occupied, 900)) yield return y;
            t.Check(w2.Ok, "Hourglass Mk. I: the cycle completes within " + w2.Ticks + " ticks");
            t.Check(scC.Charged, "the neural supercharger is charged again");
            if (sculpted.Spawned || sculpted.ParentHolder != null) Gone(sculpted);
            var hg3 = KitTiers.Swap(hg, KitTiers.SiblingAt(hg.def, 3)); made.Remove(hg); Keep(hg3);
            t.Check(hg3?.def == D(IdeologyModule.Fam.Hourglass, 3), "tier change Hourglass Mk. I → Mk. III");
            Gone(reactor);
            yield return 30;
            scC.Discharge();
            yield return 300;
            t.Check(!scC.Charged, "unpowered: the supercharger waits (vanilla rule)");

            // 35. switches --------------------------------------------------------------------------------------------------------------
            g.Set("dndm.ideologyOnAltar", false); Apply();
            t.Check(!DNDMAreas.On("Ideology/Altar") && EntryOf(D(IdeologyModule.Fam.Altar, 1))?.Visible != true, "Altar family off: the entry is hidden");
            FaithUtil.SetCertainty(near, 0.5f);
            yield return 500;
            t.Check(near.ideo.Certainty > 0.5f, "a standing Altar keeps working (" + near.ideo.Certainty.ToStringPercent() + ")");
            g.Set("dndm.offStopsStanding", true); Apply();
            FaithUtil.SetCertainty(near, 0.5f);
            yield return 500;
            t.Check(near.ideo.Certainty <= 0.5005f, "with \"switched-off areas also stop\" it stops (" + near.ideo.Certainty.ToStringPercent("0.00") + ")");
            var sureOff = Gizmo(altar3, LabelStart("DNDM_Ideology_Cmd_Certainty"));
            t.Check(sureOff?.Disabled == true, "its gizmos are disabled: " + sureOff?.disabledReason);
            g.Set("dndm.offStopsStanding", false); g.Set("dndm.ideologyOnAltar", true); Apply();
        }

        /// <summary>Spy on IdeoUIUtility.DoMeme: records the edit mode each meme is drawn with.</summary>
        internal static class Spy
        {
            public static readonly List<KeyValuePair<MemeDef, IdeoEditMode>> Modes = new List<KeyValuePair<MemeDef, IdeoEditMode>>();
            static Harmony h;
            public static void Patch()
            {
                if (h != null) return;
                h = new Harmony("dndm.test.spy");
                h.Patch(AccessTools.Method(typeof(IdeoUIUtility), nameof(IdeoUIUtility.DoMeme)), prefix: new HarmonyMethod(typeof(Spy), nameof(Prefix)));
            }
            public static void Unpatch() { h?.UnpatchAll("dndm.test.spy"); h = null; }
            static void Prefix(MemeDef meme, IdeoEditMode editMode) { if (Modes.Count < 2000) Modes.Add(new KeyValuePair<MemeDef, IdeoEditMode>(meme, editMode)); }
        }
    }
}
#endif
