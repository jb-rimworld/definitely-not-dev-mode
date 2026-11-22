using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Module "Furniture": Devil's beds (instant rest, max healing, psyfocus), Devil's end table/dresser (room
    /// impressiveness + bed facility), Devil's Noble Bureau (waives royal/ideo room requirements in its room) and
    /// buildable Devil's Psychic Emanators Mk. I-III. Royalty/Ideology are only touched softly (no hard dependency).
    /// </summary>
    public sealed class FurnitureModule : DNDMModule
    {
        public static FurnitureModule Instance;
        public static bool Active => Instance != null && Instance.enabled;

        public override string Id => "Furniture";
        public override int Order => 60;

        public FurnitureModule() { Instance = this; }

        // ---------------- settings: beds ----------------
        public bool bedInstantRest = true;
        public float bedRestEffectiveness = 10f;
        public float bedHungerFactor = 0.25f;
        public bool bedFillFood = false;
        public float bedHealPerHour = 300f;
        public bool bedCureScars = true;
        public bool bedCureDiseases = true;
        public bool bedCureChronic = true;
        public float bedCurePerDay = 24f;
        public bool bedRegrowLimbs = true;
        public float bedImmunity = 50f;
        public float bedSurgery = 10f;
        public float bedTend = 2f;
        public float bedPsyfocusPctPerDay = 200f;
        public float bedHeatPerSecond = 2f;

        // ---------------- settings: room furniture ----------------
        public float tableImpressiveness = 50f;
        public float dresserImpressiveness = 80f;
        public int maxCountedPerRoom = 3;
        public bool linkToOtherBeds = true;

        // ---------------- settings: noble bureau ----------------
        public bool bureauBedroom = true;
        public bool bureauThrone = true;
        public bool bureauOther = true;
        public bool substitutes = true;
        /// <summary>A room containing the bureau is at least this impressive (0 = off). Vanilla: 170 = "unbelievably impressive", 240 = top stage.</summary>
        public float bureauImpressiveness = 250f;

        // ---------------- settings: emanators (index = tier - 1) ----------------
        public float[] emMood = { 15f, 30f, 60f };
        public float[] emPsyfocusPctPerDay = { 50f, 200f, 1000f };
        public float[] emHeatPerSecond = { 0f, 1f, 10f };
        public bool emColonyOnly = true;

        static readonly float[] DefMood = { 15f, 30f, 60f };
        static readonly float[] DefPsy = { 50f, 200f, 1000f };
        static readonly float[] DefHeat = { 0f, 1f, 10f };
        static readonly string[] Roman = { "I", "II", "III" };

        /// <summary>Emanator base radius (vanilla 15) multiplied by the global tier factor.</summary>
        public const float EmanatorBaseRadius = 15f;
        /// <summary>At or above this radius an emanator covers the whole map.</summary>
        public const float WholeMapRadius = 250f;

        // ---------------- cached defs ----------------
        public static ThingDef BedDef, DoubleBedDef, EndTableDef, DresserDef, BureauDef;
        public static readonly ThingDef[] EmanatorDefs = new ThingDef[3];
        public static ThoughtDef EmanatorThought;

        /// <summary>Requirement instances from RoyalTitleDef.bedroomRequirements / throneRoomRequirements (reference identity).</summary>
        public static readonly HashSet<RoomRequirement> BedroomReqs = new HashSet<RoomRequirement>();
        public static readonly HashSet<RoomRequirement> ThroneReqs = new HashSet<RoomRequirement>();
        /// <summary>vanilla def -> Devil's def that may stand in for it in RoomRequirement_Thing / _ThingAnyOf.</summary>
        public static readonly Dictionary<ThingDef, ThingDef> SubstituteFor = new Dictionary<ThingDef, ThingDef>();

        static AccessTools.FieldRef<ThingDef, string> descCacheRef;

        public static float EmanatorRadius(int tier) => EmanatorBaseRadius * (DNDMMod.Settings != null ? DNDMMod.Settings.Tier(tier) : 1f);
        public static bool CoversWholeMap(float radius) => radius >= WholeMapRadius;

        // =====================================================================================
        public override void ExposeData()
        {
            string p = Id + "_";
            Scribe_Values.Look(ref bedInstantRest, p + "bedInstantRest", true);
            Scribe_Values.Look(ref bedRestEffectiveness, p + "bedRestEffectiveness", 10f);
            Scribe_Values.Look(ref bedHungerFactor, p + "bedHungerFactor", 0.25f);
            Scribe_Values.Look(ref bedFillFood, p + "bedFillFood", false);
            Scribe_Values.Look(ref bedHealPerHour, p + "bedHealPerHour", 300f);
            Scribe_Values.Look(ref bedCureScars, p + "bedCureScars", true);
            Scribe_Values.Look(ref bedCureDiseases, p + "bedCureDiseases", true);
            Scribe_Values.Look(ref bedCureChronic, p + "bedCureChronic", true);
            Scribe_Values.Look(ref bedCurePerDay, p + "bedCurePerDay", 24f);
            Scribe_Values.Look(ref bedRegrowLimbs, p + "bedRegrowLimbs", true);
            Scribe_Values.Look(ref bedImmunity, p + "bedImmunity", 50f);
            Scribe_Values.Look(ref bedSurgery, p + "bedSurgery", 10f);
            Scribe_Values.Look(ref bedTend, p + "bedTend", 2f);
            Scribe_Values.Look(ref bedPsyfocusPctPerDay, p + "bedPsyfocusPctPerDay", 200f);
            Scribe_Values.Look(ref bedHeatPerSecond, p + "bedHeatPerSecond", 2f);

            Scribe_Values.Look(ref tableImpressiveness, p + "tableImpressiveness", 50f);
            Scribe_Values.Look(ref dresserImpressiveness, p + "dresserImpressiveness", 80f);
            Scribe_Values.Look(ref maxCountedPerRoom, p + "maxCountedPerRoom", 3);
            Scribe_Values.Look(ref linkToOtherBeds, p + "linkToOtherBeds", true);

            Scribe_Values.Look(ref bureauBedroom, p + "bureauBedroom", true);
            Scribe_Values.Look(ref bureauThrone, p + "bureauThrone", true);
            Scribe_Values.Look(ref bureauOther, p + "bureauOther", true);
            Scribe_Values.Look(ref substitutes, p + "substitutes", true);
            Scribe_Values.Look(ref bureauImpressiveness, p + "bureauImpressiveness", 250f);

            for (int i = 0; i < 3; i++)
            {
                Scribe_Values.Look(ref emMood[i], p + "emMood" + (i + 1), DefMood[i]);
                Scribe_Values.Look(ref emPsyfocusPctPerDay[i], p + "emPsyfocus" + (i + 1), DefPsy[i]);
                Scribe_Values.Look(ref emHeatPerSecond[i], p + "emHeat" + (i + 1), DefHeat[i]);
            }
            Scribe_Values.Look(ref emColonyOnly, p + "emColonyOnly", true);
        }

        // =====================================================================================
        public override void DrawSettings(Listing_Standard l)
        {
            Header(l, "DNDM_Furn_SecBeds");
            Check(l, "DNDM_Furn_InstantRest", ref bedInstantRest);
            Slider(l, "DNDM_Furn_RestEff", ref bedRestEffectiveness, 1f, 100f, "0.#");
            Slider(l, "DNDM_Furn_Hunger", ref bedHungerFactor, 0f, 1f, "0.00");
            Check(l, "DNDM_Furn_FillFood", ref bedFillFood);
            Slider(l, "DNDM_Furn_HealPerHour", ref bedHealPerHour, 0f, 2000f, "0");
            Check(l, "DNDM_Furn_CureScars", ref bedCureScars);
            Check(l, "DNDM_Furn_CureDiseases", ref bedCureDiseases);
            Check(l, "DNDM_Furn_CureChronic", ref bedCureChronic);
            Slider(l, "DNDM_Furn_CurePerDay", ref bedCurePerDay, 0f, 200f, "0.#");
            Check(l, "DNDM_Furn_Regrow", ref bedRegrowLimbs);
            Slider(l, "DNDM_Furn_Immunity", ref bedImmunity, 1f, 100f, "0.#");
            Slider(l, "DNDM_Furn_Surgery", ref bedSurgery, 1f, 20f, "0.#");
            Slider(l, "DNDM_Furn_Tend", ref bedTend, 0f, 5f, "0.##");
            Slider(l, "DNDM_Furn_BedPsyfocus", ref bedPsyfocusPctPerDay, 0f, 2400f, "0");
            Slider(l, "DNDM_Furn_BedHeat", ref bedHeatPerSecond, 0f, 50f, "0.#");

            Header(l, "DNDM_Furn_SecRoom");
            Slider(l, "DNDM_Furn_TableImpr", ref tableImpressiveness, 0f, 300f, "0");
            Slider(l, "DNDM_Furn_DresserImpr", ref dresserImpressiveness, 0f, 300f, "0");
            float mc = maxCountedPerRoom;
            Slider(l, "DNDM_Furn_MaxCounted", ref mc, 1f, 10f, "0");
            maxCountedPerRoom = Mathf.Clamp(Mathf.RoundToInt(mc), 1, 10);
            Check(l, "DNDM_Furn_LinkOtherBeds", ref linkToOtherBeds);

            Header(l, "DNDM_Furn_SecBureau");
            Check(l, "DNDM_Furn_BureauBedroom", ref bureauBedroom);
            Check(l, "DNDM_Furn_BureauThrone", ref bureauThrone);
            Check(l, "DNDM_Furn_BureauOther", ref bureauOther);
            Check(l, "DNDM_Furn_Substitutes", ref substitutes);
            Slider(l, "DNDM_Furn_BureauImpr", ref bureauImpressiveness, 0f, 1000f, "0");

            Header(l, "DNDM_Furn_SecEmanator");
            l.Label("DNDM_Furn_EmRadiusInfo".Translate(RadiusText(1), RadiusText(2), RadiusText(3)));
            Check(l, "DNDM_Furn_ColonyOnly", ref emColonyOnly);
            for (int i = 0; i < 3; i++)
            {
                TierSlider(l, "DNDM_Furn_EmMood", i, ref emMood[i], 0f, 100f, "0");
                TierSlider(l, "DNDM_Furn_EmPsyfocus", i, ref emPsyfocusPctPerDay[i], 0f, 2400f, "0");
                TierSlider(l, "DNDM_Furn_EmHeat", i, ref emHeatPerSecond[i], 0f, 50f, "0.#");
            }
        }

        static void Header(Listing_Standard l, string key)
        {
            l.Gap(6f);
            l.Label(key.Translate());
            l.GapLine();
        }

        static void TierSlider(Listing_Standard l, string key, int idx, ref float value, float min, float max, string format)
        {
            l.Label(key.Translate(Roman[idx]) + ": " + value.ToString(format));
            value = l.Slider(value, min, max);
        }

        public static string RadiusText(int tier)
        {
            float r = EmanatorRadius(tier);
            return CoversWholeMap(r) ? "DNDM_Furn_WholeMap".Translate().ToString() : "DNDM_Furn_RadiusCells".Translate(r.ToString("0")).ToString();
        }

        // =====================================================================================
        public override void OnDefsLoaded()
        {
            BedDef = DefDatabase<ThingDef>.GetNamedSilentFail("DNDM_Bed");
            DoubleBedDef = DefDatabase<ThingDef>.GetNamedSilentFail("DNDM_DoubleBed");
            EndTableDef = DefDatabase<ThingDef>.GetNamedSilentFail("DNDM_EndTable");
            DresserDef = DefDatabase<ThingDef>.GetNamedSilentFail("DNDM_Dresser");
            BureauDef = DefDatabase<ThingDef>.GetNamedSilentFail("DNDM_NobleBureau");
            EmanatorDefs[0] = DefDatabase<ThingDef>.GetNamedSilentFail("DNDM_PsychicEmanator_I");
            EmanatorDefs[1] = DefDatabase<ThingDef>.GetNamedSilentFail("DNDM_PsychicEmanator_II");
            EmanatorDefs[2] = DefDatabase<ThingDef>.GetNamedSilentFail("DNDM_PsychicEmanator_III");
            EmanatorThought = DefDatabase<ThoughtDef>.GetNamedSilentFail("DNDM_DevishEmanatorSoothe");

            try { descCacheRef = AccessTools.FieldRefAccess<ThingDef, string>("descriptionDetailedCached"); }
            catch (Exception e) { descCacheRef = null; DNDMLog.Warn("Furniture: description cache field not found (" + e.Message + "); descriptions update after restart."); }

            // Royal title room requirements (Royalty optional: the RoyalTitleDef type is in Core, the defs only with the DLC/mods).
            BedroomReqs.Clear();
            ThroneReqs.Clear();
            foreach (var t in DefDatabase<RoyalTitleDef>.AllDefsListForReading)
            {
                if (t.bedroomRequirements != null) foreach (var r in t.bedroomRequirements) if (r != null) BedroomReqs.Add(r);
                if (t.throneRoomRequirements != null) foreach (var r in t.throneRoomRequirements) if (r != null) ThroneReqs.Add(r);
            }

            // Devil's stand-ins for vanilla room furniture (only used when the "substitutes" setting is on).
            SubstituteFor.Clear();
            AddSubstitute("RoyalBed", DoubleBedDef);
            AddSubstitute("DoubleBed", DoubleBedDef);
            AddSubstitute("Bed", BedDef);
            AddSubstitute("EndTable", EndTableDef);
            AddSubstitute("Dresser", DresserDef);

            FurnBedHealing.Init();

            if (linkToOtherBeds) LinkToOtherBeds();
        }

        static void AddSubstitute(string vanilla, ThingDef ours)
        {
            var v = DefDatabase<ThingDef>.GetNamedSilentFail(vanilla);
            if (v != null && ours != null) SubstituteFor[v] = ours;
        }

        /// <summary>
        /// Lets the Devil's end table/dresser link to every bed that accepts the vanilla end table/dresser (vanilla and
        /// modded beds). Only appends our defs to their linkableFacilities; applied once at startup (setting needs a restart).
        /// </summary>
        static void LinkToOtherBeds()
        {
            var endTable = DefDatabase<ThingDef>.GetNamedSilentFail("EndTable");
            var dresser = DefDatabase<ThingDef>.GetNamedSilentFail("Dresser");
            int n = 0;
            foreach (var d in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (d == BedDef || d == DoubleBedDef) continue;
                var props = d.GetCompProperties<CompProperties_AffectedByFacilities>();
                var list = props?.linkableFacilities;
                if (list == null) continue;
                if (EndTableDef != null && endTable != null && list.Contains(endTable) && !list.Contains(EndTableDef)) { list.Add(EndTableDef); n++; }
                if (DresserDef != null && dresser != null && list.Contains(dresser) && !list.Contains(DresserDef)) { list.Add(DresserDef); n++; }
            }
            // Re-resolve the facilities' reverse lists (CompProperties_Facility.linkableBuildings is built in ResolveReferences).
            foreach (var f in new[] { EndTableDef, DresserDef })
            {
                var fp = f?.GetCompProperties<CompProperties_Facility>();
                if (fp == null) continue;
                try { fp.ResolveReferences(f); } catch (Exception e) { DNDMLog.Warn("Furniture: facility re-resolve " + f.defName + ": " + e.Message); }
            }
            if (n > 0) DNDMLog.Msg("Furniture: Devil's end table/dresser linked to " + n + " foreign bed slots.");
        }

        // =====================================================================================
        public override void Apply()
        {
            foreach (var bed in new[] { BedDef, DoubleBedDef })
            {
                if (bed == null) continue;
                bed.SetStatBaseValue(StatDefOf.BedRestEffectiveness, bedRestEffectiveness);
                bed.SetStatBaseValue(StatDefOf.BedHungerRateFactor, bedHungerFactor);
                bed.SetStatBaseValue(StatDefOf.ImmunityGainSpeedFactor, bedImmunity);
                bed.SetStatBaseValue(StatDefOf.SurgerySuccessChanceFactor, bedSurgery);
                bed.SetStatBaseValue(StatDefOf.MedicalTendQualityOffset, bedTend);
            }

            if (EmanatorThought?.stages != null)
            {
                for (int i = 0; i < 3 && i < EmanatorThought.stages.Count; i++)
                    if (EmanatorThought.stages[i] != null) EmanatorThought.stages[i].baseMoodEffect = emMood[i];
            }

            // Descriptions with the live numbers (Keyed, so they are translated too). XML text stays the fallback.
            SetDesc(BedDef, "DNDM_Furn_Desc_Bed", bedHealPerHour.ToString("0"), bedPsyfocusPctPerDay.ToString("0"));
            SetDesc(DoubleBedDef, "DNDM_Furn_Desc_DoubleBed", bedHealPerHour.ToString("0"), bedPsyfocusPctPerDay.ToString("0"));
            SetDesc(EndTableDef, "DNDM_Furn_Desc_EndTable", tableImpressiveness.ToString("0"), maxCountedPerRoom.ToString());
            SetDesc(DresserDef, "DNDM_Furn_Desc_Dresser", dresserImpressiveness.ToString("0"), maxCountedPerRoom.ToString());
            SetDesc(BureauDef, "DNDM_Furn_Desc_Bureau", bureauImpressiveness.ToString("0"));
            for (int i = 0; i < 3; i++)
                SetDesc(EmanatorDefs[i], "DNDM_Furn_Desc_Emanator" + (i + 1), RadiusText(i + 1), emMood[i].ToString("0"),
                    emPsyfocusPctPerDay[i].ToString("0"), emHeatPerSecond[i].ToString("0.#"));
        }

        static void SetDesc(ThingDef def, string key, params NamedArgument[] args)
        {
            if (def == null || !key.CanTranslate()) return;
            def.description = key.Translate(args).Resolve();
            if (descCacheRef != null)
            {
                try { descCacheRef(def) = null; } catch { }
            }
        }

        // =====================================================================================
        // Shared runtime helpers (called by comps, thought worker and Harmony patches).

        public static bool IsColonyPawn(Pawn p)
            => p != null && ((p.Faction != null && p.Faction.IsPlayer) || p.IsPrisonerOfColony);

        static bool IsOn(Thing t)
        {
            var flick = t.TryGetComp<CompFlickable>();
            return flick == null || flick.SwitchIsOn;
        }

        /// <summary>Highest emanator tier (1..3) whose field covers <paramref name="pos"/>, 0 if none.</summary>
        public static int BestEmanatorTierAt(Map map, IntVec3 pos)
        {
            if (map == null) return 0;
            for (int t = 3; t >= 1; t--)
            {
                var def = EmanatorDefs[t - 1];
                if (def == null) continue;
                var list = map.listerThings.ThingsOfDef(def);
                if (list.Count == 0) continue;
                float r = EmanatorRadius(t);
                bool whole = CoversWholeMap(r);
                float r2 = r * r;
                for (int i = 0; i < list.Count; i++)
                {
                    var thing = list[i];
                    if (!IsOn(thing)) continue;
                    if (whole || pos.DistanceToSquared(thing.Position) <= r2) return t;
                }
            }
            return 0;
        }

        /// <summary>True when this emanator is the first switched-on one on its map (it then runs the map-wide pulse).</summary>
        public static bool IsLeaderEmanator(Thing self)
        {
            var map = self.Map;
            if (map == null) return false;
            for (int t = 3; t >= 1; t--)
            {
                var def = EmanatorDefs[t - 1];
                if (def == null) continue;
                var list = map.listerThings.ThingsOfDef(def);
                for (int i = 0; i < list.Count; i++)
                    if (IsOn(list[i])) return list[i] == self;
            }
            return false;
        }

        /// <summary>Psyfocus + neural heat for every psylinked pawn inside some emanator field. One call per map per interval.</summary>
        public void EmanatorPulse(Map map, int ticks)
        {
            var pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                var pe = p?.psychicEntropy;
                if (pe == null || pe.Psylink == null || p.Dead) continue;
                if (emColonyOnly && !IsColonyPawn(p)) continue;
                int tier = BestEmanatorTierAt(map, p.Position);
                if (tier == 0) continue;
                FurnBedHealing.PsyBoost(p, emPsyfocusPctPerDay[tier - 1], emHeatPerSecond[tier - 1], ticks);
            }
        }

        /// <summary>Called from the RoomRequirement.Disabled postfix: true = treat the requirement as met for this room.</summary>
        public static bool Waives(RoomRequirement req, Room room)
        {
            var m = Instance;
            if (m == null || !m.enabled || req == null || room == null) return false;
            Map map = room.Map;
            if (map == null) return false;

            if (BureauDef != null && map.listerThings.ThingsOfDef(BureauDef).Count > 0)
            {
                bool allowed = BedroomReqs.Contains(req) ? m.bureauBedroom
                             : ThroneReqs.Contains(req) ? m.bureauThrone
                             : m.bureauOther;
                if (allowed && room.ContainsThing(BureauDef)) return true;
            }

            if (m.substitutes)
            {
                Type t = req.GetType();
                if (t == typeof(RoomRequirement_Thing))
                {
                    var td = ((RoomRequirement_Thing)req).thingDef;
                    if (td != null && SubstituteFor.TryGetValue(td, out var sub) && Present(map, room, sub)) return true;
                }
                else if (t == typeof(RoomRequirement_ThingAnyOf))
                {
                    var things = ((RoomRequirement_ThingAnyOf)req).things;
                    if (things != null)
                        for (int i = 0; i < things.Count; i++)
                            if (things[i] != null && SubstituteFor.TryGetValue(things[i], out var sub) && Present(map, room, sub)) return true;
                }
            }
            return false;
        }

        static bool Present(Map map, Room room, ThingDef def)
            => def != null && map.listerThings.ThingsOfDef(def).Count > 0 && room.ContainsThing(def);

        /// <summary>Flat impressiveness bonus from Devil's end tables/dressers in the room (capped count per kind).</summary>
        public static float ImpressivenessBonus(Room room)
        {
            var m = Instance;
            if (m == null || !m.enabled || room == null) return 0f;
            Map map = room.Map;
            if (map == null) return 0f;
            float bonus = 0f;
            if (EndTableDef != null && m.tableImpressiveness > 0f && map.listerThings.ThingsOfDef(EndTableDef).Count > 0)
                bonus += Mathf.Min(room.ThingCount(EndTableDef), m.maxCountedPerRoom) * m.tableImpressiveness;
            if (DresserDef != null && m.dresserImpressiveness > 0f && map.listerThings.ThingsOfDef(DresserDef).Count > 0)
                bonus += Mathf.Min(room.ThingCount(DresserDef), m.maxCountedPerRoom) * m.dresserImpressiveness;
            return bonus;
        }

        /// <summary>Minimum impressiveness of a room that contains the Devil's Noble Bureau (0 if none / off).</summary>
        public static float BureauFloor(Room room)
        {
            var m = Instance;
            if (m == null || !m.enabled || room == null || m.bureauImpressiveness <= 0f || BureauDef == null) return 0f;
            Map map = room.Map;
            if (map == null || map.listerThings.ThingsOfDef(BureauDef).Count == 0) return 0f;
            return room.ContainsThing(BureauDef) ? m.bureauImpressiveness : 0f;
        }
    }
}
