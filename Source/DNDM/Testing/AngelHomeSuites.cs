#if JB_TESTS
// dndm.angelhome: area AngelHome (Angel's home, 2.1): Feather Floor, Righteous Turret, Mercy Beacon, Tithe Box, Vanity Mirror.
// Every family is proven by its real effect: move cost and a real walk, shots at colonists (and none at hostiles), wounds that heal on the
// enemy side, silver that vanishes at midnight, beauty that flips sign.
//   JBFramework/tools/jbmod <worktree> test dndm.angelhome,kit.smoke <label>
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using JBFramework;
using JBFramework.Testing;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using static DNDM.Testing.DNDMTestKit;
using static DNDM.Testing.AreaKit;

namespace DNDM.Testing
{
    sealed class AngelHomeSuite : KitTestSuite
    {
        public override string Name => "dndm.angelhome";
        public override int MaxTicks => 300000;   // the clock jumps of the Tithe Box steps (to midnight, a day on) count too

        readonly List<Thing> made = new List<Thing>();
        readonly List<(IntVec3 c, TerrainDef t)> terrain = new List<(IntVec3, TerrainDef)>();
        Thing Keep(Thing x) { if (x != null) made.Add(x); return x; }
        Pawn KeepP(Pawn p) { if (p != null) made.Add(p); return p; }
        static readonly string[] Roman = { "I", "II", "III" };
        static AngelHomeModule M => AngelHomeModule.Instance;
        static ThingDef Th(string fam, int tier) => T("DNDM_AngelHome_" + fam + "_Mk" + Roman[tier - 1]);
        static readonly MethodInfo costM = AccessTools.Method(typeof(Pawn_PathFollower), "CostToMoveIntoCell", new[] { typeof(Pawn), typeof(IntVec3) });

        public override IEnumerable<int> Run(TestContext t)
        {
            DNDMTestKit.Calm(t, t.Map);
            var g = new SettingsGuard();
            int mark = t.Mark();
            int ticks0 = Find.TickManager.TicksGame;
            int jumped = 0;
            try
            {
                string only = Environment.GetEnvironmentVariable("HOME_ONLY") ?? "";   // e.g. HOME_ONLY=vanity runs just that family
                bool all = only.Length == 0;
                foreach (var y in Defs(t)) yield return y;
                if (all || only == "floor") foreach (var y in FeatherFloor(t, g)) yield return y;
                if (all || only == "turret") foreach (var y in Turret(t, g)) yield return y;
                if (all || only == "mercy") foreach (var y in Mercy(t, g)) yield return y;
                if (all || only == "tithe") foreach (var y in Tithe(t, g, j => jumped = j)) yield return y;
                if (all || only == "vanity") foreach (var y in Vanity(t, g)) yield return y;
            }
            finally
            {
                g.Restore();
                foreach (var x in Enumerable.Reverse(made)) Gone(x);
                made.Clear();
                foreach (var (c, tr) in terrain) if (tr != null && t.Map.terrainGrid.TerrainAt(c) != tr) t.Map.terrainGrid.SetTerrain(c, tr);
                terrain.Clear();
                if (jumped != 0) Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame - jumped);
            }
            t.CheckNoRedErrors(mark, "no red errors from the Angel's home area");
        }

        void Paint(Map map, IntVec3 c, TerrainDef def)
        {
            if (!terrain.Any(x => x.c == c)) terrain.Add((c, map.terrainGrid.TerrainAt(c)));
            map.terrainGrid.SetTerrain(c, def);
        }

        static Faction hostileFaction;

        /// <summary>A humanlike faction hostile to the player (the test world may have none: then a hidden pirate faction is made for the run).</summary>
        static Faction HostileFaction()
        {
            if (hostileFaction != null && !hostileFaction.defeated) return hostileFaction;
            var player = Faction.OfPlayer;
            hostileFaction = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(x => !x.IsPlayer && x.def.humanlikeFaction && x.HostileTo(player));
            if (hostileFaction == null)
            {
                var def = FactionDefOf.Pirate ?? DefDatabase<FactionDef>.AllDefsListForReading.FirstOrDefault(d => d.permanentEnemy && d.humanlikeFaction);
                hostileFaction = FactionGenerator.NewGeneratedFaction(new FactionGeneratorParms(def, default, true));
                Find.FactionManager.Add(hostileFaction);
            }
            return hostileFaction;
        }

        static Pawn Hostile(Map map, IntVec3 near)
        {
            var p = Colonist(map, near, faction: HostileFaction());
            if (!p.HostileTo(Faction.OfPlayer)) throw new InvalidOperationException("test pawn is not hostile: faction " + p.Faction);
            return p;
        }

        static Pawn AnimalOf(Map map, IntVec3 near, Faction fac)
        {
            var p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Muffalo, fac, forceGenerateNewPawn: true));
            GenSpawn.Spawn(p, CellFinder.StandableCellNear(near, map, 6f), map);
            return p;
        }

        static float Cost(Pawn p, IntVec3 c) => (float)costM.Invoke(null, new object[] { p, c });

        static float Wounds(Pawn p) => p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h => h.Severity);

        static string Diag(Pawn p, Thing beacon) => "dead " + p.Dead + " spawned " + p.Spawned + " downed " + p.Downed + " hostile " + p.HostileTo(Faction.OfPlayer) + " prisoner " + p.IsPrisoner + " dist "
            + (p.Spawned ? (p.Position - beacon.Position).LengthHorizontal.ToString("0.0") : "-") + " beaconSpawned " + beacon.Spawned + " works " + DNDMAreas.DefWorks(beacon.def)
            + " injuries " + string.Join(",", p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Select(h => h.def.defName + "@" + h.Part?.def.defName + "=" + h.Severity.ToString("0.0") + (h.IsPermanent() ? "P" : "")))
            + " other " + string.Join(",", p.health.hediffSet.hediffs.Where(h => !(h is Hediff_Injury)).Select(h => h.def.defName + (h.Part != null ? "@" + h.Part.def.defName : "") + "=" + h.Severity.ToString("0.##")))
            + " pain " + p.health.hediffSet.PainTotal.ToString("0.##") + " moving " + p.health.capacities.GetLevel(PawnCapacityDefOf.Moving).ToString("0.##")
            + " tick " + Find.TickManager.TicksGame + " bucket " + (Math.Abs(beacon.GetHashCode()) % 250);

        /// <summary>
        /// Crush (does not bleed) on every leg: the pawn is downed and stays where it is. The generated pawn's own hediffs go first: an old
        /// scar or a prosthesis on a leg made the crush destroy that leg (full run 29.11.2026: one leg left, a fresh stump in pain shock
        /// that no wound healing can stand back up), so what follows depends only on the two crushes.
        /// </summary>
        static void CrushLegs(Pawn p, float share)
        {
            p.health.RemoveAllHediffs();
            foreach (var part in p.RaceProps.body.GetPartsWithTag(BodyPartTagDefOf.MovingLimbCore))
            {
                var h = HediffMaker.MakeHediff(HediffDef.Named("Crush"), p, part);
                h.Severity = Mathf.Floor(part.def.GetMaxHealth(p) * share);   // never more than the leg holds (health scale varies per pawn)
                p.health.AddHediff(h, part);
            }
        }

        // ------------------------------------------------------------------------------------------------------------------------------
        IEnumerable<int> Defs(TestContext t)
        {
            var m = M;
            t.Check(m != null, "AngelHome module registered");
            if (m == null) yield break;
            int found = 0;
            foreach (var fam in new[] { "Turret", "Mercy", "Tithe", "Vanity" })
                for (int k = 1; k <= 3; k++) if (Th(fam, k) != null) found++;
            for (int k = 1; k <= 3; k++) if (m.GetFloor(k) != null) found++;
            t.Check(found == 15, "all 15 building defs exist (" + found + ")");
            t.Check(DNDMAreas.AreaOf(Th("Turret", 2)) == "AngelHome/Turret" && DNDMAreas.AreaOf(m.GetFloor(1)) == "AngelHome/FeatherFloor", "families are sub areas (" + DNDMAreas.AreaOf(Th("Turret", 2)) + ")");
            t.Check(Th("Mercy", 1).designationCategory == DNDMArchitect.Angels && m.GetFloor(2).designationCategory == DNDMArchitect.Angels, "buildings and floors sit in the Angel's tab");
            var entries = VisibleEntries(DNDMArchitect.Angels)
                .Where(d => (d as Designator_DNDMDropdown)?.Elements.Any(e => (e as Designator_Place)?.PlacingDef?.GetModExtension<DNDMDefExtension>()?.category == "AngelHome") == true).ToList();
            t.Check(entries.Count == 5, "five dropdown entries in the Angel's tab (" + entries.Count + ")");
            var bad = entries.Where(d => d.icon == null || d.icon == BaseContent.BadTex || d.Label.NullOrEmpty() || d.Desc.NullOrEmpty()).Select(d => d.Label ?? "?").ToList();
            t.Check(bad.Count == 0, "each with icon, label and description" + (bad.Count > 0 ? " (missing " + string.Join(", ", bad) + ")" : ""));
            t.Note("labels: " + string.Join(" | ", entries.Select(d => d.Label)));
            string tur = Th("Turret", 1).description, flo = m.GetFloor(1).description;
            bool english = (LanguageDatabase.activeLanguage?.folderName ?? "").StartsWith("English");
            var all = new List<BuildableDef>();
            for (int k = 1; k <= 3; k++) { all.Add(m.GetFloor(k)); foreach (var fam in new[] { "Turret", "Mercy", "Tithe", "Vanity" }) all.Add(Th(fam, k)); }
            var leaks = all.Where(d => d.description.NullOrEmpty() || d.description.Contains("{") || d.description.Contains("DNDM_") || d.label.Contains("DNDM_")).Select(d => d.defName).ToList();
            t.Check(leaks.Count == 0, "no description shows a raw key or an unfilled {n} (" + (leaks.Count == 0 ? "15 looked at" : string.Join(", ", leaks)) + ")");
            if (english)
            {
                t.Check(tur.Contains("20 tiles") && tur.Contains("bruise"), "turret description shows the live numbers: " + tur);
                t.Check(flo.Contains("60 %") && flo.Contains("your colonists"), "floor description shows the live numbers: " + flo);
                t.Check(Th("Mercy", 3).description.Contains("100 HP") && Th("Tithe", 2).description.Contains("15 %") && Th("Vanity", 1).description.Contains("6 cells"), "other descriptions show the live numbers");
            }
            else
            {
                t.Check(tur.Contains("20") && flo.Contains("60 %") && Th("Mercy", 3).description.Contains("100") && Th("Tithe", 2).description.Contains("15 %"), "German descriptions show the live numbers: " + tur);
                t.Check(m.GetFloor(1).label != "Angel's Feather Floor Mk. I" && Th("Turret", 3).label.Contains("Engels"), "German labels (" + Th("Turret", 3).label + ")");
            }
            yield break;
        }

        // ------------------------------------------------------------------------------------------------------------------------------
        IEnumerable<int> FeatherFloor(TestContext t, SettingsGuard g)
        {
            var m = M; var map = t.Map;
            if (!Field(map, 20, 12, out var r)) { t.Check(false, "a free 20x12 area"); yield break; }
            Clear(map, r);
            foreach (var c in r) Paint(map, c, TerrainDefOf.Concrete);
            int zFloor = r.minZ + 2, zPlain = r.minZ + 7;
            var start = new IntVec3(r.minX + 1, 0, zFloor);
            var colonist = KeepP(Colonist(map, start));
            colonist.jobs.StopAll();
            colonist.Position = start; colonist.Notify_Teleported(false, true);
            colonist.drafter.Drafted = true;
            var pirate = KeepP(Hostile(map, start));
            var guest = KeepP(AnimalOf(map, start, Faction.OfPlayer));
            var wild = KeepP(AnimalOf(map, start, null));
            var floorCell = new IntVec3(r.minX + 2, 0, zFloor);
            var xs = new IntVec3(1, 0, 0);

            string[] keys = { "dndm.angelhomeFeatherSpeedI", "dndm.angelhomeFeatherSpeedII", "dndm.angelhomeFeatherSpeedIII" };
            float[] speed = { 0.6f, 0.4f, 0.2f };
            for (int tier = 1; tier <= 3; tier++)
            {
                Paint(map, floorCell, m.GetFloor(tier));
                foreach (var p in new[] { colonist, pirate, guest, wild }) { p.Position = floorCell - xs; p.Notify_Teleported(false, true); }
                // baseline: speed 1 = no slowing at all on the very same cell
                g.Set(keys[tier - 1], 1f); Apply();
                float baseC = Cost(colonist, floorCell), baseP = Cost(pirate, floorCell), baseG = Cost(guest, floorCell);
                g.Set(keys[tier - 1], speed[tier - 1]); Apply();
                float c1 = Cost(colonist, floorCell), p1 = Cost(pirate, floorCell), g1 = Cost(guest, floorCell), w1 = Cost(wild, floorCell);
                float want = 1f / speed[tier - 1];
                t.Check(Mathf.Abs(c1 / baseC - want) < 0.03f * want, "Mk. " + Roman[tier - 1] + ": a colonist's move cost x" + (c1 / baseC).ToString("0.00") + " (want " + want.ToString("0.00") + ")");
                t.Check(Mathf.Abs(p1 - baseP) < 0.01f, "Mk. " + Roman[tier - 1] + ": a hostile pawn pays the normal cost (" + p1 + " / " + baseP + ")");
                t.Check(Mathf.Abs(g1 / baseG - want) < 0.03f * want, "Mk. " + Roman[tier - 1] + ": a colony animal is slowed too (x" + (g1 / baseG).ToString("0.00") + ")");
                t.Check(Mathf.Abs(w1 - Cost(wild, floorCell + xs * 0)) < 0.01f && w1 < baseC * want * 0.9f, "Mk. " + Roman[tier - 1] + ": a wild animal is not slowed (" + w1 + ")");
            }
            // animals off: colony animals walk normally
            Paint(map, floorCell, m.GetFloor(2));
            g.Set("dndm.angelhomeFeatherAnimals", false); Apply();
            float ga = Cost(guest, floorCell);
            g.Set("dndm.angelhomeFeatherSpeedII", 1f); Apply();
            float gaBase = Cost(guest, floorCell);
            g.Set("dndm.angelhomeFeatherSpeedII", 0.4f); Apply();
            t.Check(Mathf.Abs(ga - gaBase) < 0.01f, "with 'also slow colony animals' off the animal pays the normal cost");
            g.Set("dndm.angelhomeFeatherAnimals", true); Apply();

            foreach (var p in new[] { pirate, guest, wild }) { Gone(p); made.Remove(p); }
            // a real walk: 12 cells of Feather Floor Mk. II against 12 cells of plain concrete
            for (int x = r.minX + 2; x <= r.minX + 13; x++) Paint(map, new IntVec3(x, 0, zFloor), m.GetFloor(2));
            var wait = new Wait();
            int[] took = new int[2];
            for (int run = 0; run < 2; run++)
            {
                int z = run == 0 ? zPlain : zFloor;
                var from = new IntVec3(r.minX + 1, 0, z);
                var to = new IntVec3(r.minX + 14, 0, z);
                colonist.drafter.Drafted = false;
                colonist.jobs.StopAll();
                colonist.Position = from; colonist.Notify_Teleported(false, true);
                var job = JobMaker.MakeJob(JobDefOf.Goto, to);
                job.locomotionUrgency = LocomotionUrgency.Jog;
                job.expiryInterval = -1;
                colonist.jobs.StartJob(job, JobCondition.InterruptForced);
                foreach (var y in wait.Until(() => colonist.Position == to, 2400)) yield return y;
                took[run] = wait.Ticks;
                t.Check(wait.Ok, (run == 0 ? "plain" : "feather") + " walk finished in " + took[run] + " ticks");
                colonist.jobs.StopAll();
            }
            float ratio = took[1] / (float)Mathf.Max(1, took[0]);
            t.Check(ratio > 1.8f && ratio < 3.2f, "a real walk takes " + ratio.ToString("0.0") + "x as long on Feather Floor Mk. II (about 2.5 x, took " + took[0] + " / " + took[1] + " ticks)");

            // switch-off rule: family off + "also stop what stands" = the floor does nothing
            g.Set("dndm.offStopsStanding", true); g.Set("dndm.angelhomeOnFeatherFloor", false); Apply();
            float stopped = Cost(colonist, floorCell);
            g.Set("dndm.angelhomeFeatherSpeedII", 1f); g.Set("dndm.angelhomeOnFeatherFloor", true); Apply();
            float plain = Cost(colonist, floorCell);
            t.Check(Mathf.Abs(stopped - plain) < 0.01f, "family switched off (and 'also stop' on): the floor no longer slows");
            g.Set("dndm.offStopsStanding", false); g.Set("dndm.angelhomeFeatherSpeedII", 0.4f); Apply();
            Gone(colonist); made.Remove(colonist);
            foreach (var c in r) Paint(map, c, TerrainDefOf.Concrete);
        }

        // ------------------------------------------------------------------------------------------------------------------------------
        IEnumerable<int> Turret(TestContext t, SettingsGuard g)
        {
            var m = M; var map = t.Map;
            if (!Field(map, 22, 14, out var r)) { t.Check(false, "a free 22x14 area"); yield break; }
            Clear(map, r);
            foreach (var c in r) Paint(map, c, TerrainDefOf.Concrete);
            map.regionAndRoomUpdater.TryRebuildDirtyRegionsAndRooms();
            var cell = r.CenterCell;
            var turret = Keep(Put(map, Th("Turret", 1), cell)) as Building_TurretGun;
            t.Check(turret is Building_DNDMRighteousTurret, "Mk. I is a Building_DNDMRighteousTurret (" + turret?.GetType().Name + ")");
            if (turret == null) yield break;
            t.Check(turret.AttackVerb != null && Mathf.Abs(turret.AttackVerb.verbProps.range - 20f) < 0.01f, "Mk. I range 20 (" + turret.AttackVerb?.verbProps.range + ")");
            t.Check(turret.GetComp<CompPowerTrader>() == null && turret.GetComp<CompRefuelable>() == null && !turret.def.building.ai_combatDangerous, "no power, no ammo, raiders do not avoid it");
            var colonist = KeepP(Colonist(map, cell + new IntVec3(3, 0, 0)));
            colonist.jobs.StopAll();
            colonist.drafter.Drafted = true;
            yield return 5;

            // the target search: the colonist, never the hostile pawn next to the turret
            var pirate = Hostile(map, cell + new IntVec3(1, 0, 1));
            pirate.Position = cell + new IntVec3(2, 0, 0); pirate.Notify_Teleported(false, true);
            var found = turret.TryFindNewTarget();
            t.Check(found.HasThing && found.Thing == colonist, "target search picks the colonist, not the raider two cells away (" + found.Thing + ")");
            Gone(pirate);
            var pirate2 = Hostile(map, cell + new IntVec3(1, 1, 0));
            t.Check(!Building_DNDMRighteousTurret.Wanted(pirate2, m), "Wanted: a hostile pawn is never a target");
            Gone(pirate2);
            foreach (var h in map.mapPawns.AllPawnsSpawned.Where(p => p.HostileTo(Faction.OfPlayer) && !p.Dead).ToList()) Gone(h);

            // animals by setting
            var pet = KeepP(AnimalOf(map, cell + new IntVec3(0, 0, 4), Faction.OfPlayer));
            t.Check(Building_DNDMRighteousTurret.Wanted(pet, m), "Wanted: a colony animal (setting on)");
            g.Set("dndm.angelhomeTurretAnimals", false); Apply();
            t.Check(!Building_DNDMRighteousTurret.Wanted(pet, m), "Wanted: a colony animal is left alone with the setting off");
            g.Set("dndm.angelhomeTurretAnimals", true); Apply();
            Gone(pet); made.Remove(pet);

            // corrective shots: stun and bruises, never lethal
            var wait = new Wait();
            foreach (var y in wait.Until(() => turret.CurrentTarget.Thing == colonist, 700)) yield return y;
            t.Check(wait.Ok, "the turret aims at the colonist (" + wait.Ticks + " ticks)");
            bool stunned = false;
            for (int i = 0; i < 40 && !stunned; i++) { stunned = colonist.stances.stunner.Stunned; if (!stunned) yield return 30; }
            t.Check(stunned, "a corrective hit stuns the colonist");
            yield return 1500;
            float w1 = Wounds(colonist);
            t.Check(w1 > 0f && w1 < 60f, "corrective shots left bruises (wounds " + w1.ToString("0.0") + ")");
            t.Check(!colonist.Dead && !colonist.Downed && colonist.health.summaryHealth.SummaryHealthPercent >= 0.4f, "after 1,500 ticks the colonist is neither downed nor dead (health " + colonist.health.summaryHealth.SummaryHealthPercent.ToString("0.00") + ")");
            yield return 2500;
            t.Check(!colonist.Dead && !colonist.Downed, "after 4,000 ticks of 'correction' the colonist is still up (health " + colonist.health.summaryHealth.SummaryHealthPercent.ToString("0.00") + ", pain " + colonist.health.hediffSet.PainTotal.ToString("0.00") + ")");

            // the off switch: no target, no shot; switched on again it aims again
            t.Check(Flick(turret, false), "the turret has an off switch");
            yield return 60;
            float wOff = Wounds(colonist);
            t.Check(!turret.TryFindNewTarget().IsValid && !turret.CurrentTarget.IsValid, "switched off: no target (" + turret.CurrentTarget + ")");
            bool shotWhileOff = false;
            for (int i = 0; i < 20; i++) { yield return 30; if (colonist.stances.stunner.Stunned || Wounds(colonist) > wOff + 0.01f) shotWhileOff = true; }
            t.Check(!shotWhileOff && !turret.CurrentTarget.IsValid, "switched off: no stun, no new bruise in 600 ticks (wounds " + wOff.ToString("0.0") + " → " + Wounds(colonist).ToString("0.0") + ")");
            Flick(turret, true);
            // the colonist may have wandered off in a mental break meanwhile (pain, being shot): back in front of the turret
            if (colonist.InMentalState) colonist.MentalState.RecoverFromState();
            colonist.Position = cell + new IntVec3(3, 0, 0); colonist.Notify_Teleported(false, true);
            colonist.jobs.StopAll(); colonist.drafter.Drafted = true;
            // (the nearest of its targets: the colonist, or a colony animal of the map that wandered closer)
            var again = turret.TryFindNewTarget();
            foreach (var y in wait.Until(() => turret.CurrentTarget.Thing is Pawn tp && Building_DNDMRighteousTurret.Wanted(tp, m), 700)) yield return y;
            t.Check(again.Thing is Pawn ap && Building_DNDMRighteousTurret.Wanted(ap, m) && wait.Ok,
                "switched on again: it finds and aims at one of yours again (" + again.Thing + ", " + wait.Ticks + " ticks)");

            // real bullets
            foreach (var h in colonist.health.hediffSet.hediffs.Where(h => h is Hediff_Injury).ToList()) colonist.health.RemoveHediff(h);
            g.Set("dndm.angelhomeTurretRealBullets", true); Apply();
            foreach (var y in wait.Until(() => colonist.health.hediffSet.hediffs.Any(h => h.def == HediffDef.Named("Gunshot")), 1800)) yield return y;
            t.Check(wait.Ok, "with real bullets the colonist gets a gunshot wound (" + wait.Ticks + " ticks)");
            colonist.drafter.Drafted = false;
            Gone(colonist); made.Remove(colonist);
            var downed = KeepP(Colonist(map, cell + new IntVec3(0, 0, -4)));
            CrushLegs(downed, 0.9f);
            yield return 5;
            t.Check(downed.Downed, "a colonist with crushed legs is downed");
            t.Check(!Building_DNDMRighteousTurret.Wanted(downed, m), "real bullets: the downed are left alone by default");
            g.Set("dndm.angelhomeTurretDowned", true); Apply();
            t.Check(Building_DNDMRighteousTurret.Wanted(downed, m), "real bullets + 'also shoot the downed': they are targets");
            g.Set("dndm.angelhomeTurretRealBullets", false); Apply();
            t.Check(!Building_DNDMRighteousTurret.Wanted(downed, m), "'shoot the downed' only counts with real bullets");
            Gone(downed); made.Remove(downed);
            g.Set("dndm.angelhomeTurretDowned", false); Apply();

            // tiers: Mk. II / III are 2x2 with their ranges
            Gone(turret); made.Remove(turret);
            for (int tier = 2; tier <= 3; tier++)
            {
                var big = Keep(Put(map, Th("Turret", tier), cell + new IntVec3(-4, 0, 0))) as Building_TurretGun;
                float want = tier == 2 ? 26f : 32f;
                t.Check(big != null && big.def.size == new IntVec2(2, 2) && Mathf.Abs(big.AttackVerb.verbProps.range - want) < 0.01f, "Mk. " + Roman[tier - 1] + " is 2x2 with range " + want);
                Gone(big); made.Remove(big);
            }
            foreach (var c in r) Paint(map, c, TerrainDefOf.Concrete);
            DNDMTestKit.Calm(t, map);
        }

        // ------------------------------------------------------------------------------------------------------------------------------
        IEnumerable<int> Mercy(TestContext t, SettingsGuard g)
        {
            var m = M; var map = t.Map;
            if (!Field(map, 40, 30, out var r)) { t.Check(false, "a free 40x30 area"); yield break; }
            Clear(map, r);
            var cell = r.CenterCell;
            float[] rate = { 10f, 30f, 100f };
            var own = KeepP(Colonist(map, cell + new IntVec3(7, 0, 0)));
            own.equipment?.DestroyAllEquipment();   // an armed drafted colonist would shoot the downed enemy and spoil the numbers
            own.jobs.StopAll(); own.drafter.Drafted = true;
            var ownHed = HediffMaker.MakeHediff(HediffDef.Named("Crush"), own, own.health.hediffSet.GetNotMissingParts().First(p => p.def == BodyPartDefOf.Torso));
            ownHed.Severity = 6f; own.health.AddHediff(ownHed, ownHed.Part);
            float ownBefore = Wounds(own);

            for (int tier = 1; tier <= 2; tier++)
            {
                var beacon = Keep(Put(map, Th("Mercy", tier), cell));
                var enemy = KeepP(Hostile(map, cell + new IntVec3(0, 0, 3)));
                enemy.jobs.StopAll();
                CrushLegs(enemy, 0.9f);
                yield return 5;
                t.Check(enemy.Downed && enemy.HostileTo(Faction.OfPlayer), "Mk. " + Roman[tier - 1] + " test: a downed hostile pawn near the beacon");
                float before = Wounds(enemy);
                string diag0 = Diag(enemy, beacon);
                yield return 1000;
                float drop = before - Wounds(enemy);
                if (drop < 0.5f) t.Note("no healing; before: " + diag0 + " | after: " + Diag(enemy, beacon));
                float want = rate[tier - 1] * 1000f / 2500f;
                t.Check(drop > want * 0.7f && drop < want * 1.3f, "Mk. " + Roman[tier - 1] + " heals the enemy " + drop.ToString("0.0") + " HP in 1,000 ticks (want about " + want.ToString("0.0") + ")");
                t.Check(Mathf.Abs(Wounds(own) - ownBefore) < 0.5f, "your own colonist's wound is untouched (" + Wounds(own).ToString("0.00") + " / " + ownBefore.ToString("0.00") + ")");
                if (tier == 1)
                {
                    // out of range: move the enemy beyond 10 cells
                    enemy.Position = cell + new IntVec3(0, 0, 15); enemy.Notify_Teleported(false, true);
                    float b2 = Wounds(enemy);
                    yield return 600;
                    t.Check(b2 - Wounds(enemy) < 0.2f, "outside the radius nothing heals (" + (b2 - Wounds(enemy)).ToString("0.00") + ")");
                    // switch-off rule
                    enemy.Position = cell + new IntVec3(0, 0, 3); enemy.Notify_Teleported(false, true);
                    g.Set("dndm.offStopsStanding", true); g.Set("dndm.angelhomeOnMercy", false); Apply();
                    float b3 = Wounds(enemy);
                    yield return 600;
                    t.Check(b3 - Wounds(enemy) < 0.2f, "family off + 'also stop': the beacon stops (" + (b3 - Wounds(enemy)).ToString("0.00") + ")");
                    g.Set("dndm.offStopsStanding", false); g.Set("dndm.angelhomeOnMercy", true); Apply();
                    // the off switch on the beacon
                    t.Check(Flick(beacon, false), "the beacon has an off switch");
                    float b4 = Wounds(enemy);
                    yield return 600;
                    t.Check(b4 - Wounds(enemy) < 0.2f && beacon.GetInspectString().Contains("DNDM_AngelSwitchedOff".Translate().Resolve()),
                        "switched off: the beacon heals nothing and says so (" + (b4 - Wounds(enemy)).ToString("0.00") + ")");
                    Flick(beacon, true);
                    float b5 = Wounds(enemy);
                    yield return 600;
                    t.Check(b5 - Wounds(enemy) > 0.5f, "switched on again: it heals again (" + (b5 - Wounds(enemy)).ToString("0.00") + " HP in 600 ticks)");
                    ownBefore = Wounds(own);   // the own colonist heals by itself meanwhile (natural healing, not the beacon)
                }
                Gone(enemy); made.Remove(enemy); Gone(beacon); made.Remove(beacon);
            }

            // Mk. III: stands the downed back up (and the setting that turns it off)
            var b3k = Keep(Put(map, Th("Mercy", 3), cell));
            for (int pass = 0; pass < 2; pass++)
            {
                bool revive = pass == 0;
                g.Set("dndm.angelhomeMercyRevive", revive); Apply();
                var enemy = KeepP(Hostile(map, cell + new IntVec3(0, 0, 4)));
                enemy.jobs.StopAll();
                CrushLegs(enemy, 0.9f);
                yield return 5;
                float before = Wounds(enemy);
                bool wasDowned = enemy.Downed;
                string diag3 = Diag(enemy, b3k);
                yield return 300;
                float drop = before - Wounds(enemy);
                t.Note("Mk. III pass " + pass + " before: " + diag3 + " | after: " + Diag(enemy, b3k));
                if (revive) t.Check(wasDowned && drop > before * 0.8f && !enemy.Downed, "Mk. III with 'stands the downed back up': downed enemy healed " + drop.ToString("0.0") + " HP of " + before.ToString("0") + " in 300 ticks and is up (downed " + enemy.Downed + ")");
                else t.Check(wasDowned && drop < 25f && drop < before * 0.6f, "Mk. III with the setting off: only the plain 100 HP an hour (" + drop.ToString("0.0") + " HP in 300 ticks)");
                Gone(enemy); made.Remove(enemy);
            }
            g.Set("dndm.angelhomeMercyRevive", true); Apply();
            Gone(b3k); made.Remove(b3k);
            Gone(own); made.Remove(own);
        }

        // ------------------------------------------------------------------------------------------------------------------------------
        static int Count(Map map, ThingDef d) => map.listerThings.ThingsOfDef(d).Where(x => x.Spawned).Sum(x => x.stackCount);

        IEnumerable<int> Tithe(TestContext t, SettingsGuard g, Action<int> jumped)
        {
            var m = M; var map = t.Map;
            if (!Field(map, 12, 8, out var r)) { t.Check(false, "a free 12x8 area"); yield break; }
            Clear(map, r);
            var cell = r.CenterCell;
            var silverBase = Count(map, ThingDefOf.Silver);
            Keep(Drop(map, ThingDefOf.Silver, 1000, cell + new IntVec3(-3, 0, 0)));
            Keep(Drop(map, ThingDefOf.Silver, 500, cell + new IntVec3(0, 0, 2)));
            Keep(Drop(map, ThingDefOf.Silver, 200, cell + new IntVec3(3, 0, -2)));
            Keep(Drop(map, ThingDefOf.Gold, 100, cell + new IntVec3(2, 0, 3)));
            yield return 2;
            int total = Count(map, ThingDefOf.Silver);
            int gold0 = Count(map, ThingDefOf.Gold);
            t.Check(total == silverBase + 1700, "1,700 silver dropped on the map (" + (total - silverBase) + " new)");

            // the numbers
            int taken = CompDNDMTithe.Collect(map, 2);
            int after = Count(map, ThingDefOf.Silver);
            int wantTaken = (int)Math.Floor(total * 0.15);
            t.Check(taken == wantTaken && total - after == wantTaken, "Mk. II tithes 15 % of the silver on the map: " + (total - after) + " of " + total + " (want " + wantTaken + ")");
            t.Check(Count(map, ThingDefOf.Gold) == gold0, "gold is left alone by default");
            g.Set("dndm.angelhomeTitheGold", true); Apply();
            int gBefore = Count(map, ThingDefOf.Gold);
            CompDNDMTithe.Collect(map, 1);
            t.Check(Count(map, ThingDefOf.Gold) == gBefore - (int)Math.Floor(gBefore * 0.05), "with 'also tithe gold' 5 % of the gold goes too (" + gBefore + " to " + Count(map, ThingDefOf.Gold) + ")");
            g.Set("dndm.angelhomeTitheGold", false); Apply();
            // keep rule: a 90 % share with 50 % to keep takes only half
            g.Set("dndm.angelhomeTithePercentIII", 0.9f); g.Set("dndm.angelhomeTitheKeep", 0.5f); Apply();
            int b4 = Count(map, ThingDefOf.Silver);
            CompDNDMTithe.Collect(map, 3);
            int a4 = Count(map, ThingDefOf.Silver);
            t.Check(Math.Abs((b4 - a4) - (int)Math.Floor(b4 * 0.5)) <= 1, "the 'always keep' share holds: took " + (b4 - a4) + " of " + b4 + " (at most half)");
            g.Set("dndm.angelhomeTithePercentIII", 0.4f); g.Set("dndm.angelhomeTitheKeep", 0.1f); Apply();

            // a box built during the midnight hour waits for the next midnight (review 2.1: it used to take its share at once)
            int jumpTotal = 0;
            int h0 = GenLocalDate.HourInteger(map);
            int toMidnight = ((24 - h0) % 24) * 2500;
            if (toMidnight > 0) { Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + toMidnight); jumpTotal += toMidnight; jumped(jumpTotal); }
            var fresh = Keep(Put(map, Th("Tithe", 3), cell + new IntVec3(-3, 0, -3)));
            var fc = fresh.TryGetComp<CompDNDMTithe>();
            int s0 = Count(map, ThingDefOf.Silver);
            fc?.CompTickRare();
            t.Check(GenLocalDate.HourInteger(map) == 0 && fc != null && fc.LastDay == CompDNDMTithe.DayKey(map) && Count(map, ThingDefOf.Silver) == s0,
                "a Mk. III box built at " + GenLocalDate.HourInteger(map) + ":xx takes nothing until the next midnight (" + s0 + " → " + Count(map, ThingDefOf.Silver) + ")");
            g.Set("dndm.angelhomeTitheGold", true); Apply();
            string goldLine = fresh.GetInspectString();
            string goldWant = AngelHomeModule.Fmt("DNDM_AngelHome_Inspect_TitheGold", DNDMText.Dec(AngelHomeModule.At(m.tithePercent, 3) * 100f, "0.#") + " %");
            t.Check(goldLine.Contains(goldWant), "with 'also tithe gold' the inspect line names the gold too: " + goldLine.Replace("\n", " / "));
            g.Set("dndm.angelhomeTitheGold", false); Apply();
            Gone(fresh); made.Remove(fresh);

            // the off switch: a box switched off at midnight takes nothing (and switching it on in the same hour does not either);
            // switched on, it takes its share at the next midnight
            {
                int hh = GenLocalDate.HourInteger(map);
                int toEve = ((23 - hh + 24) % 24) * 2500;
                if (toEve > 0) { Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + toEve); jumpTotal += toEve; jumped(jumpTotal); }
                var offBox = Keep(Put(map, Th("Tithe", 2), cell + new IntVec3(3, 0, 3)));
                var oc = offBox.TryGetComp<CompDNDMTithe>();
                t.Check(Flick(offBox, false), "the tithe box has an off switch");
                Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 2500); jumpTotal += 2500; jumped(jumpTotal);
                int sOff = Count(map, ThingDefOf.Silver);
                oc.CompTickRare();
                t.Check(GenLocalDate.HourInteger(map) == 0 && Count(map, ThingDefOf.Silver) == sOff && oc.LastDay == CompDNDMTithe.DayKey(map),
                    "switched off at midnight (" + GenLocalDate.HourInteger(map) + ":xx): the box takes nothing (" + sOff + " → " + Count(map, ThingDefOf.Silver) + ")");
                Flick(offBox, true);
                oc.CompTickRare();
                t.Check(Count(map, ThingDefOf.Silver) == sOff, "switched on in the same midnight hour: still nothing taken that day");
                Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 24 * 2500); jumpTotal += 24 * 2500; jumped(jumpTotal);
                int sOn = Count(map, ThingDefOf.Silver);
                oc.CompTickRare();
                int wantOn = (int)Math.Floor(sOn * 0.15);
                t.Check(Math.Abs((sOn - Count(map, ThingDefOf.Silver)) - wantOn) <= 1, "switched on: the next midnight it takes 15 % again (" + (sOn - Count(map, ThingDefOf.Silver)) + " of " + sOn + ")");
                Gone(offBox); made.Remove(offBox);
            }

            // at midnight, by itself, once a day: jump the clock to the evening, then let the hours pass
            var box = Keep(Put(map, Th("Tithe", 1), cell + new IntVec3(0, 0, -3)));
            int hour = GenLocalDate.HourInteger(map);
            int jump = ((23 - hour + 24) % 24) * 2500;
            if (jump > 0) { Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + jump); jumpTotal += jump; jumped(jumpTotal); }
            yield return 30;
            int before = Count(map, ThingDefOf.Silver);
            var wait = new Wait();
            foreach (var y in wait.Until(() => Count(map, ThingDefOf.Silver) < before, 5600)) yield return y;
            int got = before - Count(map, ThingDefOf.Silver);
            int want1 = (int)Math.Floor(before * 0.05);
            t.Check(wait.Ok && Math.Abs(got - want1) <= 1, "at midnight the Mk. I box takes 5 %: " + got + " of " + before + " (want " + want1 + ") after " + wait.Ticks + " ticks, hour now " + GenLocalDate.HourInteger(map));
            int mid = Count(map, ThingDefOf.Silver);
            yield return 900;
            t.Check(Count(map, ThingDefOf.Silver) == mid, "only once per day (still " + Count(map, ThingDefOf.Silver) + " / " + mid + ")");
            Gone(box); made.Remove(box);
        }

        // ------------------------------------------------------------------------------------------------------------------------------
        IEnumerable<int> Vanity(TestContext t, SettingsGuard g)
        {
            var m = M; var map = t.Map;
            if (!Field(map, 30, 24, out var r)) { t.Check(false, "a free 30x24 area"); yield break; }
            Clear(map, r);
            var pretty = DefDatabase<TerrainDef>.AllDefsListForReading.Where(d => d.BuildableByPlayer && d.GetStatValueAbstract(StatDefOf.Beauty) >= 4f && d.passability == Traversability.Standable)
                .OrderByDescending(d => d.GetStatValueAbstract(StatDefOf.Beauty)).FirstOrDefault() ?? TerrainDefOf.Concrete;
            foreach (var c in r) Paint(map, c, pretty);
            var inner = CellRect.CenteredOn(r.CenterCell + new IntVec3(-8, 0, 0), 4, 4);   // an 4x4 room west
            var room = BuildRoom(map, inner, made);
            map.regionAndRoomUpdater.TryRebuildDirtyRegionsAndRooms();
            var probe = inner.CenterCell;
            var far = r.CenterCell + new IntVec3(10, 0, 8);                                   // open ground, 18+ cells away from the mirror
            float b0 = BeautyUtility.CellBeauty(probe, map), f0 = BeautyUtility.CellBeauty(far, map);
            float rb0 = probe.GetRoom(map).GetStat(RoomStatDefOf.Beauty);
            t.Check(b0 > 0f && f0 > 0f, "before the mirror both cells are beautiful (" + b0 + " / " + f0 + " on " + pretty.defName + ")");
            t.Check(rb0 > 0f, "and so is the room (beauty " + rb0.ToString("0.00") + ")");

            var mirror = Keep(Put(map, Th("Vanity", 1), inner.Min));
            yield return 5;
            float b1 = BeautyUtility.CellBeauty(probe, map), f1 = BeautyUtility.CellBeauty(far, map);
            t.Check(Mathf.Abs(b1 + b0) < 0.001f, "Mk. I: a cell within 6 of the mirror counts backwards (" + b0 + " to " + b1 + ")");
            t.Check(Mathf.Abs(f1 - f0) < 0.001f, "a cell far away is unaffected (" + f0 + " / " + f1 + ")");
            float rb1 = probe.GetRoom(map).GetStat(RoomStatDefOf.Beauty);
            t.Check(rb1 < 0f, "the room's beauty (and so its impressiveness) is negative now (" + rb0.ToString("0.00") + " to " + rb1.ToString("0.00") + ")");

            // switch-off rule: the beauty comes back
            g.Set("dndm.offStopsStanding", true); g.Set("dndm.angelhomeOnVanity", false); Apply();
            yield return 600;
            float b2 = BeautyUtility.CellBeauty(probe, map);
            t.Check(Mathf.Abs(b2 - b0) < 0.001f && probe.GetRoom(map).GetStat(RoomStatDefOf.Beauty) > 0f, "family off + 'also stop': the mirror stops, beauty is back (" + b2 + ", " + AngelHomeVanity.Describe() + ")");
            g.Set("dndm.offStopsStanding", false); g.Set("dndm.angelhomeOnVanity", true); Apply();
            yield return 600;
            t.Check(BeautyUtility.CellBeauty(probe, map) < 0f, "and flips again when the family is back on");

            // the off switch: beauty is back at once (rooms included), and flips again when switched on
            t.Check(Flick(mirror, false), "the mirror has an off switch");
            yield return 2;
            t.Check(Mathf.Abs(BeautyUtility.CellBeauty(probe, map) - b0) < 0.001f && probe.GetRoom(map).GetStat(RoomStatDefOf.Beauty) > 0f,
                "switched off: the mirror no longer inverts, the room is beautiful again (" + BeautyUtility.CellBeauty(probe, map) + ")");
            Flick(mirror, true);
            yield return 2;
            t.Check(BeautyUtility.CellBeauty(probe, map) < 0f && probe.GetRoom(map).GetStat(RoomStatDefOf.Beauty) < 0f, "switched on again: it inverts again");

            // Mk. III reaches 16 cells: a cell 12 away flips with Mk. III but not with Mk. I
            Gone(mirror); made.Remove(mirror);
            yield return 5;
            t.Check(Mathf.Abs(BeautyUtility.CellBeauty(probe, map) - b0) < 0.001f, "removing the mirror restores the beauty at once");
            var mid = inner.Min + new IntVec3(12, 0, 0);
            float m0 = BeautyUtility.CellBeauty(mid, map);
            var mk1 = Keep(Put(map, Th("Vanity", 1), inner.Min));
            yield return 5;
            t.Check(Mathf.Abs(BeautyUtility.CellBeauty(mid, map) - m0) < 0.001f, "Mk. I does not reach a cell 12 away");
            Gone(mk1); made.Remove(mk1);
            var mk3 = Keep(Put(map, Th("Vanity", 3), inner.Min));
            yield return 5;
            t.Check(Mathf.Abs(BeautyUtility.CellBeauty(mid, map) + m0) < 0.001f, "Mk. III reaches 16 cells: the cell 12 away flips (" + m0 + " to " + BeautyUtility.CellBeauty(mid, map) + ")");
            Gone(mk3); made.Remove(mk3);
            t.Check(!AngelHomeVanity.Any, "no mirror is left in the cache");
            // a game that is left keeps its things spawned: the reset at the next game start drops its mirrors
            var stale = Keep(Put(map, Th("Vanity", 1), inner.Min));
            yield return 5;
            t.Check(AngelHomeVanity.Any && BeautyUtility.CellBeauty(probe, map) < 0f, "a mirror again: the cell counts backwards");
            DNDMAngel.ResetGameStatics();
            t.Check(!AngelHomeVanity.Any && Mathf.Abs(BeautyUtility.CellBeauty(probe, map) - b0) < 0.001f,
                "the game reset (new game / load) forgets every mirror: nothing of an old game inverts the new one's beauty (" + BeautyUtility.CellBeauty(probe, map) + ")");
            Gone(stale); made.Remove(stale);
            t.Check(!AngelHomeVanity.Any, "and removing it afterwards leaves nothing behind");
            foreach (var c in r) Paint(map, c, TerrainDefOf.Concrete);
        }
    }
}
#endif
