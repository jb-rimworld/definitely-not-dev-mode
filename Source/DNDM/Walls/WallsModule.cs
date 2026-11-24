using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>What a Walls-module wall is. Set per def via <c>&lt;li Class="DNDM.DNDMWallExt"&gt;&lt;kind&gt;...</c>.</summary>
    public enum DNDMWallKind { None, Stuff, Free, Everlasting }

    public class DNDMWallExt : DefModExtension
    {
        public DNDMWallKind kind = DNDMWallKind.None;
    }

    /// <summary>
    /// Module "Walls": Devil's Wall Mk. I-III (any material, 1 unit), Devil's Free Wall Mk. I-III (no material) and the
    /// indestructible Devil's Everlasting Wall. Pure def values (hit points, beauty, labels), no ticking, no patches.
    /// Hit points and beauty are written into the defs in <see cref="Apply"/>; walls that already stand pick the new
    /// maximum up at once (current hit points stay until repaired).
    /// </summary>
    public sealed class WallsModule : DNDMModule
    {
        public static WallsModule Instance;

        public override string Id => "Walls";
        public override int Order => 55;

        static readonly string[] Roman = { "I", "II", "III" };

        // ---- settings ----
        public float hpBase = 300f;        // max hit points at x1 (vanilla wall: 300; the material factor comes on top)
        public float freeHpBase = 500f;    // free walls have no material, so they get their own base
        public float beautyBase = 1f;      // beauty per wall at x1 (vanilla wall: 0); walls count for the rooms they border
        /// <summary>M3: Devil's Free Wall Mk. I-III in the architect menu (default off: one rule, walls take 1 unit of any material). Standing ones keep working either way.</summary>
        public bool showFreeWalls = false;

        readonly List<(ThingDef def, DNDMWallKind kind, int tier)> walls = new List<(ThingDef, DNDMWallKind, int)>();

        public WallsModule() { Instance = this; }

        static float T(int tier) => DNDMMod.Settings != null ? DNDMMod.Settings.Tier(tier) : (tier == 1 ? 3f : tier == 2 ? 10f : 100f);

        public float Hp(DNDMWallKind kind, int tier) =>
            Mathf.Clamp(Mathf.Round((kind == DNDMWallKind.Free ? freeHpBase : hpBase) * T(tier)), 1f, 10000000f);

        public float Beauty(DNDMWallKind kind, int tier) =>
            kind == DNDMWallKind.Everlasting ? Mathf.Round(beautyBase * 5f) : Mathf.Round(beautyBase * T(tier) * 10f) / 10f;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref hpBase, "Walls_hpBase", 300f);
            Scribe_Values.Look(ref freeHpBase, "Walls_freeHpBase", 500f);
            Scribe_Values.Look(ref beautyBase, "Walls_beautyBase", 1f);
            Scribe_Values.Look(ref showFreeWalls, "Walls_showFreeWalls", false);
        }

        public override void DrawSettings(Listing_Standard l)
        {
            l.Label("DNDM_Walls_Intro".Translate());
            l.GapLine();
            Slider(l, "DNDM_Walls_HpBase", ref hpBase, 50f, 5000f, "0");
            hpBase = Mathf.Round(hpBase / 50f) * 50f;
            l.Label("DNDM_Walls_HpPreview".Translate(Hp(DNDMWallKind.Stuff, 1).ToString("0"), Hp(DNDMWallKind.Stuff, 2).ToString("0"), Hp(DNDMWallKind.Stuff, 3).ToString("0")));
            Slider(l, "DNDM_Walls_FreeHpBase", ref freeHpBase, 50f, 5000f, "0");
            freeHpBase = Mathf.Round(freeHpBase / 50f) * 50f;
            l.Label("DNDM_Walls_FreeHpPreview".Translate(Hp(DNDMWallKind.Free, 1).ToString("0"), Hp(DNDMWallKind.Free, 2).ToString("0"), Hp(DNDMWallKind.Free, 3).ToString("0")));
            Slider(l, "DNDM_Walls_BeautyBase", ref beautyBase, 0f, 10f, "0.#");
            beautyBase = Mathf.Round(beautyBase * 2f) / 2f;
            l.Label("DNDM_Walls_BeautyPreview".Translate(Beauty(DNDMWallKind.Stuff, 1).ToString("0.#"), Beauty(DNDMWallKind.Stuff, 2).ToString("0.#"),
                Beauty(DNDMWallKind.Stuff, 3).ToString("0.#"), Beauty(DNDMWallKind.Everlasting, 0).ToString("0.#")));
            l.Label("DNDM_Walls_ApplyNote".Translate());
            Check(l, "DNDM_Walls_ShowFree", ref showFreeWalls);
        }

        public override string SubAreaOf(Def d) => d.GetModExtension<DNDMWallExt>()?.kind == DNDMWallKind.Free ? "Free" : null;

        public override bool SubAreaOn(string sub) => sub != "Free" || showFreeWalls;

        public override void OnDefsLoaded()
        {
            Instance = this;
            walls.Clear();
            foreach (ThingDef d in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                DNDMWallExt ext = d.GetModExtension<DNDMWallExt>();
                if (ext == null || ext.kind == DNDMWallKind.None) continue;
                walls.Add((d, ext.kind, d.GetModExtension<DNDMDefExtension>()?.tier ?? 0));
            }
            // Also while the category is off: walls that already stand keep their numbers and texts.
            ApplyDefs();
        }

        public override void Apply() => ApplyDefs();

        void ApplyDefs()
        {
            hpBase = Mathf.Clamp(hpBase, 50f, 5000f);
            freeHpBase = Mathf.Clamp(freeHpBase, 50f, 5000f);
            beautyBase = Mathf.Clamp(beautyBase, 0f, 10f);
            foreach (var (d, kind, tier) in walls)
            {
                d.SetStatBaseValue(StatDefOf.MaxHitPoints, Hp(kind, tier));
                d.SetStatBaseValue(StatDefOf.Beauty, Beauty(kind, tier));
                SetText(d, kind, tier);
            }
            StatDefOf.MaxHitPoints?.Worker?.TryClearCache();
            StatDefOf.Beauty?.Worker?.TryClearCache();
        }

        void SetText(ThingDef d, DNDMWallKind kind, int tier)
        {
            string labelKey = "DNDM_Walls_Label_" + kind;
            if (labelKey.CanTranslate()) d.label = labelKey.Translate().Resolve() + (tier > 0 ? " Mk. " + Roman[tier - 1] : "");
            string descKey = "DNDM_Walls_Desc_" + kind;
            if (descKey.CanTranslate())
                d.description = descKey.Translate(Hp(kind, tier).ToString("0"), Beauty(kind, tier).ToString("0.#")).Resolve();
            if (d.blueprintDef != null) d.blueprintDef.label = d.label + "BlueprintLabelExtra".Translate();
            if (d.frameDef != null) d.frameDef.label = d.label + "FrameLabelExtra".Translate();
            ClearTextCaches(d);
            ClearTextCaches(d.blueprintDef);
            ClearTextCaches(d.frameDef);
        }

        // Same cache reset as the Extras module: Def caches LabelCap, ThingDef its info-card description.
        static AccessTools.FieldRef<ThingDef, string> descCache;
        static bool descCacheTried;

        static void ClearTextCaches(ThingDef d)
        {
            if (d == null) return;
            d.ClearCachedData();
            if (!descCacheTried)
            {
                descCacheTried = true;
                try
                {
                    if (AccessTools.Field(typeof(ThingDef), "descriptionDetailedCached") != null)
                        descCache = AccessTools.FieldRefAccess<ThingDef, string>("descriptionDetailedCached");
                }
                catch (Exception e) { DNDMLog.Warn("Walls: description cache not found (" + e.Message + ")."); }
            }
            if (descCache != null) descCache(d) = null;
        }
    }
}
