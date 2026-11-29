using JBFramework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Infinite shelf: a normal Building_Storage whose stack capacity per cell comes from the def
    /// (building.maxItemsInCell, set by the Extras settings). UI guards so a shelf with hundreds of stacks stays usable (2.2: nothing
    /// is hidden any more): vanilla builds one "select stored thing" gizmo per stored item and prints every item name in the inspect pane.
    /// Here the inspect pane shows a grouped summary (kinds, counts, packed buildings named as such, "+N more") and the gizmos are
    /// one per kind (packed buildings and single items first), plus a "Stored items" button with the full list in a window.
    /// </summary>
    public class Building_DNDMShelf : Building_Storage
    {
        const int MaxStoredGizmos = 12;
        const int MaxSummaryKinds = 12;

        /// <summary>One kind of thing on the shelf: its def (inner def of a packed building), packed or not, how many and one example.</summary>
        public sealed class Kind
        {
            public ThingDef def;
            public bool packed;
            public int count;
            public Thing example;
            public string Label => packed ? "DNDM_Extras_Packed".Translate(def.LabelCap).Resolve() : def.LabelCap.Resolve();
        }

        string summary;
        int summaryThings = -1;
        int summaryVersion = -1;
        int version;

        public override void Notify_ReceivedThing(Thing newItem) { base.Notify_ReceivedThing(newItem); version++; }
        public override void Notify_LostThing(Thing newItem) { base.Notify_LostThing(newItem); version++; }

        List<Kind> kinds;
        int kindsThings = -1;
        int kindsVersion = -1;

        /// <summary>
        /// Everything stored here grouped by kind: packed buildings first, then single items, then stacks; each by count. Cached until a
        /// thing arrives or leaves (the same key as <see cref="Summary"/>): GetGizmos asks every frame while the shelf is selected. The list
        /// is shared, callers only read it.
        /// </summary>
        public List<Kind> Kinds()
        {
            int held = slotGroup?.HeldThingsCount ?? 0;
            if (kinds == null || kindsVersion != version || kindsThings != held)
            {
                kinds = BuildKinds();
                kindsVersion = version;
                kindsThings = held;
            }
            return kinds;
        }

        List<Kind> BuildKinds()
        {
            var map = new Dictionary<(ThingDef, bool), Kind>();
            if (slotGroup == null) return new List<Kind>();
            foreach (Thing t in slotGroup.HeldThings)
            {
                if (t == null) continue;
                Thing inner = t.GetInnerIfMinified();
                bool packed = t is MinifiedThing;
                var key = (inner.def, packed);
                if (!map.TryGetValue(key, out var k)) map[key] = k = new Kind { def = inner.def, packed = packed, example = t };
                k.count += packed ? 1 : Mathf.Max(1, t.stackCount);
            }
            var list = new List<Kind>(map.Values);
            list.Sort((a, b) =>
            {
                int ra = a.packed ? 0 : a.def.stackLimit <= 1 ? 1 : 2, rb = b.packed ? 0 : b.def.stackLimit <= 1 ? 1 : 2;
                if (ra != rb) return ra.CompareTo(rb);
                if (a.count != b.count) return b.count.CompareTo(a.count);
                return string.CompareOrdinal(a.def.defName, b.def.defName);
            });
            return list;
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            // Building_Storage ends its gizmos with one "select stored thing" per held thing (each builds an inspect string): stop at the
            // first of them, so the hundreds a big shelf holds are never made; they are replaced by one per kind below.
            foreach (Gizmo g in base.GetGizmos())
            {
                if (g is Command_SelectStorage) break;
                yield return g;
            }
            if (!Spawned || slotGroup == null || slotGroup.HeldThingsCount == 0) yield break;
            var kinds = Kinds();
            if (Find.Selector.NumSelected == 1)
            {
                int shown = 0;
                foreach (var k in kinds)
                {
                    if (shown >= MaxStoredGizmos) break;
                    var g = ContainingSelectionUtility.CreateSelectStorageGizmo("CommandSelectStoredThing".Translate(k.example).Resolve(),
                        ("CommandSelectStoredThingDesc".Translate() + "\n\n" + (k.Label + (k.count > 1 ? " x" + k.count : "")).Colorize(ColoredText.TipSectionTitleColor) + "\n\n" + k.example.GetInspectString()).Resolve(),
                        k.example, k.example, groupable: false);
                    if (g == null) continue;
                    shown++;
                    yield return g;
                }
            }
            int things = 0;
            foreach (var k in kinds) things += k.count;
            yield return new Command_Action
            {
                defaultLabel = "DNDM_Extras_StoredItems".Translate(kinds.Count),
                defaultDesc = "DNDM_Extras_StoredItemsDesc".Translate(kinds.Count, things),
                icon = def.uiIcon,
                action = () => Find.WindowStack.Add(new Dialog_DNDMShelfContents(this)),
            };
        }

        /// <summary>The "Stores ..." line: kinds and counts, packed buildings named as such, the rest as "+N more".</summary>
        public string Summary()
        {
            int held = slotGroup?.HeldThingsCount ?? 0;
            if (summary == null || summaryVersion != version || summaryThings != held)
            {
                var kinds = Kinds();
                int things = 0;
                foreach (var k in kinds) things += k.count;
                var sb = new StringBuilder();
                sb.Append("DNDM_Extras_Stores".Translate(kinds.Count, things).Resolve()).Append(": ");
                for (int i = 0; i < kinds.Count && i < MaxSummaryKinds; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append(kinds[i].Label);
                    if (kinds[i].count > 1) sb.Append(" x").Append(kinds[i].count);
                }
                if (kinds.Count > MaxSummaryKinds) sb.Append(", ").Append("DNDM_Extras_StoresMore".Translate(kinds.Count - MaxSummaryKinds).Resolve());
                sb.Append('.');
                summary = sb.ToString();
                summaryVersion = version;
                summaryThings = held;
            }
            return summary;
        }

        public override string GetInspectString()
        {
            string s = base.GetInspectString();
            if (!Spawned || slotGroup == null || !slotGroup.HeldThings.Any() || s == null) return s;
            // the base string ends with "Stores: a, b, c." (every label, one by one): swap that part for the grouped summary
            int cut = s.LastIndexOf("StoresThings".Translate().Resolve() + ": ", StringComparison.Ordinal);
            return (cut >= 0 ? s.Substring(0, cut) : s + "\n") + Summary();
        }
    }

    /// <summary>Everything a Devil's shelf holds, by kind, with counts; a click selects (and jumps to) one example.</summary>
    public class Dialog_DNDMShelfContents : Window
    {
        readonly Building_DNDMShelf shelf;
        List<Building_DNDMShelf.Kind> kinds;
        Vector2 scroll;
        const float RowH = 30f;

        public override Vector2 InitialSize => new Vector2(480f, 560f);

        public Dialog_DNDMShelfContents(Building_DNDMShelf shelf)
        {
            this.shelf = shelf;
            doCloseX = true;
            doCloseButton = true;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = false;
            kinds = shelf.Kinds();
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (shelf == null || shelf.Destroyed) { Close(); return; }
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 34f), "DNDM_Extras_StoredItemsTitle".Translate(shelf.LabelCap));
            Text.Font = GameFont.Small;
            var outRect = new Rect(inRect.x, inRect.y + 40f, inRect.width, inRect.height - 40f - 50f);
            var view = new Rect(0f, 0f, outRect.width - 18f, kinds.Count * RowH);
            Widgets.BeginScrollView(outRect, ref scroll, view);
            for (int i = 0; i < kinds.Count; i++)
            {
                var k = kinds[i];
                var row = new Rect(0f, i * RowH, view.width, RowH);
                if (i % 2 == 0) Widgets.DrawLightHighlight(row);
                Widgets.ThingIcon(new Rect(row.x + 2f, row.y + 2f, RowH - 4f, RowH - 4f), k.def);
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(new Rect(row.x + RowH + 6f, row.y, row.width - RowH - 80f, RowH), k.Label);
                Text.Anchor = TextAnchor.MiddleRight;
                Widgets.Label(new Rect(row.xMax - 70f, row.y, 66f, RowH), "x" + k.count);
                Text.Anchor = TextAnchor.UpperLeft;
                if (Widgets.ButtonInvisible(row) && k.example != null && !k.example.Destroyed)
                {
                    Find.Selector.ClearSelection();
                    if (k.example.Spawned) Find.Selector.Select(k.example, playSound: true, forceDesignatorDeselect: false);
                    CameraJumper.TryJump(k.example);
                }
                TooltipHandler.TipRegion(row, "DNDM_Extras_StoredItemsRow".Translate());
            }
            Widgets.EndScrollView();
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
            public KitHealMask mask;  // healing: what else the station may cure (classifier mask)
            public float chance;      // healing: chance per pass of removing a parasite (no severity to drain)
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
                            s.mask = m.HealMask(tier);
                            s.chance = DNDMHeal.ChanceFor(Interval, m.HealDiseasePerDay(tier));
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
                    if (!DNDMHeal.WoundOk(inj, src.scars)) continue;
                    inj.Heal(src.a);
                    if (inj.Severity <= 0.01f) pawn.health.RemoveHediff(inj);
                }
                else if (KitHealth.IsCurable(h, src.mask))
                {
                    DNDMHeal.Step(h, src.b, src.chance);
                }
            }
        }
    }
}
