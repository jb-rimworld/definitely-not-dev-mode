using System;
using System.Collections.Generic;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Infinite shelf: a normal Building_Storage whose stack capacity per cell comes from the def
    /// (building.maxItemsInCell, set by the Extras settings). Two UI guards so a shelf with hundreds of stacks stays usable:
    /// vanilla builds one "select stored thing" gizmo per stored item, and prints every item name in the inspect pane.
    /// </summary>
    public class Building_DNDMShelf : Building_Storage
    {
        const int MaxStoredGizmos = 12;
        const int MaxInspectChars = 420;

        public override IEnumerable<Gizmo> GetGizmos()
        {
            int stored = 0;
            // The vanilla list is lazy: stopping early means the surplus gizmos are never even created.
            foreach (Gizmo g in base.GetGizmos())
            {
                if (g is Command_SelectStorage && ++stored > MaxStoredGizmos) yield break;
                yield return g;
            }
        }

        public override string GetInspectString()
        {
            string s = base.GetInspectString();
            if (s != null && s.Length > MaxInspectChars)
            {
                int cut = s.LastIndexOf(", ", MaxInspectChars, StringComparison.Ordinal);
                if (cut < 40) cut = MaxInspectChars;
                s = s.Substring(0, cut) + " ...";
            }
            return s;
        }
    }

    /// <summary>
    /// Research bank: an ordinary research bench by class (so jobs, alerts and the research tab treat it as one).
    /// Speed comes from the ResearchSpeedFactor stat base. The patches in ExtrasPatches.cs let it satisfy any project's
    /// "required building" and "required facility" check.
    /// </summary>
    public class Building_DNDMResearchBank : Building_ResearchBench
    {
        /// <summary>One button: the current research project is finished now (the research tab's own completion, letter included).</summary>
        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos()) yield return g;
            if (Faction != Faction.OfPlayer) yield break;
            var proj = Find.ResearchManager?.GetProject();
            var cmd = new Command_Action
            {
                defaultLabel = "DNDM_Extras_FinishResearch".Translate(),
                defaultDesc = "DNDM_Extras_FinishResearch_Desc".Translate(),
                icon = def.uiIcon,
                action = () =>
                {
                    var p = Find.ResearchManager.GetProject();
                    if (p == null) return;
                    Find.ResearchManager.FinishProject(p, false, null, true);
                },
            };
            if (proj == null) cmd.Disable("DNDM_Extras_FinishResearch_None".Translate());
            else if (!DNDMAreas.DefWorks(def)) cmd.Disable("DNDM_AreaOffStopped".Translate());
            else cmd.defaultLabel = "DNDM_Extras_FinishResearch_Proj".Translate(proj.LabelCap);
            yield return cmd;
        }

        public override string GetInspectString()
        {
            string s = base.GetInspectString();
            ExtrasModule m = ExtrasModule.Instance;
            if (m != null && m.bankAnyProject)
            {
                string line = "DNDM_Extras_BankInspect".Translate().Resolve();
                s = string.IsNullOrEmpty(s) ? line : s + "\n" + line;
            }
            return s;
        }
    }

    /// <summary>The map component of saves made before 2.0's save support (it held nothing). Kept so they load; never written again.</summary>
    public class DNDMExtrasMapComponent : MapComponent
    {
        public DNDMExtrasMapComponent(Map map) : base(map) { }
    }

    /// <summary>
    /// Drives growth lamp, mood aura and healing station. One per map (<see cref="DNDMMaps"/>, nothing to save). Each kind runs once
    /// per 250 ticks at its own phase, and only when at least one building of that kind exists on the map.
    /// </summary>
    public sealed class ExtrasPulse
    {
        readonly Map map;
        const int Interval = 250;

        struct Source
        {
            public IntVec3 pos;
            public float radius;
            public int tier;
            public float a;       // growth: factor | healing: wound HP per pass
            public float b;       // healing: illness severity per pass
            public bool scars;    // healing: also fixes permanent injuries and chronic conditions
        }

        static readonly Comparison<Source> ByStrengthDesc = (x, y) => y.a.CompareTo(x.a);

        readonly List<Source> sources = new List<Source>(8);
        readonly HashSet<int> seen = new HashSet<int>();

        public ExtrasPulse(Map map) { this.map = map; }

        public void Tick()
        {
            ExtrasModule m = ExtrasModule.Instance;
            if (m == null) return;
            int phase = (Find.TickManager.TicksGame + map.uniqueID * 41) % Interval;
            if (phase == 0) GrowthPass(m);
            else if (phase == 83) MoodPass(m);
            else if (phase == 167) HealPass(m);
        }

        /// <summary>Collects the live buildings of one family into <see cref="sources"/>.</summary>
        bool Collect(ExtrasModule m, ExtrasModule.Fam fam, float[] radii, bool checkFlick)
        {
            sources.Clear();
            for (int tier = 1; tier <= 3; tier++)
            {
                ThingDef def = m.GetDef(fam, tier);
                if (def == null) continue;
                List<Thing> list = map.listerThings.ThingsOfDef(def);
                if (list == null || list.Count == 0) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    Thing t = list[i];
                    if (!t.Spawned || (DNDMAreas.OffStopsStanding && DNDMAreas.Stopped(t))) continue;
                    if (checkFlick)
                    {
                        CompFlickable flick = (t as ThingWithComps)?.GetComp<CompFlickable>();
                        if (flick != null && !flick.SwitchIsOn) continue;
                    }
                    Source s = new Source { pos = t.Position, radius = radii[tier - 1], tier = tier };
                    switch (fam)
                    {
                        case ExtrasModule.Fam.Lamp:
                            s.a = m.LampFactor(tier);
                            break;
                        case ExtrasModule.Fam.Station:
                            s.a = m.HealHpPerDay(tier) * Interval / 60000f;
                            s.b = m.HealDiseasePerDay(tier) * Interval / 60000f;
                            s.scars = m.HealScars(tier);
                            break;
                        default:
                            s.a = tier;
                            break;
                    }
                    sources.Add(s);
                }
            }
            return sources.Count > 0;
        }

        /// <summary>
        /// Colonists, pets and colony mechs always; guests, prisoners and slaves only when <paramref name="guests"/> is on
        /// (slaves carry the player faction, so they need their own check to make the "guests" switch honest).
        /// </summary>
        static bool Affects(Pawn pawn, bool guests)
        {
            Faction player = Faction.OfPlayer;
            if (pawn.Faction == player && !pawn.IsSlave) return true;
            return guests && (pawn.HostFaction == player || pawn.IsSlaveOfColony);
        }

        // ------------------------------------------------------------------ growth lamp
        void GrowthPass(ExtrasModule m)
        {
            if (!Collect(m, ExtrasModule.Fam.Lamp, m.lampRadius, true)) return;
            sources.Sort(ByStrengthDesc);   // strongest lamp first; every plant is boosted once, by its best lamp
            seen.Clear();
            for (int s = 0; s < sources.Count; s++)
            {
                Source src = sources[s];
                int n = GenRadial.NumCellsInRadius(src.radius);
                for (int i = 0; i < n; i++)
                {
                    IntVec3 c = src.pos + GenRadial.RadialPattern[i];
                    if (!c.InBounds(map)) continue;
                    Plant p = c.GetPlant(map);
                    if (p == null || !seen.Add(p.thingIDNumber)) continue;
                    Boost(p, src.a, m);
                }
            }
        }

        /// <summary>
        /// Adds (factor - 1) times the growth the plant gets from the game anyway during these 250 ticks.
        /// At night the game gives 0 (plants rest); with "round the clock" on, the lamp supplies the full factor instead.
        /// </summary>
        void Boost(Plant p, float factor, ExtrasModule m)
        {
            if (p.LifeStage != PlantLifeStage.Growing) return;
            if (m.lampCropsOnly && !p.IsCrop) return;
            if (!p.def.plant.vacuumResistant && p.Position.GetVacuum(map) >= 0.5f) return;   // same rule as the game's own growth
            float rate = p.GrowthRate;                       // fertility * temperature * light * ... (0 when blighted / out of season)
            if (rate <= 0f) return;
            float dayPct = GenLocalDate.DayPercent(p);
            bool resting = dayPct < 0.25f || dayPct > 0.8f;
            float mult = resting ? (m.lampNight ? factor : 0f) : factor - 1f;
            if (mult <= 0f) return;
            float perTick = 1f / (60000f * p.def.plant.growDays) * rate;
            float before = p.Growth;
            p.Growth = before + perTick * Interval * mult;
            float after = p.Growth;
            if ((int)(before * 10f) != (int)(after * 10f) || (before < 0.999f && after >= 0.999f))
                map.mapDrawer.MapMeshDirty(p.Position, MapMeshFlagDefOf.Things);
        }

        // ------------------------------------------------------------------ mood aura
        void MoodPass(ExtrasModule m)
        {
            ThoughtDef td = m.AuraThought;
            if (td == null) return;
            if (!Collect(m, ExtrasModule.Fam.Aura, m.auraRadius, false)) return;

            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (pawn.needs?.mood == null || !pawn.RaceProps.Humanlike) continue;
                if (!Affects(pawn, m.auraGuests)) continue;

                int best = 0;   // strongest aura in range wins; auras never stack
                for (int s = 0; s < sources.Count; s++)
                {
                    Source src = sources[s];
                    if (src.tier > best && pawn.Position.InHorDistOf(src.pos, src.radius)) best = src.tier;
                }
                if (best == 0) continue;

                MemoryThoughtHandler mem = pawn.needs.mood.thoughts.memories;
                Thought_Memory th = mem.GetFirstMemoryOfDef(td);
                if (th == null)
                {
                    mem.TryGainMemory(td);
                    th = mem.GetFirstMemoryOfDef(td);
                    if (th == null) continue;   // pawn cannot get this thought (e.g. trait); fine
                }
                th.SetForcedStage(best - 1);
                th.Renew();
            }
        }

        // ------------------------------------------------------------------ healing station
        void HealPass(ExtrasModule m)
        {
            if (!Collect(m, ExtrasModule.Fam.Station, m.healRadius, false)) return;
            sources.Sort(ByStrengthDesc);

            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                List<Hediff> hs = pawn.health?.hediffSet?.hediffs;
                if (hs == null || hs.Count == 0) continue;
                if (!Affects(pawn, m.healGuests)) continue;
                if (pawn.RaceProps.Animal && !m.healAnimals) continue;

                for (int s = 0; s < sources.Count; s++)   // sorted: first hit is the strongest station in range
                {
                    Source src = sources[s];
                    if (!pawn.Position.InHorDistOf(src.pos, src.radius)) continue;
                    Heal(pawn, hs, src);
                    break;
                }
            }
        }

        static void Heal(Pawn pawn, List<Hediff> hs, Source src)
        {
            for (int i = hs.Count - 1; i >= 0; i--)
            {
                if (i >= hs.Count) continue;   // list may shrink when a removal cascades
                Hediff h = hs[i];
                if (h?.def == null) continue;

                if (h is Hediff_Injury inj)
                {
                    if (inj.IsPermanent() && !src.scars) continue;
                    inj.Heal(src.a);
                    if (inj.Severity <= 0.01f) pawn.health.RemoveHediff(inj);
                }
                else if (IsCurable(h, src.scars))
                {
                    h.Severity -= src.b;
                    if (h.ShouldRemove || h.Severity <= 0.001f) pawn.health.RemoveHediff(h);
                }
            }
        }

        /// <summary>Illnesses (infections, flu, blood loss, toxic buildup ...). Never touches injuries, missing parts, implants or addictions.</summary>
        static bool IsCurable(Hediff h, bool includeChronic)
        {
            HediffDef d = h.def;
            if (!d.isBad) return false;
            if (h is Hediff_MissingPart || h is Hediff_AddedPart || h is Hediff_Addiction) return false;
            if (d.chronic) return includeChronic;
            if (d.HasComp(typeof(HediffComp_Immunizable))) return true;
            return d.makesSickThought && d.lethalSeverity > 0f;
        }
    }
}
