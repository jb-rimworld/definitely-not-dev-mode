using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace DNDM
{
    /// <summary>
    /// Devil's Mechs (area Genes, family MechCore, Biotech). A mech made by the Devil's Gestator with a Devil's Core (hediff
    /// DNDM_Mechs_DevilsCore, severity = Mk. 1..3) belongs to the player without any mechanitor: no bandwidth, draftable, takes
    /// orders anywhere on the map, works (Work mode), fights, never goes feral. The core's stage (built from the settings) makes it
    /// invincible, energy-free and faster. Without a core every mech behaves as in vanilla; a mech with core AND an overseer keeps
    /// its mechanitor's rules (control group, work mode, range), only the stage applies.
    /// Five postfixes make the "no overseer" case work, all of them first ask the cheap <see cref="Has"/> (a hediff list of a
    /// handful of entries), so ordinary pawns pay one reference compare.
    /// </summary>
    public static class DevilsCore
    {
        public static HediffDef Def;
        /// <summary>Bumped by <see cref="GenesModule.Apply"/>: every core rebuilds its stage from the settings.</summary>
        public static int Version;

        static int worksStamp = -999999;
        static bool works;

        /// <summary>The family works (on, or off with standing things kept working). Cached for 60 ticks: asked from hot getters.</summary>
        public static bool Works
        {
            get
            {
                int now = Current.Game?.tickManager?.TicksGame ?? 0;
                if (now - worksStamp >= 60 || now < worksStamp)
                {
                    worksStamp = now;
                    works = GenesModule.Instance != null && GenesModule.FamWorks(GenesModule.Fam.MechCore);
                }
                return works;
            }
        }

        /// <summary>Settings changed: stages rebuild, and every Devil's mech on a map rebuilds its allowed work types.</summary>
        public static void Reset()
        {
            worksStamp = -999999;
            Version++;
            if (Def == null || Current.ProgramState != ProgramState.Playing || Find.Maps == null) return;
            foreach (var map in Find.Maps)
                foreach (var p in map.mapPawns.SpawnedColonyMechs)
                    if (Has(p)) RefreshWork(p);
        }

        public static bool Has(Pawn p) => Def != null && p?.health?.hediffSet != null && p.health.hediffSet.HasHediff(Def);

        /// <summary>A Devil's mech without an overseer whose core works right now: the case the patches open up.</summary>
        public static bool Free(Pawn p) => Has(p) && Works && p.GetOverseer() == null;

        static List<WorkTypeDef> mechWork;

        /// <summary>
        /// "Every job a mech can do": the work types any Biotech-style mech race (one with an overseer comp) is built for,
        /// vanilla, DLC and mods. Jobs no mech race does (research, art, warden, handling) stay off: mechs have no social or
        /// learning trackers for them.
        /// </summary>
        public static List<WorkTypeDef> MechWork
        {
            get
            {
                if (mechWork != null) return mechWork;
                mechWork = new List<WorkTypeDef>();
                foreach (var d in DefDatabase<ThingDef>.AllDefsListForReading)
                {
                    if (d.race == null || !d.race.IsMechanoid || d.race.mechEnabledWorkTypes == null || d.GetCompProperties<CompProperties_OverseerSubject>() == null) continue;
                    foreach (var w in d.race.mechEnabledWorkTypes) if (w != null && !mechWork.Contains(w)) mechWork.Add(w);
                }
                return mechWork;
            }
        }

        /// <summary>After the core came or went: rebuild the disabled work types and give every newly allowed one priority 3.</summary>
        public static void RefreshWork(Pawn p)
        {
            if (p == null) return;
            p.Notify_DisabledWorkTypesChanged();
            var ws = p.workSettings;
            if (ws == null || !Has(p) || GenesModule.Instance == null || !GenesModule.Instance.mechAllWork) return;
            ws.EnableAndInitializeIfNotAlreadyInitialized();
            foreach (var w in MechWork)
                if (!p.WorkTypeIsDisabled(w) && ws.GetPriority(w) == 0) ws.SetPriority(w, 3);
        }
    }

    /// <summary>The Devil's Core. Stage from the settings (rebuilt when they change); every 250 ticks: heals, fills energy.</summary>
    public class Hediff_DNDMDevilsCore : Hediff
    {
        HediffStage stage;
        int version = -1;

        public int Tier => Mathf.Clamp(Mathf.RoundToInt(Severity), 1, 3);
        public override bool ShouldRemove => false;
        public override string LabelInBrackets => "Mk. " + (Tier == 1 ? "I" : Tier == 2 ? "II" : "III");

        public override HediffStage CurStage
        {
            get
            {
                if (stage == null || version != DevilsCore.Version)
                {
                    version = DevilsCore.Version;
                    stage = Build();
                }
                return stage;
            }
        }

        HediffStage Build()
        {
            var s = new HediffStage { statFactors = new List<StatModifier>(), statOffsets = new List<StatModifier>() };
            var m = GenesModule.Instance;
            if (m == null || !GenesModule.FamWorks(GenesModule.Fam.MechCore)) return s;
            int t = Tier - 1;
            s.statFactors.Add(new StatModifier { stat = StatDefOf.WorkSpeedGlobal, value = m.mechWorkSpeed[t] });
            if (m.mechInvincible) s.statFactors.Add(new StatModifier { stat = StatDefOf.IncomingDamageFactor, value = 0f });
            if (m.mechNoEnergy) s.statFactors.Add(new StatModifier { stat = StatDefOf.MechEnergyUsageFactor, value = 0f });
            if (m.mechMoveBonus[t] != 0f) s.statOffsets.Add(new StatModifier { stat = StatDefOf.MoveSpeed, value = m.mechMoveBonus[t] });
            return s;
        }

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            DevilsCore.RefreshWork(pawn);
        }

        public override void PostRemoved()
        {
            base.PostRemoved();
            pawn?.Notify_DisabledWorkTypesChanged();
        }

        public override void PostTickInterval(int delta)
        {
            base.PostTickInterval(delta);
            if (!pawn.IsHashIntervalTick(250, delta)) return;
            var m = GenesModule.Instance;
            if (m == null || !DevilsCore.Works) return;
            if (m.mechNoEnergy)
            {
                var e = pawn.needs?.energy;
                if (e != null && e.CurLevel < e.MaxLevel) e.CurLevel = e.MaxLevel;
            }
            float heal = m.mechHealPerPulse;
            if (heal <= 0f) return;
            var hs = pawn.health.hediffSet.hediffs;
            for (int i = hs.Count - 1; i >= 0 && heal > 0f; i--)
            {
                if (!(hs[i] is Hediff_Injury inj)) continue;
                float a = Mathf.Min(heal, inj.Severity);
                inj.Heal(a);
                heal -= a;
            }
        }
    }

    // ---------------------------------------------------------------- the five gates of a mech without mechanitor

    /// <summary>Controlled = "overseen": draft, orders, AI, hostility, no feral, caravans (every consumer of the state).</summary>
    [HarmonyPatch(typeof(CompOverseerSubject), nameof(CompOverseerSubject.State), MethodType.Getter)]
    public static class Patch_DNDMMechs_Overseen
    {
        static bool Prepare() => ModsConfig.BiotechActive;

        static void Postfix(CompOverseerSubject __instance, ref OverseerSubjectState __result)
        {
            if (__result == OverseerSubjectState.Overseen || !(__instance.parent is Pawn p) || !DevilsCore.Has(p) || !DevilsCore.Works) return;
            __result = OverseerSubjectState.Overseen;
        }
    }

    /// <summary>Without an overseer there is no control group: a Devil's mech is always in Work mode (work, then fight/patrol).</summary>
    [HarmonyPatch(typeof(ThinkNode_ConditionalWorkMode), "Satisfied")]
    public static class Patch_DNDMMechs_WorkMode
    {
        static bool Prepare() => ModsConfig.BiotechActive;

        static void Postfix(ThinkNode_ConditionalWorkMode __instance, Pawn pawn, ref bool __result)
        {
            if (__result || __instance.workMode != MechWorkModeDefOf.Work || pawn == null || !DevilsCore.Free(pawn)) return;
            __result = pawn.Faction == Faction.OfPlayer;
        }
    }

    /// <summary>Vanilla hides the draft button of a colony mech without control group.</summary>
    [HarmonyPatch(typeof(Pawn_DraftController), nameof(Pawn_DraftController.ShowDraftGizmo), MethodType.Getter)]
    public static class Patch_DNDMMechs_Draft
    {
        static bool Prepare() => ModsConfig.BiotechActive;

        static void Postfix(Pawn_DraftController __instance, ref bool __result)
        {
            if (__result) return;
            Pawn p = __instance.pawn;
            if (p != null && p.IsColonyMech && DevilsCore.Free(p)) __result = true;
        }
    }

    /// <summary>
    /// The draft button (Pawn_DraftController.GetGizmos) and the mech tab's draft column ask MechanitorUtility.CanDraftMech, which
    /// rejects every colony mech without an overseer (an empty reason): the button would show, greyed out. A Devil's mech without
    /// overseer may be drafted unless it sleeps in low-energy shutdown (vanilla's own reason is kept then).
    /// </summary>
    [HarmonyPatch(typeof(MechanitorUtility), nameof(MechanitorUtility.CanDraftMech))]
    public static class Patch_DNDMMechs_CanDraft
    {
        static bool Prepare() => ModsConfig.BiotechActive;

        static void Postfix(Pawn mech, ref AcceptanceReport __result)
        {
            if (__result.Accepted || mech == null || !mech.IsColonyMech || !DevilsCore.Free(mech)) return;
            if (mech.needs?.energy != null && mech.needs.energy.IsLowEnergySelfShutdown) return;
            __result = AcceptanceReport.WasAccepted;
        }
    }

    /// <summary>Orders reach a Devil's mech without overseer anywhere on its map.</summary>
    [HarmonyPatch(typeof(MechanitorUtility), nameof(MechanitorUtility.InMechanitorCommandRange))]
    public static class Patch_DNDMMechs_CommandRange
    {
        static bool Prepare() => ModsConfig.BiotechActive;

        static void Postfix(Pawn mech, LocalTargetInfo target, ref bool __result)
        {
            if (__result || mech?.MapHeld == null || !DevilsCore.Free(mech)) return;
            __result = !target.IsValid || target.Cell.InBounds(mech.MapHeld);
        }
    }

    /// <summary>
    /// Colony mechs may only do their race's work types; a Devil's mech (setting mechAllWork) may do every job any mech race
    /// does. The list is the pawn's cached one, changed in place (idempotent; the cache is rebuilt on Notify_DisabledWorkTypesChanged).
    /// </summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetDisabledWorkTypes))]
    public static class Patch_DNDMMechs_Work
    {
        static bool Prepare() => ModsConfig.BiotechActive;

        static void Postfix(Pawn __instance, List<WorkTypeDef> __result)
        {
            if (__result == null || __result.Count == 0 || !__instance.RaceProps.IsMechanoid || !DevilsCore.Has(__instance)) return;
            var m = GenesModule.Instance;
            if (m == null || !m.mechAllWork || !DevilsCore.Works) return;
            var all = DevilsCore.MechWork;
            for (int i = 0; i < all.Count; i++) __result.Remove(all[i]);
        }
    }
}
