using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// "Devil's things for Vanilla Psycasts Expanded" (area id "VPE", only when VPE is active; defs in Areas/VPE, LoadFolders
    /// IfModActive="VanillaExpanded.VPsycastsE").
    /// One family: Devil's Psycaster Shrine Mk. I-III. It is deliberately not the Royalty area's Devil's Psylink Font (that one
    /// removes neural heat, adds psyfocus and gives +1 vanilla psylink level). The shrine works on what only VPE has:
    /// psycaster experience (aura), psycaster levels beyond 6, ability points and psycaster paths.
    /// Levels go through vanilla <c>PawnUtility.ChangePsylinkLevel</c> (VPE's own prefix turns that into a VPE level with a
    /// point); experience, points and paths through <see cref="VPEBridge"/> (guarded reflection, one log line if missing).
    /// Verified against VPE 1.7 (Workshop 2842502659, updated 2026-10-15; VanillaPsycastsExpanded.dll decompiled).
    /// </summary>
    public sealed class VPEModule : DNDMModule
    {
        public const string PackageId = "VanillaExpanded.VPsycastsE";
        public static VPEModule Instance;

        public override string Id => "VPE";
        public override int Order => 1130;
        public override bool Available => OtherMods.Active(PackageId);
        public override int ArchitectSection => OtherMods.Section;

        // ---------------- settings ----------------
        /// <summary>The shrine's experience aura (off = only the buttons work).</summary>
        public bool xpAura = true;
        /// <summary>"Unlock every path" also unlocks paths whose requirement (meme, gene, backstory, focus, mechanitor) the pawn does not meet.</summary>
        public bool pathsIgnoreRequirements = false;
        /// <summary>VPE's "psylink gained" letter for levels the shrine hands out.</summary>
        public bool levelLetters = false;

        public VPEModule() { Instance = this; }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref xpAura, "VPE_xpAura", true);
            Scribe_Values.Look(ref pathsIgnoreRequirements, "VPE_pathsIgnoreRequirements", false);
            Scribe_Values.Look(ref levelLetters, "VPE_levelLetters", false);
        }

        public override void OnDefsLoaded() => VPEBridge.Init();
    }

    /// <summary>
    /// Guarded reflection into VPE 1.7: hediff def <c>VPE_PsycastAbilityImplant</c> (class
    /// <c>VanillaPsycastsExpanded.Hediff_PsycastAbilities</c>: fields <c>points</c> int, <c>unlockedPaths</c>
    /// List&lt;PsycasterPathDef&gt;, method <c>GainExperience(float, bool)</c>), <c>PsycasterPathDef.CanPawnUnlock(Pawn)</c>,
    /// <c>PsycastsMod.Settings.maxLevel</c>.
    /// </summary>
    public static class VPEBridge
    {
        public static bool Ok { get; private set; }
        public static HediffDef Implant;
        static Type tPath;
        static FieldInfo fPoints, fPaths, fSettings, fMaxLevel;
        static MethodInfo mGainXp, mCanUnlock;
        static List<Def> paths;

        public static void Init()
        {
            try
            {
                Implant = DefDatabase<HediffDef>.GetNamedSilentFail("VPE_PsycastAbilityImplant");
                var tAbil = AccessTools.TypeByName("VanillaPsycastsExpanded.Hediff_PsycastAbilities");
                tPath = AccessTools.TypeByName("VanillaPsycastsExpanded.PsycasterPathDef");
                var tMod = AccessTools.TypeByName("VanillaPsycastsExpanded.PsycastsMod");
                var tSet = AccessTools.TypeByName("VanillaPsycastsExpanded.PsycastSettings");
                if (Implant == null || tAbil == null || tPath == null || tMod == null || tSet == null) { Fail("types or VPE_PsycastAbilityImplant not found"); return; }
                fPoints = AccessTools.Field(tAbil, "points");
                fPaths = AccessTools.Field(tAbil, "unlockedPaths");
                mGainXp = AccessTools.Method(tAbil, "GainExperience", new[] { typeof(float), typeof(bool) });
                mCanUnlock = AccessTools.Method(tPath, "CanPawnUnlock", new[] { typeof(Pawn) });
                fSettings = AccessTools.Field(tMod, "Settings");
                fMaxLevel = AccessTools.Field(tSet, "maxLevel");
                if (fPoints == null || fPaths == null || mGainXp == null || mCanUnlock == null || fSettings == null || fMaxLevel == null) { Fail("members not found"); return; }
                var all = typeof(DefDatabase<>).MakeGenericType(tPath).GetProperty("AllDefsListForReading")?.GetValue(null) as IEnumerable;
                paths = all?.Cast<Def>().ToList() ?? new List<Def>();
                Ok = true;
                DNDMLog.Msg("Vanilla Psycasts Expanded bridge ready (Devil's Psycaster Shrine, " + paths.Count + " paths).");
            }
            catch (Exception e) { Fail(e.Message); }
        }

        static void Fail(string why)
        {
            Ok = false;
            OtherMods.Once("vpebridge", "Vanilla Psycasts Expanded not reachable (" + why + "); Devil's Psycaster Shrines stay idle. Probably a VPE update: tell the author.");
        }

        public static Hediff Psycasts(Pawn p) => Implant == null ? null : p?.health?.hediffSet?.GetFirstHediffOfDef(Implant);

        public static int MaxLevel()
        {
            try { var s = fSettings.GetValue(null); return s == null ? 30 : (int)fMaxLevel.GetValue(s); }
            catch (Exception) { return 30; }
        }

        public static void GainXp(Hediff h, float xp) => mGainXp.Invoke(h, new object[] { xp, false });

        public static int Points(Hediff h) => (int)fPoints.GetValue(h);

        public static void AddPoints(Hediff h, int n) => fPoints.SetValue(h, Points(h) + n);

        /// <summary>Paths the pawn has not unlocked yet (and may unlock, unless <paramref name="ignoreRequirements"/>).</summary>
        public static List<Def> LockedPaths(Pawn p, Hediff h, bool ignoreRequirements)
        {
            var have = fPaths.GetValue(h) as IList;
            var res = new List<Def>();
            if (have == null) return res;
            foreach (var d in paths)
            {
                if (have.Contains(d)) continue;
                bool ok;
                try { ok = ignoreRequirements || (bool)mCanUnlock.Invoke(d, new object[] { p }); } catch (Exception) { ok = false; }
                if (ok) res.Add(d);
            }
            return res;
        }

        public static void Unlock(Hediff h, List<Def> list)
        {
            if (!(fPaths.GetValue(h) is IList have)) return;
            foreach (var d in list) if (!have.Contains(d)) have.Add(d);
        }
    }

    /// <summary>
    /// Devil's Psycaster Shrine Mk. I-III. Aura: every 250 ticks psycasters of the player in <see cref="radius"/> (0 = whole
    /// map) gain <see cref="xpPerHour"/> / 10 psycaster experience (VPE turns experience into levels and points itself).
    /// Buttons: "Grant levels" (+<see cref="levels"/> levels, capped at VPE's max level setting; a pawn without psylink gets
    /// one first), "Grant points" (+<see cref="points"/> ability points), "Unlock paths" (every psycaster path the pawn may
    /// learn, no psytrainer needed).
    /// </summary>
    public class CompProperties_DevilsPsycasterShrine : CompProperties
    {
        public float radius = 9.9f;
        public float xpPerHour = 250f;
        public int levels = 1;
        public int points = 1;
        public CompProperties_DevilsPsycasterShrine() { compClass = typeof(CompDevilsPsycasterShrine); }
    }

    public class CompDevilsPsycasterShrine : ThingComp
    {
        int lastCount;
        public CompProperties_DevilsPsycasterShrine Props => (CompProperties_DevilsPsycasterShrine)props;
        bool SwitchedOn => parent.TryGetComp<CompFlickable>()?.SwitchIsOn ?? true;

        public override void CompTickRare()
        {
            base.CompTickRare();
            var m = VPEModule.Instance;
            if (!parent.Spawned || !VPEBridge.Ok || !SwitchedOn || (m != null && !m.xpAura) || Props.xpPerHour <= 0f) return;
            float xp = Props.xpPerHour * 250f / 2500f;
            int n = 0;
            foreach (var p in FaithUtil.PlayerPawns(parent.Map))
            {
                if (!FaithUtil.InRange(parent, p.Position, Props.radius)) continue;
                var h = VPEBridge.Psycasts(p);
                if (h == null) continue;
                n++;
                try { VPEBridge.GainXp(h, xp); }
                catch (Exception e) { OtherMods.Once("vpexp", "Devil's Psycaster Shrine could not give experience: " + e.Message); }
            }
            lastCount = n;
        }

        List<Pawn> Candidates() => FaithUtil.PlayerPawns(parent.Map).Where(p => p.RaceProps.Humanlike && p.health?.hediffSet?.GetBrain() != null).ToList();

        static int Level(Pawn p) => p.GetPsylinkLevel();

        void GrantLevels(Pawn p)
        {
            bool letter = VPEModule.Instance?.levelLetters ?? false;
            int max = VPEBridge.MaxLevel();
            int want = Mathf.Min(max, Level(p) + Props.levels);
            try
            {
                for (int guard = 0; Level(p) < want && guard < 200; guard++)
                {
                    int before = Level(p);
                    p.ChangePsylinkLevel(1, letter);
                    if (Level(p) <= before) break;  // something capped the level: stop, do not keep adding points
                }
            }
            catch (Exception e) { OtherMods.Once("vpelevel", "Devil's Psycaster Shrine could not raise the psycaster level: " + e.Message); }
            Messages.Message("DNDM_VPE_Msg_Levels".Translate(p.LabelShortCap, Level(p)), p, MessageTypeDefOf.PositiveEvent, false);
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (parent.Faction != Faction.OfPlayer || !parent.Spawned) yield break;
            var pawns = Candidates();
            int max = VPEBridge.MaxLevel();

            var lv = FaithUtil.Cmd(parent, "DNDM_VPE_Cmd_Levels", () =>
            {
                var opts = new List<FloatMenuOption>();
                foreach (var p in pawns)
                {
                    var pp = p;
                    int l = Level(pp);
                    string label = "DNDM_VPE_Opt_Level".Translate(pp.LabelShortCap, l, Mathf.Min(max, l + Props.levels)).Resolve();
                    opts.Add(l >= max ? new FloatMenuOption(label + " (" + "DNDM_VPE_Off_Max".Translate(max).Resolve() + ")", null) : new FloatMenuOption(label, () => GrantLevels(pp)));
                }
                Find.WindowStack.Add(new FloatMenu(opts));
            }, Props.levels);
            if (!VPEBridge.Ok) lv.Disable("DNDM_VPE_NoBridge".Translate());
            else if (pawns.Count == 0) lv.Disable("DNDM_VPE_Off_NoColonist".Translate());
            yield return lv;

            var casters = pawns.Where(p => VPEBridge.Psycasts(p) != null).ToList();
            var pt = FaithUtil.Cmd(parent, "DNDM_VPE_Cmd_Points", () =>
            {
                var opts = new List<FloatMenuOption>();
                foreach (var p in casters)
                {
                    var pp = p;
                    var h = VPEBridge.Psycasts(pp);
                    opts.Add(new FloatMenuOption("DNDM_VPE_Opt_Points".Translate(pp.LabelShortCap, VPEBridge.Points(h)).Resolve(), () =>
                    {
                        var hh = VPEBridge.Psycasts(pp);
                        if (hh == null) return;
                        try { VPEBridge.AddPoints(hh, Props.points); }
                        catch (Exception e) { OtherMods.Once("vpepoints", "Devil's Psycaster Shrine could not add points: " + e.Message); }
                    }));
                }
                Find.WindowStack.Add(new FloatMenu(opts));
            }, Props.points);
            if (!VPEBridge.Ok) pt.Disable("DNDM_VPE_NoBridge".Translate());
            else if (casters.Count == 0) pt.Disable("DNDM_VPE_Off_NoCaster".Translate());
            yield return pt;

            bool ignore = VPEModule.Instance?.pathsIgnoreRequirements ?? false;
            var pa = FaithUtil.Cmd(parent, "DNDM_VPE_Cmd_Paths", () =>
            {
                var opts = new List<FloatMenuOption>();
                foreach (var p in casters)
                {
                    var pp = p;
                    var h = VPEBridge.Psycasts(pp);
                    var locked = VPEBridge.LockedPaths(pp, h, ignore);
                    string label = "DNDM_VPE_Opt_Paths".Translate(pp.LabelShortCap, locked.Count).Resolve();
                    if (locked.Count == 0) opts.Add(new FloatMenuOption(label, null));
                    else opts.Add(new FloatMenuOption(label, () =>
                    {
                        try { VPEBridge.Unlock(h, locked); }
                        catch (Exception e) { OtherMods.Once("vpepaths", "Devil's Psycaster Shrine could not unlock paths: " + e.Message); }
                        Messages.Message("DNDM_VPE_Msg_Paths".Translate(pp.LabelShortCap, string.Join(", ", locked.Select(d => d.LabelCap.ToString()))), pp, MessageTypeDefOf.PositiveEvent, false);
                    }));
                }
                Find.WindowStack.Add(new FloatMenu(opts));
            });
            if (!VPEBridge.Ok) pa.Disable("DNDM_VPE_NoBridge".Translate());
            else if (casters.Count == 0) pa.Disable("DNDM_VPE_Off_NoCaster".Translate());
            yield return pa;
        }

        public override string CompInspectStringExtra()
        {
            if (!VPEBridge.Ok) return "DNDM_VPE_NoBridge".Translate();
            bool aura = VPEModule.Instance?.xpAura ?? true;
            if (!aura) return "DNDM_VPE_AuraOff".Translate();
            return "DNDM_VPE_Status".Translate(Props.xpPerHour.ToString("0"), FaithUtil.RadiusText(Props.radius), lastCount);
        }
    }
}
