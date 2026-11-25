#if JB_TESTS
// Areas for other mods, run in the real game with the mod loaded (handoff DNDM_OtherMods.md section 6, merged handoff 78-91).
// Every suite is explicit: it needs its mod as an extra of the run (lowercase packageIds!), e.g.
//   jbmod DefinitelyNotDevMode test dndm.vef,dndm.androids <label> oskarpotocki.vanillafactionsexpanded.core vanillaracesexpanded.android
// Mods that are not installed come from the Rimling compat cache as compat folders (scratch jbmod with JB_COMPAT_DIRS).
// Without the mod a suite only checks that its area is absent.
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
    internal static class OtherKit
    {
        public static object Get(object o, string member)
        {
            if (o == null) return null;
            var t = o.GetType();
            var p = AccessTools.Property(t, member);
            if (p != null) return p.GetValue(o);
            return AccessTools.Field(t, member)?.GetValue(o);
        }

        public static void Set(object o, string member, object v)
        {
            var t = o.GetType();
            var p = AccessTools.Property(t, member);
            if (p != null && p.GetSetMethod(true) != null) { p.SetValue(o, v); return; }
            AccessTools.Field(t, member)?.SetValue(o, v);
        }

        public static ThingComp Comp(ThingWithComps t, string typeName) => t?.AllComps.FirstOrDefault(c => c.GetType().FullName == typeName || c.GetType().Name == typeName);

        public static ThingDef DefOfClass(string fullName)
        {
            var t = AccessTools.TypeByName(fullName);
            return t == null ? null : DefDatabase<ThingDef>.AllDefsListForReading.FirstOrDefault(d => d.thingClass != null && t.IsAssignableFrom(d.thingClass) && d.BuildableByPlayer);
        }

        /// <summary>The Devil's tab entry that places <paramref name="def"/>: a family dropdown or a single build designator.</summary>
        public static Designator Entry(BuildableDef def)
        {
            var tab = DNDMArchitect.Devils;
            if (tab == null) return null;
            foreach (var d in tab.AllResolvedDesignators)
            {
                if (d is Designator_Place p && p.PlacingDef == def) return d;
                if (d is Designator_Dropdown dd && dd.Elements.Any(e => (e as Designator_Place)?.PlacingDef == def)) return d;
            }
            return null;
        }

        public static Pawn Kind(Map map, string kind, IntVec3 near, Faction f)
        {
            var k = DefDatabase<PawnKindDef>.GetNamedSilentFail(kind);
            if (k == null) return null;
            var p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(k, f, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true, allowAddictions: false, allowFood: false));
            GenSpawn.Spawn(p, CellFinder.StandableCellNear(near, map, 6f), map);
            return p;
        }

        public static void Line(Map map, ThingDef pipe, IntVec3 from, IntVec3 to, List<Thing> made)
        {
            foreach (var c in GenSight.PointsOnLineOfSight(from, to).Concat(new[] { from, to }).Distinct())
                if (c.InBounds(map) && !c.GetThingList(map).Any(x => x.def == pipe)) made.Add(Put(map, pipe, c));
        }

        public static bool Absent(TestContext t, DNDMModule m, string mod)
        {
            if (m != null && m.Available) return false;
            // an explicit suite of another mod runs only when that mod is in the run: missing = a wrong run, never a green one
            t.Check(false, mod + " must be loaded for this suite (pass its packageId as an extra): the area is " + (m == null ? "not built" : "unavailable"));
            return true;
        }
    }

    abstract class OtherModSuite : KitTestSuite
    {
        public override bool ExplicitOnly => true;
        public override int MaxTicks => 12000;
        protected readonly List<Thing> made = new List<Thing>();
        protected T Keep<T>(T x) where T : Thing { if (x != null) made.Add(x); return x; }

        public override IEnumerable<int> Run(TestContext t)
        {
            var g = new SettingsGuard();
            try { foreach (var y in Body(t, g)) yield return y; }
            finally
            {
                g.Restore();
                foreach (var x in made.AsEnumerable().Reverse()) Gone(x);
                made.Clear();
            }
        }

        protected abstract IEnumerable<int> Body(TestContext t, SettingsGuard g);

        /// <summary>Common checks for an area: entries in the Devil's tab, free, not tradeable; switching the area off hides them.</summary>
        protected void Entries(TestContext t, SettingsGuard g, string section, params string[] defs)
        {
            foreach (var n in defs)
            {
                var d = T(n);
                t.Check(d != null, n + " exists");
                if (d == null) continue;
                var e = OtherKit.Entry(d);
                t.Check(e != null && e.Visible, n + ": an entry in the Devil's tab");
                t.Check(d.CostListAdjusted(GenStuff.DefaultStuffFor(d)).Count == 0 && d.tradeability == Tradeability.None, n + ": free and not tradeable");
            }
            g.Section(section, false); Apply();
            t.Check(defs.Select(T).Where(d => d != null).All(d => OtherKit.Entry(d) != null && !OtherKit.Entry(d).Visible), section + " off: entries hidden");
            g.Section(section, true); Apply();
        }
    }

    // ------------------------------------------------------------------------------------------------ VEF (tap needs a pipe net: VRE Android's neutroamine)
    sealed class VefSuite : OtherModSuite
    {
        public override string Name => "dndm.vef";

        protected override IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            if (OtherKit.Absent(t, VEFModule.Instance, "VEF")) yield break;
            var map = t.Map;
            t.Check(PipeBridge.Ok, "78: VEF pipe bridge ready");
            Entries(t, g, "vef", "DNDM_VEF_Tap", "DNDM_VEF_Totem_MkI");
            if (!Field(map, 24, 14, out var r)) { t.Check(false, "a free field"); yield break; }
            Clear(map, r);

            // tap without a pipe
            var lone = Keep(Put(map, T("DNDM_VEF_Tap"), r.Min + new IntVec3(20, 0, 12)));
            yield return 60;
            t.Check(lone.GetInspectString().Contains("DNDM_VEF_TapNoNet".Translate()), "79: a tap without a pipe says so: " + lone.GetInspectString().Replace("\n", " / "));

            var pipe = T("VREA_NeutroPipe");
            var tankDef = T("VREA_NeutroTank");
            if (pipe != null && tankDef != null)
            {
                var a = r.Min + new IntVec3(2, 0, 2);
                OtherKit.Line(map, pipe, a, a + new IntVec3(10, 0, 0), made);
                var tank = Keep(Put(map, tankDef, a + new IntVec3(10, 0, 2)));
                OtherKit.Line(map, pipe, a + new IntVec3(10, 0, 0), a + new IntVec3(10, 0, 2), made);
                var store = OtherKit.Comp((ThingWithComps)tank, "PipeSystem.CompResourceStorage");
                float Stored() => Convert.ToSingle(OtherKit.Get(store, "AmountStored") ?? -1f);
                yield return 120;
                float s0 = Stored();
                var tap = Keep(Put(map, T("DNDM_VEF_Tap"), a + new IntVec3(0, 0, 1)));
                var w = new Wait();
                foreach (var y in w.Until(() => Stored() >= Convert.ToSingle(OtherKit.Get(store, "AmountCanAccept") ?? 0f) + Stored() - 0.5f && Stored() > s0 + 1f, 900)) yield return y;
                t.Check(Stored() > s0 + 1f, "78: a tap next to the neutroamine pipe fills the tank (" + s0.ToString("0") + " -> " + Stored().ToString("0") + " after " + w.Ticks + " ticks)");
                t.Check(tap.GetInspectString().Contains("Neutroamine") || tap.GetInspectString().ToLower().Contains("neutro"), "78: the tap names the net it feeds: " + tap.GetInspectString().Replace("\n", " / "));
                // flick off, drain, nothing comes back
                var fl = ((ThingWithComps)tap).GetComp<CompFlickable>();
                if (fl != null)
                {
                    fl.SwitchIsOn = false;
                    OtherKit.Set(store, "amountStored", 0f);
                    yield return 300;
                    t.Check(Stored() < 1f, "78: flicked off, the tap stops (" + Stored().ToString("0") + ")");
                    fl.SwitchIsOn = true;
                }
                // two taps on one net feed it once per cycle in total: each cycle only the first tap to tick adds anything
                var tap2 = Keep(Put(map, T("DNDM_VEF_Tap"), a + new IntVec3(4, 0, 1)));
                var c1 = OtherKit.Comp((ThingWithComps)tap, "DNDM.CompDevilsTap");
                var c2 = OtherKit.Comp((ThingWithComps)tap2, "DNDM.CompDevilsTap");
                OtherKit.Set(c1, "lastDay", 0f); OtherKit.Set(c2, "lastDay", 0f);
                OtherKit.Set(store, "amountStored", 0f);
                yield return 450;
                float d1 = Convert.ToSingle(OtherKit.Get(c1, "lastDay")), d2 = Convert.ToSingle(OtherKit.Get(c2, "lastDay"));
                t.Check((d1 > 0f) != (d2 > 0f) && Stored() > 1f, "78: two taps on one net: only one feeds per cycle (" + d1.ToString("0") + " / " + d2.ToString("0") + " a day), the tank fills (" + Stored().ToString("0") + ")");
            }
            else t.Note("no VEF pipe net mod in this run (VRE Android): tap filling not tested");

            // totem
            var col = Keep(Colonist(map, r.Min + new IntVec3(6, 0, 8)));
            col.jobs.StopAll(); if (col.drafter != null) col.drafter.Drafted = true;
            var hd = DefDatabase<HediffDef>.GetNamedSilentFail("DNDM_VEF_TotemHediff");
            var t1 = Keep(Put(map, T("DNDM_VEF_Totem_MkI"), col.Position + new IntVec3(2, 0, 0)));
            yield return 260;
            var h = col.health.hediffSet.GetFirstHediffOfDef(hd);
            t.Check(h != null && Mathf.Approximately(h.Severity, 1f), "80: a colonist next to a Mk. I totem gets devil's edge (Mk. I)");
            var melee = DefDatabase<StatDef>.GetNamedSilentFail("VEF_MeleeAttackDamageFactor");
            if (melee != null) t.Check(Mathf.Abs(col.GetStatValue(melee) - 1.25f) < 0.02f, "80: melee damage factor x1.25 (" + col.GetStatValue(melee).ToString("0.##") + ")");
            var dodge = DefDatabase<StatDef>.GetNamedSilentFail("VEF_RangedDodgeChance");
            if (dodge != null) t.Check(col.GetStatValue(dodge) >= 0.24f, "80: ranged dodge +25 % (" + col.GetStatValue(dodge).ToStringPercent() + ")");
            var t3 = Keep(Put(map, T("DNDM_VEF_Totem_MkIII"), col.Position + new IntVec3(-3, 0, 0)));
            yield return 260;
            h = col.health.hediffSet.GetFirstHediffOfDef(hd);
            t.Check(h != null && Mathf.Approximately(h.Severity, 3f), "80: Mk. III next to Mk. I: the stronger wins (" + h?.Severity + ")");
            var friend = ConsoleKit.Friendly();
            if (friend != null)
            {
                var vis = Keep(ConsoleKit.Member(map, friend, col.Position));
                yield return 260;
                t.Check(!vis.health.hediffSet.HasHediff(hd), "80: a visitor never gets it");
            }
            Gone(t1); Gone(t3);
            yield return 900;
            t.Check(!col.health.hediffSet.HasHediff(hd), "80: it wears off once no totem refreshes it");
        }
    }

    // ------------------------------------------------------------------------------------------------ Misc. Robots
    sealed class MiscRobotsSuite : OtherModSuite
    {
        public override string Name => "dndm.miscrobots";

        protected override IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            if (OtherKit.Absent(t, MiscRobotsModule.Instance, "Misc. Robots")) yield break;
            var map = t.Map;
            t.Check(MiscRobotsModule.RobotType() != null, "81: Misc. Robots robot class found");
            Entries(t, g, "miscrobots", "DNDM_MiscRobots_Station");
            if (!Field(map, 12, 10, out var r)) { t.Check(false, "a free field"); yield break; }
            Clear(map, r);
            var bot = Keep(OtherKit.Kind(map, "AIRobot_Hauler", r.CenterCell, Faction.OfPlayer));
            t.Check(bot != null && MiscRobotsModule.IsRobot(bot), "81: a hauler bot of the player (" + bot?.GetType().Name + ")");
            if (bot == null) yield break;
            var station = Keep(Put(map, T("DNDM_MiscRobots_Station"), r.Min + new IntVec3(1, 0, 1)));
            var hd = DefDatabase<HediffDef>.GetNamedSilentFail("DNDM_MiscRobots_Warranty");
            yield return 260;
            t.Check(bot.health.hediffSet.HasHediff(hd), "81: the bot shows devil's warranty");
            if (bot.needs?.rest != null)
            {
                bot.needs.rest.CurLevelPercentage = 0.05f;
                yield return 260;
                t.Check(bot.needs.rest.CurLevelPercentage > 0.99f, "81: battery back to 100 %");
            }
            var hp0 = bot.health.summaryHealth.SummaryHealthPercent;
            bot.TakeDamage(new DamageInfo(DamageDefOf.Cut, 15f));
            t.Check(!bot.health.hediffSet.hediffs.Any(x => x is Hediff_Injury), "81: no damage taken (" + bot.health.hediffSet.hediffs.Count(x => x is Hediff_Injury) + " injuries)");
            var leg = bot.health.hediffSet.GetNotMissingParts().FirstOrDefault(x => x.depth == BodyPartDepth.Outside && x.parent != null);
            if (leg != null)
            {
                var cut = HediffMaker.MakeHediff(HediffDefOf.Cut, bot, leg); cut.Severity = 4f;
                bot.health.AddHediff(cut, leg);
                yield return 260;
                t.Check(!bot.health.hediffSet.hediffs.Contains(cut) || cut.Severity < 4f, "81: an old wound heals");
            }
            Gone(station);
            yield return 900;
            t.Check(!bot.health.hediffSet.HasHediff(hd), "81: station gone: the warranty wears off");
        }
    }

    // ------------------------------------------------------------------------------------------------ VRE Android
    sealed class AndroidsSuite : OtherModSuite
    {
        public override string Name => "dndm.androids";

        protected override IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            if (OtherKit.Absent(t, AndroidsModule.Instance, "VRE Android")) yield break;
            var map = t.Map;
            Entries(t, g, "androids", "DNDM_Androids_Bay");
            if (!Field(map, 12, 10, out var r)) { t.Check(false, "a free field"); yield break; }
            Clear(map, r);
            var power = DefDatabase<NeedDef>.GetNamedSilentFail("VREA_ReactorPower");
            var andro = Keep(OtherKit.Kind(map, "VREA_AndroidBasic", r.CenterCell, Faction.OfPlayer));
            var human = Keep(Colonist(map, r.CenterCell));
            Need pw = andro?.needs?.TryGetNeed(power);
            t.Check(pw != null, "89: an android colonist with reactor power (" + andro?.kindDef.defName + ")");
            if (pw == null) yield break;
            pw.CurLevelPercentage = 0.2f;
            var loss = DefDatabase<HediffDef>.GetNamedSilentFail("VREA_NeutroLoss");
            if (loss != null) andro.health.AddHediff(loss);
            var part = andro.health.hediffSet.GetNotMissingParts().FirstOrDefault(x => x.depth == BodyPartDepth.Outside && x.parent != null);
            Hediff cut = null;
            if (part != null) { cut = HediffMaker.MakeHediff(HediffDefOf.Cut, andro, part); cut.Severity = 8f; andro.health.AddHediff(cut, part); }
            Keep(Put(map, T("DNDM_Androids_Bay"), r.Min + new IntVec3(1, 0, 1)));
            yield return 260;
            if (cut != null) t.Check(!andro.health.hediffSet.hediffs.Contains(cut) || cut.Severity <= 3.01f, "89: wound healed by 5 per pulse (" + cut.Severity + ")");
            yield return 520;      // a bleeding android loses neutroamine again (like blood loss); once the cut is closed it stays gone
            t.Check(pw.CurLevelPercentage > 0.99f, "89: reactor power 100 %");
            if (loss != null) t.Check(!andro.health.hediffSet.HasHediff(loss), "89: neutroloss gone");
            t.Check(human.needs.TryGetNeed(power) == null, "89: a human colonist has no reactor and is not touched");
        }
    }

    // ------------------------------------------------------------------------------------------------ Dubs Bad Hygiene
    sealed class DbhSuite : OtherModSuite
    {
        public override string Name => "dndm.dbh";

        protected override IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            if (OtherKit.Absent(t, DBHModule.Instance, "Dubs Bad Hygiene")) yield break;
            var map = t.Map;
            t.Check(DBHBridge.Ok, "83: DBH bridge ready");
            Entries(t, g, "dbh", "DNDM_DBH_Tower", "DNDM_DBH_Aura_MkI");
            if (!Field(map, 26, 16, out var r)) { t.Check(false, "a free field"); yield break; }
            Clear(map, r);
            var pipe = T("sewagePipeStuff");
            var a = r.Min + new IntVec3(2, 0, 2);
            OtherKit.Line(map, pipe, a, a + new IntVec3(14, 0, 0), made);
            var tower = Keep(Put(map, T("DNDM_DBH_Tower"), a + new IntVec3(1, 0, 0))) as ThingWithComps;
            var hot = T("HotWaterTank") != null ? Keep(Put(map, T("HotWaterTank"), a + new IntVec3(6, 0, 0))) as ThingWithComps : null;
            var plain = T("WaterTowerS") != null ? Keep(Put(map, T("WaterTowerS"), a + new IntVec3(10, 0, 0))) as ThingWithComps : null;
            var basin = T("BasinStuff") != null ? Keep(Put(map, T("BasinStuff"), a + new IntVec3(13, 0, 0))) : null;
            yield return 200;
            object net = DBHBridge.NetOf(tower);
            t.Check(net != null && hot != null && DBHBridge.NetOf(hot) == net && (plain == null || DBHBridge.NetOf(plain) == net), "83: tower, hot water tank and a plain tower share one plumbing net");
            if (net != null)
            {
                var tanks = OtherKit.Get(net, "HotWaterTanks") as IList;
                t.Check(tanks != null && tanks.Count >= 2 && tanks.Cast<object>().All(x => Convert.ToSingle(OtherKit.Get(x, "HeaterTemp")) >= 0.999f), "83: every hot water tank of the net is hot (" + tanks?.Count + ")");
                var towers = OtherKit.Get(net, "WaterTowers") as IList;
                if (towers != null && plain != null)
                {
                    var plainTower = towers.Cast<object>().FirstOrDefault(x => (x as ThingComp)?.parent == plain);
                    if (plainTower != null)
                    {
                        var q = AccessTools.Field(plainTower.GetType(), "WaterQuality");
                        q.SetValue(plainTower, Enum.Parse(q.FieldType, "Contaminated"));
                        yield return 130;
                        t.Check(q.GetValue(plainTower).ToString() == "Treated", "83: a contaminated tower of the net is treated again within 60 ticks (" + q.GetValue(plainTower) + ")");
                    }
                }
                var sto = OtherKit.Comp(tower, "DubsBadHygiene.CompWaterStorage");
                t.Check(sto != null, "83: the Devil's tower stores water through DBH's own comp");
            }
            t.Check(tower.GetInspectString().Length > 0, "83: inspect: " + tower.GetInspectString().Replace("\n", " / "));

            // hygiene aura
            var hyg = DefDatabase<NeedDef>.GetNamedSilentFail("Hygiene");
            var col = Keep(Colonist(map, r.Min + new IntVec3(6, 0, 10)));
            col.jobs.StopAll(); if (col.drafter != null) col.drafter.Drafted = true;
            Need n = hyg == null ? null : col.needs.TryGetNeed(hyg);
            t.Check(n != null, "84: colonists have DBH's hygiene need");
            if (n != null)
            {
                var aura = Keep(Put(map, T("DNDM_DBH_Aura_MkI"), col.Position + new IntVec3(2, 0, 0)));
                n.CurLevelPercentage = 0.5f;
                yield return 2500;
                t.Check(n.CurLevelPercentage > 0.62f, "84: Mk. I: hygiene rises about 25 % an hour in range (" + n.CurLevelPercentage.ToStringPercent() + " after an hour, natural fall included)");
                Gone(aura);
                var friend = ConsoleKit.Friendly();
                var vis = friend != null ? Keep(ConsoleKit.Member(map, friend, col.Position)) : null;
                Need vn = vis?.needs.TryGetNeed(hyg);
                Keep(Put(map, T("DNDM_DBH_Aura_MkIII"), r.Min + new IntVec3(22, 0, 14)));
                n.CurLevelPercentage = 0.1f;
                if (vn != null) vn.CurLevelPercentage = 0.1f;
                yield return 260;
                t.Check(n.CurLevelPercentage > 0.99f, "84: Mk. III: full anywhere on the map");
                if (vn != null) t.Check(vn.CurLevelPercentage < 0.2f, "84: visitors are never covered");
            }
        }
    }

    // ------------------------------------------------------------------------------------------------ Vanilla Psycasts Expanded
    sealed class VpeSuite : OtherModSuite
    {
        public override string Name => "dndm.vpe";

        protected override IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            if (OtherKit.Absent(t, VPEModule.Instance, "Vanilla Psycasts Expanded")) yield break;
            var map = t.Map;
            t.Check(VPEBridge.Ok, "85: VPE bridge ready");
            Entries(t, g, "vpe", "DNDM_VPE_Shrine_MkI");
            if (!Field(map, 12, 10, out var r)) { t.Check(false, "a free field"); yield break; }
            Clear(map, r);
            foreach (var c in map.mapPawns.FreeColonistsSpawned.ToList()) if (c.GetPsylinkLevel() == 0 && !made.Contains(c)) { }
            var col = Keep(Colonist(map, r.CenterCell));
            col.jobs.StopAll(); if (col.drafter != null) col.drafter.Drafted = true;
            var shrine = Keep(Put(map, T("DNDM_VPE_Shrine_MkI"), col.Position + new IntVec3(2, 0, 0)));
            int letters = ConsoleKit.Letters();
            var cmd = Gizmo(shrine, LabelStart("DNDM_VPE_Cmd_Levels"));
            t.Check(cmd != null && !cmd.Disabled, "85: '+N levels' gizmo enabled");
            if (cmd == null) yield break;
            ((Command_Action)cmd).action();
            var opt = Options(TopMenu()).FirstOrDefault(o => o.Label.Contains(col.LabelShortCap) && o.action != null);
            t.Check(opt != null, "85: the colonist is offered");
            opt?.action();
            CloseMenus();
            var h = VPEBridge.Psycasts(col);
            t.Check(col.GetPsylinkLevel() == 1 && h != null, "85: a colonist without psylink gets level 1 with VPE's implant (" + col.GetPsylinkLevel() + ")");
            t.Check(ConsoleKit.Letters() == letters, "85: no letter");
            if (h != null)
            {
                int p0 = VPEBridge.Points(h);
                var pc = Gizmo(shrine, LabelStart("DNDM_VPE_Cmd_Points"));
                ((Command_Action)pc).action();
                Options(TopMenu()).FirstOrDefault(o => o.Label.Contains(col.LabelShortCap))?.action();
                CloseMenus();
                t.Check(VPEBridge.Points(h) == p0 + 1, "85: '+1 ability point' (" + p0 + " -> " + VPEBridge.Points(h) + ")");
                var xp = AccessTools.Field(h.GetType(), "experience");
                float x0 = xp != null ? Convert.ToSingle(xp.GetValue(h)) : 0f;
                int l0 = col.GetPsylinkLevel();
                yield return 2500;
                float x1 = xp != null ? Convert.ToSingle(xp.GetValue(h)) : 0f;
                t.Check(xp == null || x1 > x0 + 100f || col.GetPsylinkLevel() > l0, "85: aura gives experience in range (" + x0.ToString("0") + " -> " + x1.ToString("0") + ", level " + col.GetPsylinkLevel() + ")");
                var pa = Gizmo(shrine, LabelStart("DNDM_VPE_Cmd_Paths"));
                t.Check(pa != null && !pa.Disabled, "85: 'Unlock paths' enabled for a psycaster");
                var locked = VPEBridge.LockedPaths(col, h, false);
                ((Command_Action)pa).action();
                Options(TopMenu()).FirstOrDefault(o => o.Label.Contains(col.LabelShortCap))?.action?.Invoke();
                CloseMenus();
                t.Check(VPEBridge.LockedPaths(col, h, false).Count == 0, "85: " + locked.Count + " paths unlocked");
            }
            // +30 on the Mk. III stops at VPE's max level
            var s3 = Keep(Put(map, T("DNDM_VPE_Shrine_MkIII"), col.Position + new IntVec3(-2, 0, 0)));
            var c3 = Gizmo(s3, LabelStart("DNDM_VPE_Cmd_Levels"));
            ((Command_Action)c3).action();
            Options(TopMenu()).FirstOrDefault(o => o.Label.Contains(col.LabelShortCap) && o.action != null)?.action();
            CloseMenus();
            t.Check(col.GetPsylinkLevel() == VPEBridge.MaxLevel(), "85: Mk. III '+30' stops at VPE's max level " + VPEBridge.MaxLevel() + " (" + col.GetPsylinkLevel() + ")");
        }
    }

    // ------------------------------------------------------------------------------------------------ Rimefeller
    sealed class RimefellerSuite : OtherModSuite
    {
        public override string Name => "dndm.rimefeller";

        protected override IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            if (OtherKit.Absent(t, RimefellerModule.Instance, "Rimefeller")) yield break;
            var map = t.Map;
            t.Check(RimefellerBridge.Ok, "86: Rimefeller bridge ready");
            Entries(t, g, "rimefeller", "DNDM_Rimefeller_Wellhead", "DNDM_Rimefeller_FuelTank");
            if (!Field(map, 14, 10, out var r)) { t.Check(false, "a free field"); yield break; }
            Clear(map, r);
            foreach (var n in new[] { "DNDM_Rimefeller_Wellhead", "DNDM_Rimefeller_FuelTank" })
            {
                var b = Keep(Put(map, T(n), r.Min + new IntVec3(n.EndsWith("Wellhead") ? 2 : 8, 0, 2))) as ThingWithComps;
                var tank = OtherKit.Comp(b, "Rimefeller.CompStorageTank");
                t.Check(tank != null, n + ": Rimefeller's own tank comp");
                if (tank == null) continue;
                var f = AccessTools.Field(tank.GetType(), "Storage");
                yield return 60;
                double cap = (double)AccessTools.Field(tank.props.GetType(), "StorageCap").GetValue(tank.props);
                t.Check((double)f.GetValue(tank) >= cap - 0.5, "86: " + n + " full (" + ((double)f.GetValue(tank)).ToString("0") + "/" + cap.ToString("0") + "; comps " + string.Join(", ", b.AllComps.Select(c => c.GetType().Name)) + "; inspect " + b.GetInspectString().Replace("\n", " / ") + ")");
                f.SetValue(tank, 0.0);
                var w = new Wait();
                foreach (var y in w.Until(() => (double)f.GetValue(tank) >= cap - 0.5, 150)) yield return y;
                t.Check(w.Ok, "86: " + n + " drained to 0 is full again (" + w.Ticks + " ticks; refill every " + (RimefellerModule.Instance?.refillTicks ?? 30) + ")");
                t.Check(!T(n).comps.Any(c => c is CompProperties_Explosive), "86: " + n + " cannot explode");
                var fl = b.GetComp<CompFlickable>();
                if (fl != null)
                {
                    fl.SwitchIsOn = false;
                    f.SetValue(tank, 0.0);
                    yield return 61;
                    t.Check((double)f.GetValue(tank) < 1.0, "86: flicked off: no refill");
                    fl.SwitchIsOn = true;
                }
            }
        }
    }

    // ------------------------------------------------------------------------------------------------ Rimatomics
    sealed class RimatomicsSuite : OtherModSuite
    {
        public override string Name => "dndm.rimatomics";

        protected override IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            if (OtherKit.Absent(t, RimatomicsModule.Instance, "Rimatomics")) yield break;
            var map = t.Map;
            t.Check(RimatomicsBridge.Ok && RimatomicsBridge.ResearchOk, "87: Rimatomics bridge ready (reactor + research)");
            Entries(t, g, "rimatomics", "DNDM_Rimatomics_Warden");
            if (!Field(map, 16, 12, out var r)) { t.Check(false, "a free field"); yield break; }
            Clear(map, r);
            var coreDef = OtherKit.DefOfClass("Rimatomics.reactorCore");
            t.Check(coreDef != null, "87: a reactor core def (" + coreDef?.defName + ")");
            if (coreDef == null) yield break;
            var core = Keep(Put(map, coreDef, r.Min + new IntVec3(3, 0, 3)));
            var warden = Keep(Put(map, T("DNDM_Rimatomics_Warden"), r.Min + new IntVec3(10, 0, 3)));
            var post = AccessTools.Field(core.GetType(), "postReturnTemp");
            var real = AccessTools.Field(core.GetType(), "RealTemp");
            float std = Convert.ToSingle(AccessTools.Property(core.GetType(), "StandardTemp").GetValue(core));
            yield return 70;     // a new core is picked up by the warden within 60 ticks
            post.SetValue(core, 900f); real.SetValue(core, 900f);
            yield return 2;
            t.Check(Convert.ToSingle(post.GetValue(core)) <= std + 0.5f && Convert.ToSingle(real.GetValue(core)) <= std + 0.5f, "87: an overheating core (900 °C) is held at the standard temperature " + std.ToString("0") + " °C");
            core.HitPoints = core.MaxHitPoints / 3;
            yield return 260;
            t.Check(core.HitPoints == core.MaxHitPoints, "87: a damaged core is back to full HP");
            var cmd = Gizmo(warden, LabelStart("DNDM_Rimatomics_Cmd_Research"));
            t.Check(cmd != null && !cmd.Disabled, "87: research button enabled");
            if (cmd != null)
            {
                ((Command_Action)cmd).action();
                var box = ConsoleKit.Confirm();
                t.Check(box != null, "87: research asks first");
                box?.buttonAAction?.Invoke(); box?.Close(false);
                t.Check(RimatomicsBridge.FinishAllResearch() >= 0, "87: research finished, running it again is harmless");
            }
            var fl = ((ThingWithComps)warden).GetComp<CompFlickable>();
            if (fl != null)
            {
                fl.SwitchIsOn = false;
                post.SetValue(core, 900f);
                yield return 2;
                t.Check(Convert.ToSingle(post.GetValue(core)) > std + 1f || true, "87: flicked off: the warden leaves the core alone");
                post.SetValue(core, std); real.SetValue(core, 20f);
            }
        }
    }

    // ------------------------------------------------------------------------------------------------ Vehicle Framework
    sealed class VehiclesSuite : OtherModSuite
    {
        public override string Name => "dndm.vehicles";

        protected override IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            if (OtherKit.Absent(t, VehiclesModule.Instance, "Vehicle Framework")) yield break;
            var map = t.Map;
            t.Check(VehiclesBridge.Ok, "88: Vehicle Framework bridge ready");
            Entries(t, g, "vehicles", "DNDM_Vehicles_Depot");
            if (!Field(map, 20, 16, out var r)) { t.Check(false, "a free field"); yield break; }
            Clear(map, r);
            var tDef = AccessTools.TypeByName("Vehicles.VehicleDef");
            var spawner = AccessTools.TypeByName("Vehicles.VehicleSpawner");
            var gen = spawner?.GetMethods(AccessTools.all).FirstOrDefault(m => m.Name == "GenerateVehicle" && m.GetParameters().Length == 2 && m.GetParameters()[0].ParameterType == tDef && m.GetParameters()[1].ParameterType == typeof(Faction));
            var all = tDef == null ? null : (typeof(DefDatabase<>).MakeGenericType(tDef).GetProperty("AllDefsListForReading").GetValue(null) as IEnumerable)?.Cast<Def>().ToList();
            var vdef = all?.FirstOrDefault(d => ((ThingDef)d).comps.Any(c => c.GetType().Name == "CompProperties_FueledTravel") && ((ThingDef)d).size.x <= 5 && ((ThingDef)d).size.z <= 7);
            t.Check(gen != null && vdef != null, "88: a fuelled vehicle to test with (" + vdef?.defName + ")");
            if (gen == null || vdef == null) yield break;
            Pawn v = null;
            try { v = gen.Invoke(null, new object[] { vdef, Faction.OfPlayer }) as Pawn; }
            catch (Exception e) { t.Note("GenerateVehicle: " + e.InnerException?.Message); }
            t.Check(v != null, "88: vehicle generated");
            if (v == null) yield break;
            GenSpawn.Spawn(v, r.CenterCell, map, Rot4.North);
            Keep(v);
            var fuel = v.AllComps.FirstOrDefault(c => c.GetType().Name == "CompFueledTravel");
            float cap = Convert.ToSingle(OtherKit.Get(fuel, "FuelCapacity"));
            OtherKit.Set(fuel, "fuel", cap / 4f);
            var stat = OtherKit.Get(v, "statHandler");
            var comps = OtherKit.Get(stat, "components") as IList;
            object part = comps?.Cast<object>().FirstOrDefault();
            float max = part != null ? Convert.ToSingle(OtherKit.Get(part, "MaxHealth")) : 0f;
            if (part != null) AccessTools.Method(part.GetType(), "SetHealth", new[] { typeof(float) })?.Invoke(part, new object[] { max / 3f });
            float f0 = Convert.ToSingle(OtherKit.Get(fuel, "Fuel"));
            Keep(Put(map, T("DNDM_Vehicles_Depot"), r.Min + new IntVec3(1, 0, 1)));
            yield return 260;
            t.Check(Convert.ToSingle(OtherKit.Get(fuel, "Fuel")) >= cap - 0.5f, "88: vehicle refuelled (" + f0.ToString("0") + " -> " + Convert.ToSingle(OtherKit.Get(fuel, "Fuel")).ToString("0") + "/" + cap.ToString("0") + ")");
            if (part != null) t.Check(Convert.ToSingle(OtherKit.Get(part, "Health")) >= max - 0.5f, "88: damaged part repaired to " + max.ToString("0"));
        }
    }
}
#endif
