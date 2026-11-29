#if JB_TESTS
// v22 "small" package: three suites that prove the real effects.
//   dndm.angelcats   Choir and Herald per threat category (an extra manhunter pack really spawns, the Herald factor really comes out)
//   dndm.prodoutput  output factor for single stacks / oversize stacks / packed buildings, and the Devil's shelf summary and window
//   dndm.temperature devices of one room add up (two heaters heat beyond one heater's target), the cap, reach, off/removed devices
//   JBFramework/tools/jbmod <DNDM> test dndm.angelcats,dndm.prodoutput,dndm.temperature <label>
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
    // =====================================================================================================================
    sealed class AngelCatsSuite : KitTestSuite
    {
        public override string Name => "dndm.angelcats";
        public override int MaxTicks => 20000;
        const string K = "dndm.angelthreats";

        readonly List<Thing> made = new List<Thing>();
        Thing Keep(Thing x) { if (x != null) made.Add(x); return x; }
        static ThingDef D(string fam, int tier) => T("DNDM_AngelThreats_" + fam + "_Mk" + KitTiers.Roman(tier));

        sealed class Snap
        {
            readonly Map map;
            readonly HashSet<int> things;
            readonly HashSet<Lord> lords;
            readonly HashSet<Letter> letters;
            public Snap(Map m)
            {
                map = m;
                things = new HashSet<int>(m.listerThings.AllThings.Select(x => x.thingIDNumber));
                lords = new HashSet<Lord>(m.lordManager.lords);
                letters = new HashSet<Letter>(Find.LetterStack.LettersListForReading);
            }
            public List<Pawn> NewPawns() => map.mapPawns.AllPawnsSpawned.Where(p => !things.Contains(p.thingIDNumber) && p.Faction != Faction.OfPlayer).ToList();
            public int NewManhunters() => NewPawns().Count(p => p.MentalStateDef == MentalStateDefOf.ManhunterPermanent);
            public int NewLords() => map.lordManager.lords.Count(l => !lords.Contains(l));
            public void Clean()
            {
                for (int pass = 0; pass < 2; pass++)
                    foreach (var x in map.listerThings.AllThings.Where(x => !things.Contains(x.thingIDNumber)).ToList())
                    {
                        if (x.Destroyed || x.Faction == Faction.OfPlayer && !(x is Pawn)) continue;
                        if (x is Pawn p && p.Faction == Faction.OfPlayer) continue;
                        if (x.def.category == ThingCategory.Plant || x.def.category == ThingCategory.Filth || x.def.category == ThingCategory.Mote) continue;
                        if (!x.def.destroyable) { if (x.Spawned) x.DeSpawn(); continue; }
                        Gone(x);
                    }
                foreach (var l in map.lordManager.lords.Where(l => !lords.Contains(l)).ToList()) map.lordManager.RemoveLord(l);
                foreach (var l in Find.LetterStack.LettersListForReading.Where(l => !letters.Contains(l)).ToList()) Find.LetterStack.RemoveLetter(l);
            }
        }

        static IncidentParms Pack(Map map, float pts) => new IncidentParms { target = map, points = pts, forced = true };

        /// <summary>Fires an incident the way the storyteller does (Storyteller.TryFire: its own threats and the incident queue).</summary>
        internal static bool Story(IncidentDef d, IncidentParms p) => Find.Storyteller.TryFire(new FiringIncident(d, null, p));

        /// <summary>Fires the manhunter pack through the storyteller up to four times until one arrives (the animal kind and the entry cell are random).</summary>
        static bool Fire(Func<IncidentParms> parms, out IncidentParms used, bool direct = false)
        {
            used = null;
            for (int i = 0; i < 4; i++)
            {
                Patch_AngelChoir.LastExtras = 0;
                used = parms();
                if (direct ? IncidentDefOf.ManhunterPack.Worker.TryExecute(used) : Story(IncidentDefOf.ManhunterPack, used)) return true;
            }
            return false;
        }

        public override IEnumerable<int> Run(TestContext t)
        {
            var g = new SettingsGuard();
            Snap snap = null;
            try
            {
                snap = new Snap(t.Map);
                foreach (var y in Body(t, g)) yield return y;
            }
            finally
            {
                g.Restore();
                foreach (var x in Enumerable.Reverse(made)) Gone(x);
                made.Clear();
                snap?.Clean();
            }
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            var m = AngelThreatsModule.Instance;
            var map = t.Map;
            t.Check(m != null && m.Available, "AngelThreats module registered");
            if (m == null) yield break;
            Calm(t, map);
            if (!Field(map, 10, 6, out var r)) { t.Check(false, "a free 10x6 area"); yield break; }
            Clear(map, r);
            g.Section("angelthreats", true);
            g.Set("dndm.angelTierFactor1", 3f); g.Set("dndm.angelTierFactor2", 5f); g.Set("dndm.angelTierFactor3", 10f);
            g.Set(K + "MaxPoints", 20000f);
            Apply();

            // 0. the categories ----------------------------------------------------------------------------------------------------------
            t.Check(AngelThreatsFire.CategoryOf(IncidentDefOf.RaidEnemy) == AngelThreatCat.Raid, "RaidEnemy is a raid");
            t.Check(AngelThreatsFire.CategoryOf(IncidentDefOf.ManhunterPack) == AngelThreatCat.Manhunter, "ManhunterPack is a manhunter threat");
            t.Check(AngelThreatsFire.CategoryOf(IncidentDefOf.Infestation) == AngelThreatCat.Infestation, "Infestation is an infestation");
            t.Check(AngelThreatsFire.CategoryOf(IncidentDefOf.RaidFriendly) == null, "friendly raids are no threat");
            t.Check(AngelThreatsFire.CategoryOf(IncidentDefOf.TraderCaravanArrival) == null, "a trader caravan is no threat");
            var mech = DefDatabase<IncidentDef>.GetNamedSilentFail("MechCluster");
            if (mech != null) t.Check(AngelThreatsFire.CategoryOf(mech) == AngelThreatCat.MechCluster, "MechCluster is a mech cluster");
            var anom = DefDatabase<IncidentDef>.AllDefsListForReading.FirstOrDefault(d => d.IsAnomalyIncident && AngelThreatsFire.IsThreat(d));
            if (anom != null) t.Check(AngelThreatsFire.CategoryOf(anom) == AngelThreatCat.Anomaly || AngelThreatsFire.CategoryOf(anom) == AngelThreatCat.Manhunter,
                anom.defName + " is an anomaly (or manhunter-like) threat (" + AngelThreatsFire.CategoryOf(anom) + ")");

            // 1. Choir brings an extra manhunter pack (default on) ------------------------------------------------------------------------
            {
                var snapOne = new Snap(map);
                bool ok = Fire(() => Pack(map, 600f), out _);
                int single = snapOne.NewManhunters();
                t.Check(ok && Patch_AngelChoir.LastExtras == 0 && single > 0, "no Choir: one pack (" + single + " animals)");
                snapOne.Clean();
                yield return 1;

                var ch = Keep(Put(map, D("Choir", 1), r.Min + new IntVec3(1, 0, 1)));
                t.Check(m.ChoirCounts(AngelThreatCat.Manhunter) && !m.ChoirCounts(AngelThreatCat.Infestation), "defaults: manhunters bring company, infestations do not");
                var s = new Snap(map);
                ok = Fire(() => Pack(map, 600f), out var used);
                int animals = s.NewManhunters();
                t.Check(ok && Patch_AngelChoir.LastExtras == 1 && Patch_AngelChoir.LastCategory == AngelThreatCat.Manhunter,
                    "Choir Mk. I: one manhunter pack + 1 extra pack (extras " + Patch_AngelChoir.LastExtras + ", " + animals + " manhunting animals)");
                t.Check(animals >= 2, "two packs of animals really spawned (" + animals + ")");
                s.Clean();
                // a pack somebody calls with points of their own (a ritual, an ability, another mod's direct call) comes alone
                s = new Snap(map);
                ok = Fire(() => Pack(map, 600f), out used, direct: true);
                t.Check(ok && Patch_AngelChoir.LastExtras == 0, "a pack not fired by the storyteller (direct call, own points) comes alone (extras " + Patch_AngelChoir.LastExtras + ")");
                t.Check(ch.GetInspectString().IndexOf(m.CatList(m.choirCat), StringComparison.OrdinalIgnoreCase) >= 0,
                    "inspect names the categories (\"" + ch.GetInspectString().Replace("\n", " | ") + "\")");
                s.Clean();
                yield return 1;

                // 2. switched off -> alone
                g.Set(K + "ChoirCatManhunter", false); Apply();
                s = new Snap(map);
                ok = Fire(() => Pack(map, 600f), out used);
                t.Check(ok && Patch_AngelChoir.LastExtras == 0, "choirCat[Manhunter] off: the pack comes alone (extras " + Patch_AngelChoir.LastExtras + ")");
                s.Clean();
                g.Set(K + "ChoirCatManhunter", true); Apply();
                yield return 1;

                // non-raid cap: Mk. III brings 4 for raids but at most choirNonRaidMax (2) for a pack
                Gone(ch);
                var ch3 = Keep(Put(map, D("Choir", 3), r.Min + new IntVec3(1, 0, 1)));
                s = new Snap(map);
                ok = Fire(() => Pack(map, 600f), out used);
                t.Check(ok && Patch_AngelChoir.LastExtras == 2, "Choir Mk. III (4 extra raids): a pack gets at most the cap of 2 (" + Patch_AngelChoir.LastExtras + ")");
                s.Clean();
                g.Set(K + "ChoirNonRaidMax", 3f); Apply();
                s = new Snap(map);
                ok = Fire(() => Pack(map, 600f), out used);
                t.Check(ok && Patch_AngelChoir.LastExtras == 3, "cap 3: three extra packs (" + Patch_AngelChoir.LastExtras + ")");
                s.Clean();
                g.Set(K + "ChoirNonRaidMax", 2f); Apply();
                yield return 1;

                // the Summoning Circle / Trumpet way of firing stays alone
                s = new Snap(map);
                Patch_AngelChoir.LastExtras = 0;
                used = Pack(map, 600f);
                ok = false;
                for (int i = 0; i < 4 && !ok; i++) { used = Pack(map, 600f); ok = AngelThreatsFire.Fire(IncidentDefOf.ManhunterPack, used, choirJoins: false); }
                t.Check(ok && Patch_AngelChoir.LastExtras == 0, "fired the way the Summoning Circle fires: alone (extras " + Patch_AngelChoir.LastExtras + ")");
                s.Clean();
                Gone(ch3);
                yield return 1;
            }

            // 3. infestation: off by default, on when switched on ----------------------------------------------------------------------------
            {
                var ch = Keep(Put(map, D("Choir", 1), r.Min + new IntVec3(1, 0, 1)));
                var s = new Snap(map);
                Patch_AngelChoir.LastExtras = 0;
                bool ok = false;
                for (int i = 0; i < 3 && !ok; i++)
                    ok = Story(IncidentDefOf.Infestation, new IncidentParms { target = map, points = 500f, forced = true });
                t.Check(!ok || Patch_AngelChoir.LastExtras == 0, "infestation (default off): no extra copy (fired " + ok + ", extras " + Patch_AngelChoir.LastExtras + ")");
                s.Clean();
                g.Set(K + "ChoirCatInfestation", true); Apply();
                s = new Snap(map);
                ok = false;
                for (int i = 0; i < 4 && !ok; i++)
                {
                    Patch_AngelChoir.LastExtras = 0;
                    ok = Story(IncidentDefOf.Infestation, new IncidentParms { target = map, points = 500f, forced = true });
                }
                if (ok) t.Check(Patch_AngelChoir.LastExtras == 1 && Patch_AngelChoir.LastCategory == AngelThreatCat.Infestation, "infestation switched on: one extra copy (" + Patch_AngelChoir.LastExtras + ")");
                else t.Note("no infestation could be placed on this test map; the infestation copy was not checked");
                s.Clean();
                // the colonist's Infestation ability and the insect jelly ritual call the worker themselves, with their own points: no copies
                s = new Snap(map);
                bool okDirect = false;
                for (int i = 0; i < 4 && !okDirect; i++)
                {
                    Patch_AngelChoir.LastExtras = 0;
                    okDirect = IncidentDefOf.Infestation.Worker.TryExecute(new IncidentParms { target = map, points = 210f, forced = false });
                }
                if (okDirect) t.Check(Patch_AngelChoir.LastExtras == 0, "an infestation called directly (ability, jelly ritual: own points) gets no extra copy (" + Patch_AngelChoir.LastExtras + ")");
                else t.Note("no direct infestation could be placed on this test map");
                s.Clean();
                g.Set(K + "ChoirCatInfestation", false); Apply();
                Gone(ch);
                yield return 1;
            }

            // 4. Herald per category -------------------------------------------------------------------------------------------------------
            {
                float p0 = StorytellerUtility.DefaultThreatPointsNow(map);
                var he = Keep(Put(map, D("Herald", 1), r.Min + new IntVec3(3, 0, 1)));
                float p1 = StorytellerUtility.DefaultThreatPointsNow(map);
                t.Check(Mathf.Abs(p1 - p0 * 3f) < 0.5f, "Herald Mk. I: x3 (" + p0.ToString("0.#") + " -> " + p1.ToString("0.#") + ")");
                // default: the Herald counts for manhunters: nothing is taken out
                Patch_AngelHeraldCategories.LastBefore = Patch_AngelHeraldCategories.LastAfter = 0f;
                var parms = Pack(map, p1);
                Story(IncidentDefOf.ManhunterPack, parms);
                t.Check(Mathf.Abs(parms.points - p1) < 0.01f && Patch_AngelHeraldCategories.LastBefore == 0f, "Herald counts for manhunters (default): the pack keeps its x3 points (" + parms.points.ToString("0.#") + ")");
                var s = new Snap(map);
                s.Clean();

                g.Set(K + "HeraldCatManhunter", false); Apply();
                parms = Pack(map, p1);
                bool firedStory = Story(IncidentDefOf.ManhunterPack, parms);
                t.Check(firedStory, "the storyteller could fire the pack");
                t.Check(Mathf.Abs(parms.points - p0) < 0.5f, "Herald off for manhunters: the pack's points come back to the unboosted " + p0.ToString("0.#") + " (" + parms.points.ToString("0.#") + ")");
                t.Check(Mathf.Abs(Patch_AngelHeraldCategories.LastBefore - p1) < 0.5f && Mathf.Abs(Patch_AngelHeraldCategories.LastAfter - p0) < 0.5f, "the patch saw " + Patch_AngelHeraldCategories.LastBefore.ToString("0.#") + " and wrote " + Patch_AngelHeraldCategories.LastAfter.ToString("0.#"));
                s.Clean();
                // a raid is a different category: still x3
                var foe = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => f.def == FactionDefOf.Pirate && !f.defeated && f.HostileTo(Faction.OfPlayer));
                if (foe != null)
                {
                    var rp = new IncidentParms { target = map, faction = foe, points = p1, forced = true, raidStrategy = RaidStrategyDefOf.ImmediateAttack, raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn };
                    Story(IncidentDefOf.RaidEnemy, rp);
                    t.Check(Mathf.Abs(rp.points - p1) < 0.5f, "a raid keeps the Herald's x3 when only manhunters are switched off (" + rp.points.ToString("0.#") + ")");
                    new Snap(map).Clean();
                }
                // fixed points of a ritual, an ability or another mod's direct call never carried the Herald's factor: left alone
                Patch_AngelHeraldCategories.LastBefore = 0f;
                parms = new IncidentParms { target = map, points = 320f, forced = false };
                IncidentDefOf.ManhunterPack.Worker.TryExecute(parms);
                t.Check(Mathf.Abs(parms.points - 320f) < 0.01f && Patch_AngelHeraldCategories.LastBefore == 0f,
                    "a direct call with its own 320 points keeps them, the Herald correction does not divide them (" + parms.points.ToString("0.#") + ")");
                s.Clean();
                // what the Angel's own buildings fire is left alone
                bool fired = false;
                for (int i = 0; i < 4 && !fired; i++) { parms = Pack(map, p1); fired = AngelThreatsFire.Fire(IncidentDefOf.ManhunterPack, parms); }
                t.Check(!fired || Mathf.Abs(parms.points - p1) < 0.01f, "the Doom Altar's way of firing is not touched (" + parms.points.ToString("0.#") + ")");
                s.Clean();
                g.Set(K + "HeraldCatManhunter", true); Apply();
                Gone(he);
                yield return 1;
            }
        }
    }

    // =====================================================================================================================
    sealed class ProdOutputSuite : KitTestSuite
    {
        public override string Name => "dndm.prodoutput";
        public override int MaxTicks => 6000;

        readonly List<Thing> made = new List<Thing>();
        Thing Keep(Thing x) { if (x != null) made.Add(x); return x; }

        static List<Thing> Make(RecipeDef r, Pawn w, ThingDef stuff)
        {
            var steel = ThingMaker.MakeThing(stuff ?? ThingDefOf.Steel);
            steel.stackCount = 10;
            return GenRecipe.MakeRecipeProducts(r, w, new List<Thing> { steel }, steel, null).ToList();
        }

        static int selectGizmosMade;
        static void CountSelectGizmo() => selectGizmosMade++;

        static void Trash(IEnumerable<Thing> l) { foreach (var x in l) try { if (x != null && !x.Destroyed) x.Destroy(); } catch (Exception) { } }

        public override IEnumerable<int> Run(TestContext t)
        {
            var g = new SettingsGuard();
            var map = t.Map;
            RecipeDef comp = DefDatabase<RecipeDef>.GetNamedSilentFail("Make_ComponentIndustrial");
            int origCount = comp?.products?[0].count ?? -1;
            try
            {
                foreach (var y in Body(t, g, map, comp)) yield return y;
            }
            finally
            {
                g.Restore();
                foreach (var x in Enumerable.Reverse(made)) Gone(x);
                made.Clear();
            }
            t.Check(comp == null || comp.products[0].count == origCount, "settings restored: the recipe counts are vanilla again (" + comp?.products[0].count + ")");
            t.Check(ProdOutput.Recipes.Count == 0, "the runtime recipe set is empty again (" + ProdOutput.Recipes.Count + ")");
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g, Map map, RecipeDef comp)
        {
            Calm(t, map);
            if (!Field(map, 12, 8, out var r)) { t.Check(false, "a free 12x8 area"); yield break; }
            Clear(map, r);
            g.Section("production", true);
            g.Section("extras", true);
            g.Set("dndm.productionOutputFactor", 3f);
            g.Set("dndm.productionOutputSingles", true);
            g.Set("dndm.productionOutputMaxExtra", 20f);
            Apply();
            var worker = Colonist(map, r.Min + new IntVec3(1, 0, 1));
            made.Add(worker);
            t.Check(comp != null && ProdOutput.Recipes.Contains(comp), "Make_ComponentIndustrial is a candidate");
            if (comp == null) yield break;

            // 1. stackable: x3, counts; x100 splits into stacks of at most the limit ------------------------------------------------------------
            var l = Make(comp, worker, ThingDefOf.Steel);
            int limit = comp.products[0].thingDef.stackLimit;
            t.Check(l.Sum(x => x.stackCount) == 3 && l.Count == 1, "factor 3: 3 components in one stack (" + string.Join(",", l.Select(x => x.stackCount)) + ")");
            Trash(l);
            g.Set("dndm.productionOutputFactor", 100f); Apply();
            l = Make(comp, worker, ThingDefOf.Steel);
            t.Check(l.Sum(x => x.stackCount) == 100 && l.All(x => x.stackCount <= limit) && l.Count == (100 + limit - 1) / limit,
                "factor 100 (stack limit " + limit + "): 100 components in stacks of at most the limit (" + string.Join(",", l.Select(x => x.stackCount)) + ")");
            Trash(l);
            g.Set("dndm.productionOutputFactor", 3f); Apply();
            yield return 1;

            // 2. single stack: a weapon recipe makes 3 things, each with its own quality ---------------------------------------------------------
            RecipeDef wr = ProdOutput.Recipes.FirstOrDefault(x => x.products.Count == 1 && x.products[0].thingDef.stackLimit == 1 && !x.products[0].thingDef.MadeFromStuff
                                                                   && x.products[0].thingDef.HasComp(typeof(CompQuality)) && x.workSkill != null && x.products[0].thingDef.category == ThingCategory.Item);
            t.Check(wr != null, "a weapon-like recipe among the candidates (" + wr?.defName + ")");
            if (wr != null)
            {
                var wl = Make(wr, worker, null);
                t.Check(wl.Count == 3 && wl.All(x => x.def == wr.products[0].thingDef) && ProdOutput.LastExtras == 2,
                    wr.defName + ", factor 3: three single items (" + wl.Count + ", extras " + ProdOutput.LastExtras + ")");
                t.Check(wl.Select(x => x.thingIDNumber).Distinct().Count() == 3, "three different things");
                t.Check(wl.All(x => x.TryGetComp<CompQuality>() != null), "each has a quality of its own (" + string.Join(",", wl.Select(x => x.TryGetComp<CompQuality>()?.Quality.ToString())) + ")");
                Trash(wl);
                g.Set("dndm.productionOutputSingles", false); Apply();
                wl = Make(wr, worker, null);
                t.Check(wl.Count == 1, "\"also for single items\" off: one item (" + wl.Count + ")");
                Trash(wl);
                g.Set("dndm.productionOutputSingles", true);
                g.Set("dndm.productionOutputFactor", 100f);
                g.Set("dndm.productionOutputMaxExtra", 5f); Apply();
                wl = Make(wr, worker, null);
                t.Check(wl.Count == 6, "factor 100 with at most 5 extras: six items (" + wl.Count + ")");
                Trash(wl);
                g.Set("dndm.productionOutputFactor", 0.5f); Apply();
                wl = Make(wr, worker, null);
                t.Check(wl.Count == 1, "factor 0.5: never below one (" + wl.Count + ")");
                Trash(wl);
                g.Set("dndm.productionOutputFactor", 3f);
                g.Set("dndm.productionOutputMaxExtra", 20f); Apply();
            }
            yield return 1;

            // 3. a recipe that makes a packed building ---------------------------------------------------------------------------------------------
            var chairDef = T("Armchair") ?? T("Stool");
            t.Check(chairDef != null && chairDef.Minifiable, "a minifiable building to craft (" + chairDef?.defName + ")");
            var chairRecipe = new RecipeDef { defName = "Test_PackedChair", label = "test chair", workerClass = typeof(RecipeWorker), workSkill = SkillDefOf.Construction, workAmount = 100f,
                products = new List<ThingDefCountClass> { new ThingDefCountClass(chairDef, 1) } };
            var isOrdinary = AccessTools.Method(typeof(ProductionModule), "IsOrdinaryCraftingRecipe");
            t.Check((bool)isOrdinary.Invoke(null, new object[] { chairRecipe }), "a recipe with a packed building as its product counts as an ordinary crafting recipe");
            var wallRecipe = new RecipeDef { defName = "Test_NotPacked", workerClass = typeof(RecipeWorker), products = new List<ThingDefCountClass> { new ThingDefCountClass(ThingDefOf.Wall, 1) } };
            t.Check(!(bool)isOrdinary.Invoke(null, new object[] { wallRecipe }), "a recipe whose building cannot be packed does not");
            ProdOutput.Recipes.Add(chairRecipe);
            var cl = Make(chairRecipe, worker, ThingDefOf.Steel);
            t.Check(cl.Count == 3 && cl.All(x => x is MinifiedThing mt && mt.InnerThing?.def == chairDef), "factor 3: three packed " + chairDef?.label + " (" + cl.Count + ": " + string.Join(",", cl.Select(x => x.GetType().Name)) + ")");
            ProdOutput.Recipes.Remove(chairRecipe);

            // 4. the Devil's shelf: grouped summary, nothing hidden, window --------------------------------------------------------------------------
            var shelfDef = T("DNDM_Extras_InfiniteShelf_MkIII");
            t.Check(shelfDef != null, "Infinite Shelf Mk. III def");
            if (shelfDef == null) yield break;
            Clear(map, r);
            var shelf = Keep(Put(map, shelfDef, r.Min + new IntVec3(4, 0, 3))) as Building_DNDMShelf;
            t.Check(shelf != null, "the shelf is a Building_DNDMShelf");
            if (shelf == null) yield break;
            shelf.settings.filter.SetAllowAll(null);
            var cell = shelf.AllSlotCellsList()[0];
            var defs = DefDatabase<ThingDef>.AllDefsListForReading.Where(d => d.category == ThingCategory.Item && d.EverStorable(false) && !d.IsCorpse && d.thingClass != typeof(MinifiedThing) && d.stackLimit >= 1 && !d.destroyOnDrop)
                .OrderBy(d => d.defName).Take(26).ToList();
            foreach (var d in defs)
            {
                var th = ThingMaker.MakeThing(d, d.MadeFromStuff ? GenStuff.DefaultStuffFor(d) : null);
                GenPlace.TryPlaceThing(th, cell, map, ThingPlaceMode.Near);
            }
            for (int i = 0; i < 5; i++)
            {
                var ch = ThingMaker.MakeThing(chairDef, chairDef.MadeFromStuff ? GenStuff.DefaultStuffFor(chairDef) : null).MakeMinified();
                GenPlace.TryPlaceThing(ch, cell, map, ThingPlaceMode.Near);
            }
            yield return 2;
            var kinds = shelf.Kinds();
            t.Check(kinds.Count >= 20 && kinds.Any(k => k.packed && k.def == chairDef && k.count == 5), "the shelf holds " + kinds.Count + " kinds, five of them packed " + chairDef.label);
            string insp = shelf.GetInspectString() ?? "";
            string packed = "DNDM_Extras_Packed".Translate(chairDef.LabelCap).Resolve();
            t.Check(insp.Contains(packed) && insp.Contains("x5"), "inspect: the packed buildings are named (\"" + packed + " x5\") in \"" + insp.Replace("\n", " | ") + "\"");
            t.Check(insp.Contains(KeyStart("DNDM_Extras_StoresMore").Replace("+", "+")) || kinds.Count <= 12, "inspect: \"+N more\" for the kinds that do not fit");
            t.Check(!insp.Contains(" ..."), "inspect: nothing is cut off with dots any more");
            var cmd = Gizmo(shelf, KeyStart("DNDM_Extras_StoredItems"));
            t.Check(cmd != null, "a \"Stored items\" command is there (" + cmd?.Label + ")");
            Find.Selector.ClearSelection();
            Find.Selector.Select(shelf, playSound: false, forceDesignatorDeselect: false);
            // count every select gizmo that is made, also the ones vanilla's base class would make and throw away
            var harmony = new Harmony("dndm.test.shelfgizmos");
            var made0 = AccessTools.Method(typeof(ContainingSelectionUtility), nameof(ContainingSelectionUtility.CreateSelectStorageGizmo));
            harmony.Patch(made0, postfix: new HarmonyMethod(typeof(ProdOutputSuite), nameof(CountSelectGizmo)));
            selectGizmosMade = 0;
            List<Command_SelectStorage> sel;
            int heldThings = shelf.slotGroup.HeldThingsCount;
            try { sel = shelf.GetGizmos().OfType<Command_SelectStorage>().ToList(); }
            finally { harmony.Unpatch(made0, HarmonyPatchType.Postfix, harmony.Id); }
            t.Check(sel.Count > 0 && sel.Count <= 12 && sel.Any(c => c.Label.Length > 0), "per-kind select buttons, at most 12 (" + sel.Count + ")");
            // vanilla's loop has built its first one when the enumeration stops there: at most one more than the per-kind ones
            t.Check(selectGizmosMade <= sel.Count + 1 && heldThings > 12, "only those are made: " + selectGizmosMade + " select gizmos for " + heldThings + " stored things and " + sel.Count + " shown (vanilla's one-per-thing ones are not built)");
            t.Check(ReferenceEquals(shelf.Kinds(), shelf.Kinds()), "the grouping is cached between frames");
            Find.Selector.ClearSelection();
            (cmd as Command_Action)?.action();
            var win = Find.WindowStack.WindowOfType<Dialog_DNDMShelfContents>();
            t.Check(win != null, "the button opens the full list");
            win?.Close(false);
            yield return 1;
            // a new thing changes the summary at once (no stale cache)
            var extra = ThingMaker.MakeThing(ThingDefOf.Steel); extra.stackCount = 7;
            var before = shelf.GetInspectString();
            GenPlace.TryPlaceThing(extra, cell, map, ThingPlaceMode.Near);
            yield return 1;
            t.Check(shelf.GetInspectString() != before || kinds.Any(k => k.def == ThingDefOf.Steel), "a new stack shows up in the summary");
            t.Check(shelf.Kinds().Any(k => k.def == ThingDefOf.Steel), "and in the (re-built) grouping of the gizmos");
        }
    }

    // =====================================================================================================================
    sealed class TemperatureSuite : KitTestSuite
    {
        public override string Name => "dndm.temperature";
        public override int MaxTicks => 4000;
        readonly List<Thing> made = new List<Thing>();
        Thing Keep(Thing x) { if (x != null) made.Add(x); return x; }

        public override IEnumerable<int> Run(TestContext t)
        {
            var g = new SettingsGuard();
            var map = t.Map;
            CellRect inner = default;
            try
            {
                Calm(t, map);
                if (!Field(map, 15, 7, out var r)) { t.Check(false, "a free 15x7 area"); yield break; }
                Clear(map, r);
                inner = new CellRect(r.minX + 1, r.minZ + 1, 11, 5);
                foreach (var y in Body(t, g, map, inner)) yield return y;
            }
            finally
            {
                g.Restore();
                foreach (var x in Enumerable.Reverse(made)) Gone(x);
                made.Clear();
                if (inner.Area > 0) Unroof(map, inner);
            }
        }

        static Room RoomAt(Map map, IntVec3 c) { map.regionAndRoomUpdater.TryRebuildDirtyRegionsAndRooms(); return c.GetRoom(map); }

        IEnumerable<int> Body(TestContext t, SettingsGuard g, Map map, CellRect inner)
        {
            g.Section("temperature", true);
            g.Set("dndm.temperatureStack", true);
            g.Set("dndm.temperatureCapHot", 2000f);
            g.Set("dndm.temperatureNeutral", 21f);
            g.Set("dndm.temperatureRequirePower", false);
            g.Set("dndm.temperatureStrict", true);
            g.Set("dndm.temperatureReach", 0f);
            Apply();

            // two rooms of 5x5 with a door between them
            BuildRoom(map, inner, made);
            int midX = inner.minX + 5;
            for (int z = inner.minZ; z <= inner.maxZ; z++)
            {
                var c = new IntVec3(midX, 0, z);
                if (z == inner.minZ + 2)
                {
                    var d = ThingMaker.MakeThing(ThingDefOf.Door, ThingDefOf.Steel); d.SetFaction(Faction.OfPlayer);
                    Keep(GenSpawn.Spawn(d, c, map, WipeMode.Vanish));
                }
                else
                {
                    var w = ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.Steel); w.SetFaction(Faction.OfPlayer);
                    Keep(GenSpawn.Spawn(w, c, map, WipeMode.Vanish));
                }
            }
            var cellA = new IntVec3(inner.minX + 1, 0, inner.minZ + 1);
            var cellB = new IntVec3(inner.maxX - 1, 0, inner.minZ + 1);
            var roomA = RoomAt(map, cellA);
            var roomB = RoomAt(map, cellB);
            t.Check(roomA != null && roomB != null && roomA != roomB && !roomA.UsesOutdoorTemperature, "two closed rooms (A " + roomA?.CellCount + " cells, B " + roomB?.CellCount + " cells)");
            if (roomA == null || roomB == null || roomA == roomB) yield break;

            var ths = DNDMMaps.Thermostats(map);
            Thing Dev(string def, int dx, int dz)
            {
                var th = Keep(Put(map, T(def), new IntVec3(inner.minX + dx, 0, inner.minZ + dz)));
                RoomAt(map, cellA);
                return th;
            }
            float Tgt(Thing th) => th.TryGetComp<CompDNDMThermostat>().Target;
            float Want(params Thing[] devs) => 21f + devs.Sum(x => Tgt(x) - 21f);

            // 1. Campfire + Hellfire: 21 + 2 + 979 = 1002 (cap 2000) / clamped to 1000 (cap 1000)
            var camp = Dev("DNDM_Campfire", 0, 4);
            var hell1 = Dev("DNDM_Hellfire", 1, 4);
            roomA = RoomAt(map, cellA);
            roomA.Temperature = 15f;
            ths.Pass();
            float want = Want(camp, hell1);
            t.Check(Mathf.Abs(roomA.Temperature - want) < 0.05f && want > 1000f, "Campfire + Hellfire add up: " + roomA.Temperature.ToString("0.0") + " °C (want " + want.ToString("0.0") + ", cap 2000)");
            t.Check(Mathf.Abs(roomB.Temperature - want) > 1f, "the room behind the door is untouched without reach (" + roomB.Temperature.ToString("0.0") + ")");
            string insp = hell1.GetInspectString();
            t.Check(insp.Contains(KeyStart("DNDM_Temp_Insp_Total").Split(':')[0]) && insp.Contains("2"), "inspect: room total from two devices (\"" + insp.Replace("\n", " | ") + "\")");
            g.Set("dndm.temperatureCapHot", 1000f); Apply();
            roomA.Temperature = 15f; ths.Pass();
            t.Check(Mathf.Abs(roomA.Temperature - 1000f) < 0.05f, "cap 1000 (the game's own limit): clamped to " + roomA.Temperature.ToString("0.0"));

            // 2. two Hellfires, cap 3000: 21 + 2 x 979 = 1979 (beyond the game's limit of 1000)
            g.Set("dndm.temperatureCapHot", 3000f); Apply();
            Gone(camp);
            var hell2 = Dev("DNDM_Hellfire", 2, 4);
            roomA = RoomAt(map, cellA);
            roomA.Temperature = 15f; ths.Pass();
            want = Want(hell1, hell2);
            t.Check(Mathf.Abs(roomA.Temperature - want) < 0.05f && want > 1900f, "two Hellfires: " + roomA.Temperature.ToString("0.0") + " °C (one Hellfire is " + Tgt(hell1).ToString("0") + "; want " + want.ToString("0.0") + ")");
            t.Check(roomA.Temperature > Tgt(hell1) + 500f, "that is far beyond what one heater sets");

            // 3. cap 1500: two hellfires clamp to the cap
            g.Set("dndm.temperatureCapHot", 1500f); Apply();
            ths.Pass();
            t.Check(Mathf.Abs(roomA.Temperature - 1500f) < 0.05f, "cap 1500: the two Hellfires stop at " + roomA.Temperature.ToString("0.0"));
            g.Set("dndm.temperatureCapHot", 3000f); Apply();

            // 4. Hellfire + Cooler Mk. III + Space Freezer: 21 + 979 - 39 - 294 = 667
            Gone(hell2);
            var cool = Dev("DNDM_CoolerMkIII", 3, 4);
            var frz = Dev("DNDM_SpaceFreezer", 4, 4);
            roomA = RoomAt(map, cellA);
            ths.Pass();
            want = Want(hell1, cool, frz);
            t.Check(Mathf.Abs(roomA.Temperature - want) < 0.05f, "Hellfire + Cooler Mk. III + Freezer: " + roomA.Temperature.ToString("0.0") + " °C (want " + want.ToString("0.0") + ")");

            // 5. stacking off: the last device wins (one of the targets)
            g.Set("dndm.temperatureStack", false); Apply();
            roomA.Temperature = 15f; ths.Pass();
            var targets = new[] { Tgt(hell1), Tgt(cool), Tgt(frz) };
            t.Check(targets.Any(x => Mathf.Abs(roomA.Temperature - x) < 0.05f), "stacking off: the room has the target of one device (" + roomA.Temperature.ToString("0.0") + " of " + string.Join(", ", targets.Select(x => x.ToString("0"))) + ")");
            g.Set("dndm.temperatureStack", true); Apply();

            // 6. switched off / removed devices contribute nothing
            Flick(cool, false); Flick(frz, false);
            ths.Pass();
            t.Check(Mathf.Abs(roomA.Temperature - Want(hell1)) < 0.05f, "cooler and freezer switched off: the Hellfire alone (" + roomA.Temperature.ToString("0.0") + ")");
            Flick(cool, true); Flick(frz, true);
            Gone(frz);
            ths.Pass();
            t.Check(Mathf.Abs(roomA.Temperature - Want(hell1, cool)) < 0.05f, "Freezer removed: " + roomA.Temperature.ToString("0.0") + " (want " + Want(hell1, cool).ToString("0.0") + ")");

            // 7. power: a device that needs power and has none contributes nothing
            g.Set("dndm.temperatureRequirePower", true); Apply();
            ths.Pass();
            var campAgain = Dev("DNDM_Campfire", 0, 4);   // no power trader: always works
            ths.Pass();
            float expect = Want(campAgain) + 0f;
            bool coolHasPower = cool.TryGetComp<CompPowerTrader>() != null;
            t.Check(!coolHasPower || Mathf.Abs(roomA.Temperature - expect) < 0.05f || Mathf.Abs(roomA.Temperature - Want(campAgain, hell1)) < 0.05f && hell1.TryGetComp<CompPowerTrader>() == null,
                "needs power: unpowered devices add nothing (" + roomA.Temperature.ToString("0.0") + ", campfire alone would be " + expect.ToString("0.0") + ")");
            g.Set("dndm.temperatureRequirePower", false); Apply();
            Gone(campAgain);

            // 8. reach: the room behind the door gets the same total
            g.Set("dndm.temperatureReach", 1f); Apply();
            roomA = RoomAt(map, cellA); roomB = RoomAt(map, cellB);
            roomB.Temperature = 15f;
            ths.Pass();
            t.Check(Mathf.Abs(roomA.Temperature - roomB.Temperature) < 0.05f && roomB.Temperature > 500f, "reach 1: the room behind the door has the same total (A " + roomA.Temperature.ToString("0.0") + ", B " + roomB.Temperature.ToString("0.0") + ")");
            g.Set("dndm.temperatureReach", 0f); Apply();

            // 9. a single device is exactly its target (as in 2.1)
            Gone(cool);
            ths.Pass();
            t.Check(Mathf.Abs(roomA.Temperature - Tgt(hell1)) < 0.05f, "one device: exactly its target (" + roomA.Temperature.ToString("0.0") + ")");

            // 10. strict off: a heat-only device set below neutral still heats a colder room to its target (as without stacking), and never cools
            Gone(hell1);
            g.Set("dndm.temperatureStrict", false); g.Set("dndm.temperatureCampfire", 18f); g.Set("dndm.temperatureCooler1", 25f); Apply();
            var camp18 = Dev("DNDM_Campfire", 0, 4);
            roomA = RoomAt(map, cellA);
            t.Check(Mathf.Abs(Tgt(camp18) - 18f) < 0.01f, "the campfire's target is 18 (below the neutral 21)");
            roomA.Temperature = 5f; ths.Pass();
            t.Check(Mathf.Abs(roomA.Temperature - 18f) < 0.05f, "heat only, target 18 in a 5 °C room: heated to " + roomA.Temperature.ToString("0.0") + " (want 18)");
            roomA.Temperature = 30f; ths.Pass();
            t.Check(Mathf.Abs(roomA.Temperature - 30f) < 0.05f, "and a 30 °C room is left alone (" + roomA.Temperature.ToString("0.0") + ")");
            // two heat-only devices: the higher target holds even when the sum is lower (21 + (18 - 21) + 2 = 20 < 23)
            g.Set("dndm.temperatureHellfire", 23f); Apply();
            var hell23 = Dev("DNDM_Hellfire", 1, 4);
            roomA = RoomAt(map, cellA);
            roomA.Temperature = 5f; ths.Pass();
            t.Check(Mathf.Abs(roomA.Temperature - 23f) < 0.05f, "campfire 18 + Hellfire 23 (heat only): at least the higher target, " + roomA.Temperature.ToString("0.0") + " (want 23)");
            Gone(hell23); Gone(camp18);
            // a cool-only device set above neutral still cools a hotter room down to its target, and never heats
            var cool25 = Dev("DNDM_CoolerMkI", 3, 4);
            roomA = RoomAt(map, cellA);
            roomA.Temperature = 40f; ths.Pass();
            t.Check(Mathf.Abs(roomA.Temperature - 25f) < 0.05f, "cool only, target 25 in a 40 °C room: cooled to " + roomA.Temperature.ToString("0.0") + " (want 25)");
            roomA.Temperature = 10f; ths.Pass();
            t.Check(Mathf.Abs(roomA.Temperature - 10f) < 0.05f, "and a 10 °C room is left alone (" + roomA.Temperature.ToString("0.0") + ")");
            Gone(cool25);
            roomA.Temperature = 21f; roomB.Temperature = 21f;
            yield return 1;
        }
    }
}
#endif
