#if JB_TESTS
// dndm.angelthreats: area AngelThreats (2.1, Angel's tab). Proves the real effect of every family: threat points with Herald(s) and
// the cap, extra raids of the Choir (lords, letters, quest raids), the Doom Altar list / fire / points / cooldown / "by itself", the
// Summoning Circle (animals, mechanoids, off switch, timer) and the Trumpet (a storyteller threat, big chance, timer).
//   JBFramework/tools/jbmod <DNDM> test dndm.angelthreats <label>
using System;
using System.Collections.Generic;
using System.Linq;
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
    sealed class AngelThreatsSuite : KitTestSuite
    {
        public override string Name => "dndm.angelthreats";
        public override int MaxTicks => 20000;

        readonly List<Thing> made = new List<Thing>();
        Thing Keep(Thing x) { if (x != null) made.Add(x); return x; }
        static ThingDef D(string fam, int tier) => T("DNDM_AngelThreats_" + fam + "_Mk" + KitTiers.Roman(tier));
        const string K = "dndm.angelthreats";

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

        /// <summary>Everything that was on the map before a step: what is new afterwards (raiders, animals, mech cluster parts, drop pods,
        /// hives, conditions, lords, letters) is removed by <see cref="Clean"/>.</summary>
        sealed class Snap
        {
            readonly Map map;
            readonly HashSet<int> things;
            readonly HashSet<GameCondition> conds;
            readonly HashSet<Lord> lords;
            readonly HashSet<Letter> letters;
            public Snap(Map m)
            {
                map = m;
                things = new HashSet<int>(m.listerThings.AllThings.Select(x => x.thingIDNumber));
                conds = new HashSet<GameCondition>(m.gameConditionManager.ActiveConditions);
                lords = new HashSet<Lord>(m.lordManager.lords);
                letters = new HashSet<Letter>(Find.LetterStack.LettersListForReading);
            }
            public List<Thing> NewThings() => map.listerThings.AllThings.Where(x => !things.Contains(x.thingIDNumber)).ToList();
            public List<Pawn> NewHostiles() => map.mapPawns.AllPawnsSpawned.Where(p => !things.Contains(p.thingIDNumber) && p.Faction != Faction.OfPlayer).ToList();
            public List<Lord> NewLords() => map.lordManager.lords.Where(l => !lords.Contains(l)).ToList();
            public List<Letter> NewLetters() => Find.LetterStack.LettersListForReading.Where(l => !letters.Contains(l)).ToList();
            public void Clean()
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    foreach (var x in NewThings())
                    {
                        if (x.Destroyed || x.Faction == Faction.OfPlayer && !(x is Pawn)) continue;
                        if (x is Pawn p && p.Faction == Faction.OfPlayer) continue;
                        if (x.def.category == ThingCategory.Plant || x.def.category == ThingCategory.Filth || x.def.category == ThingCategory.Mote) continue;
                        if (!x.def.destroyable) { if (x.Spawned) x.DeSpawn(); continue; }   // pit gate spawner and the like
                        Gone(x);
                    }
                }
                foreach (var c in map.gameConditionManager.ActiveConditions.Where(c => !conds.Contains(c)).ToList()) c.End();
                foreach (var l in NewLords()) map.lordManager.RemoveLord(l);
                foreach (var l in NewLetters()) Find.LetterStack.RemoveLetter(l);
            }
        }

        /// <summary>Pirates when there are any (their raids generate at any points), else some humanlike enemy.</summary>
        static Faction Enemy()
        {
            var pir = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => f.def == FactionDefOf.Pirate && !f.defeated && f.HostileTo(Faction.OfPlayer));
            return pir ?? Find.FactionManager.RandomEnemyFaction(allowHidden: false, allowDefeated: false, allowNonHumanlike: false);
        }

        static IncidentParms RaidParms(Map map, Faction f, float pts) => new IncidentParms
        {
            target = map, faction = f, points = pts, forced = true,
            raidStrategy = RaidStrategyDefOf.ImmediateAttack, raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn,
        };

        static float Pts(Map map) => StorytellerUtility.DefaultThreatPointsNow(map);

        /// <summary>
        /// Fires an enemy raid, again up to three more times when vanilla could not (the raid's pawn group or arrival is random and now and
        /// then finds nothing on the test map; a failed try spawns nothing). The parameters are made fresh for every try.
        /// </summary>
        static bool Raid(Func<IncidentParms> parms)
        {
            for (int i = 0; i < 4; i++) if (AngelCatsSuite.Story(IncidentDefOf.RaidEnemy, parms())) return true;
            return false;
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            var m = AngelThreatsModule.Instance;
            var map = t.Map;
            t.Check(m != null && m.Available, "AngelThreats module registered");
            if (m == null) yield break;
            Calm(t, map);
            if (!Field(map, 14, 10, out var r)) { t.Check(false, "a free 14x10 area"); yield break; }
            Clear(map, r);
            g.Section("angelthreats", true);
            g.Set("dndm.angelTierFactor1", 3f); g.Set("dndm.angelTierFactor2", 5f); g.Set("dndm.angelTierFactor3", 10f);
            g.Set(K + "MaxPoints", 20000f);
            Apply();

            // 0. defs: three tiers per family, Angel's tab, dropdown group, area extension ----------------------------------------------
            foreach (var fam in AngelThreatsModule.Families)
            {
                var ds = new[] { D(fam, 1), D(fam, 2), D(fam, 3) };
                t.Check(ds.All(d => d != null && d.designationCategory == DNDMArchitect.Angels && d.designatorDropdown?.defName == "DNDM_Group_AngelThreats_" + fam
                                    && d.GetModExtension<DNDMDefExtension>()?.category == "AngelThreats" && d.tradeability == Tradeability.None),
                    fam + ": Mk. I-III in the Angel's tab, group DNDM_Group_AngelThreats_" + fam);
                t.Check(DNDMAreas.AreaOf(ds[0]) == "AngelThreats/" + fam, fam + ": its own family switch (" + DNDMAreas.AreaOf(ds[0]) + ")");
            }

            // 1. Herald: x3 / strongest counts / cap / flick / own factors ----------------------------------------------------------------
            {
                float p0 = Pts(map);
                var h1 = Keep(Put(map, D("Herald", 1), r.Min + new IntVec3(1, 0, 1)));
                float p1 = Pts(map);
                t.Check(Mathf.Abs(p1 - p0 * 3f) < 0.5f, "Herald Mk. I: threat points " + p0.ToString("0.#") + " -> " + p1.ToString("0.#") + " (x3)");
                t.Check(DNDMThreatPoints.Explain(map).Any(e => e.key == "AngelThreats.Herald" && Mathf.Abs(e.factor - 3f) < 0.01f), "the provider says x3");
                var h3 = Keep(Put(map, D("Herald", 3), r.Min + new IntVec3(3, 0, 1)));
                float p3 = Pts(map);
                t.Check(Mathf.Abs(p3 - p0 * 10f) < 0.5f, "Herald Mk. I + Mk. III: x10, not x30 (" + p3.ToString("0.#") + ")");
                g.Set(K + "MaxPoints", 500f); Apply();
                float pc = Pts(map);
                float want = Mathf.Min(p0 * 10f, Mathf.Max(p0, 500f));
                t.Check(Mathf.Abs(pc - want) < 0.5f, "cap 500: " + pc.ToString("0.#") + " (want " + want.ToString("0.#") + ")");
                g.Set(K + "MaxPoints", 20000f); Apply();
                h3.TryGetComp<CompFlickable>().SwitchIsOn = false;
                float pf = Pts(map);
                t.Check(Mathf.Abs(pf - p0 * 3f) < 0.5f, "Mk. III switched off: back to x3 (" + pf.ToString("0.#") + ")");
                h3.TryGetComp<CompFlickable>().SwitchIsOn = true;
                g.Set(K + "HeraldOwn", true); g.Set(K + "HeraldFactorMkIII", 2f); Apply();
                float po = Pts(map);
                t.Check(Mathf.Abs(po - p0 * 3f) < 0.5f, "own factors (Mk. III = x2, Mk. I = x3): the strongest factor counts, x3 (" + po.ToString("0.#") + ")");
                g.Set(K + "HeraldOwn", false); Apply();
                string insp = h1.GetInspectString();
                t.Check(insp.Contains("x3") && insp.Contains("x10") && !insp.Contains("X10"), "inspect: own factor and the map's factor (\"" + insp.Replace("\n", " | ") + "\")");
                g.Set(K + "OnHerald", false); Apply();
                float ph = Pts(map);
                t.Check(Mathf.Abs(ph - p0 * 10f) < 0.5f, "family switched off: hidden only, the standing heralds keep working (" + ph.ToString("0.#") + ")");
                g.Set("dndm.offStopsStanding", true); Apply();
                float ps = Pts(map);
                t.Check(Mathf.Abs(ps - p0) < 0.5f, "\"switched-off areas also stop what stands\": the heralds stop (" + ps.ToString("0.#") + ")");
                g.Set("dndm.offStopsStanding", false); g.Set(K + "OnHerald", true); Apply();
                Gone(h1); Gone(h3);
                t.Check(Mathf.Abs(Pts(map) - p0) < 0.5f, "Heralds gone: points back to " + p0.ToString("0.#"));
            }
            yield return 1;

            // 2. Choir: extra raids, one letter / all letters, quest raids ----------------------------------------------------------------
            var foe = Enemy();
            t.Check(foe != null, "an enemy faction for the raids (" + foe?.Name + ")");
            if (foe != null)
            {
                var ch = Keep(Put(map, D("Choir", 2), r.Min + new IntVec3(1, 0, 4)));
                var s = new Snap(map);
                bool ok = AngelCatsSuite.Story(IncidentDefOf.RaidEnemy, RaidParms(map, foe, 500f));
                var lords = s.NewLords().Where(l => l.faction == foe).ToList();
                var letters = s.NewLetters();
                string line = KeyStart("DNDM_AngelThreats_ChoirLetter");
                t.Check(ok && lords.Count == 3 && Patch_AngelChoir.LastExtras == 2,
                    "Choir Mk. II: one raid + 2 extra raids of " + foe.Name + " (" + lords.Count + " lords: " + string.Join(", ", lords.Select(l => l.ownedPawns.Count + " pawns")) + ")");
                var starts = lords.Select(l => l.ownedPawns.FirstOrDefault()?.Position ?? IntVec3.Invalid).Where(c => c.IsValid).Distinct().Count();
                t.Note("first pawn of each raid at: " + string.Join(", ", lords.Select(l => l.ownedPawns.FirstOrDefault()?.Position.ToString() ?? "-")) + " (" + starts + " different cells)");
                t.Check(letters.Count == 1 && (letters[0] as ChoiceLetter)?.Text.ToString().Contains(line.Substring(0, Math.Min(20, line.Length))) == true,
                    "one letter, with the Choir's line (" + letters.Count + " letters)");
                s.Clean();
                yield return 1;

                g.Set(K + "ChoirAllLetters", true); Apply();
                s = new Snap(map);
                ok = AngelCatsSuite.Story(IncidentDefOf.RaidEnemy, RaidParms(map, foe, 500f));
                t.Check(ok && s.NewLetters().Count == 3 && s.NewLords().Count(l => l.faction == foe) == 3, "every raid its own letter: " + s.NewLetters().Count + " letters");
                s.Clean();
                g.Set(K + "ChoirAllLetters", false); Apply();
                yield return 1;

                s = new Snap(map);
                ok = Raid(() => { var q = RaidParms(map, foe, 500f); q.questTag = "dndm_test"; return q; });
                t.Check(ok && s.NewLords().Count(l => l.faction == foe) == 1, "a quest raid comes alone (" + s.NewLords().Count(l => l.faction == foe) + " lords)");
                s.Clean();
                g.Set(K + "ChoirQuests", true); Apply();
                s = new Snap(map);
                ok = Raid(() => { var q = RaidParms(map, foe, 500f); q.questTag = "dndm_test"; return q; });
                t.Check(ok && s.NewLords().Count(l => l.faction == foe) == 3 && Patch_AngelChoir.LastExtras == 2, "with \"quest raids too\" it brings company (" + s.NewLords().Count(l => l.faction == foe) + " lords)");
                s.Clean();
                g.Set(K + "ChoirQuests", false); Apply();
                yield return 1;

                // the Summoning Circle's and the Trumpet's raids come alone (review 2.1), the Doom Altar's keep the Choir
                s = new Snap(map);
                ok = false; for (int i = 0; i < 4 && !ok; i++) ok = AngelThreatsFire.Fire(IncidentDefOf.RaidEnemy, RaidParms(map, foe, 500f), choirJoins: false);
                t.Check(ok && s.NewLords().Count(l => l.faction == foe) == 1, "a raid fired the way the Summoning Circle and the Trumpet fire comes alone (" + s.NewLords().Count(l => l.faction == foe) + " lords)");
                s.Clean();
                g.Set(K + "ChoirOwnThreats", true); Apply();
                s = new Snap(map);
                ok = false; for (int i = 0; i < 4 && !ok; i++) ok = AngelThreatsFire.Fire(IncidentDefOf.RaidEnemy, RaidParms(map, foe, 500f), choirJoins: false);
                t.Check(ok && s.NewLords().Count(l => l.faction == foe) == 3, "with \"Summoning Circle and Trumpet raids bring company too\" it gets company (" + s.NewLords().Count(l => l.faction == foe) + " lords)");
                s.Clean();
                g.Set(K + "ChoirOwnThreats", false); Apply();
                yield return 1;
                s = new Snap(map);
                ok = false;
                for (int i = 0; i < 4 && !ok; i++) ok = AngelThreatsFire.Fire(IncidentDefOf.RaidEnemy, RaidParms(map, foe, 500f));   // a try that finds no group spawns nothing
                t.Check(ok && s.NewLords().Count(l => l.faction == foe) == 3, "a raid fired the way the Doom Altar fires keeps the Choir (" + s.NewLords().Count(l => l.faction == foe) + " lords)");
                s.Clean();
                yield return 1;
                // the extras of one raid share the points cap
                g.Set(K + "MaxPoints", 600f); Apply();
                s = new Snap(map);
                Patch_AngelChoir.LastExtraPoints = 0f;
                ok = Raid(() => RaidParms(map, foe, 500f));
                t.Check(ok && Patch_AngelChoir.LastExtras == 2 && Mathf.Abs(Patch_AngelChoir.LastExtraPoints - 300f) < 0.5f,
                    "cap 600: the two extras of a 500-point raid get 300 points each (" + Patch_AngelChoir.LastExtraPoints.ToString("0") + ")");
                s.Clean();
                g.Set(K + "MaxPoints", 20000f); Apply();
                yield return 1;

                Gone(ch);
                s = new Snap(map);
                ok = Raid(() => RaidParms(map, foe, 500f));
                t.Check(ok && s.NewLords().Count(l => l.faction == foe) == 1, "Choir gone: a raid comes alone");
                s.Clean();
                yield return 1;
            }

            // 3. Doom Altar: list, fire with x AF, cooldown, Mk. III without cooldown, "by itself" ----------------------------------------
            {
                var a1 = Keep(Put(map, D("DoomAltar", 1), r.Min + new IntVec3(6, 0, 1)));
                var c1 = a1.TryGetComp<CompDNDMDoomAltar>();
                t.Check(c1 != null, "Doom Altar comp");
                var opts = c1?.Options() ?? new List<(IncidentDef, IncidentParms)>();
                t.Note("Doom Altar Mk. I lists " + opts.Count + ": " + string.Join(", ", opts.Select(o => o.Item1.defName)));
                t.Check(opts.Any(o => o.Item1 == IncidentDefOf.RaidEnemy) && opts.All(o => AngelThreatsFire.IsThreat(o.Item1)) && !opts.Any(o => o.Item1 == IncidentDefOf.RaidFriendly),
                    "the list holds the enemy raid and only threats (" + opts.Count + ")");
                t.Check(opts.Any(o => o.Item1 == IncidentDefOf.ManhunterPack), "the list holds the manhunter pack");
                var s = new Snap(map);
                float p0 = Pts(map);
                // the raid's faction, group and arrival are random: a try that finds nothing spawns nothing, so try up to four times
                IncidentParms used = null;
                bool ok = false;
                for (int i = 0; i < 4 && !ok; i++) ok = c1.Fire(IncidentDefOf.RaidEnemy, out used);
                t.Check(ok && used != null && Mathf.Abs(used.points - Mathf.Min(p0 * 3f, Mathf.Max(p0, 20000f))) < 0.5f,
                    "fired an enemy raid with x3 points (" + used?.points.ToString("0.#") + " of " + p0.ToString("0.#") + ")");
                t.Check(s.NewHostiles().Count > 0, "raiders arrived (" + s.NewHostiles().Count + ")");
                t.Check(s.NewLetters().Any(l => (l as ChoiceLetter)?.Text.ToString().Contains(KeyStart("DNDM_AngelThreats_DoomLetter")) == true), "the letter names the altar");
                var call = Gizmo(a1, "DNDM_AngelThreats_DoomCall".Translate());
                t.Check(c1.CooldownLeft > 2 * GenDate.TicksPerDay && call != null && call.Disabled, "Mk. I: cooldown 3 days (" + c1.CooldownLeft + " ticks), the gizmo is disabled");
                s.Clean();
                yield return 1;

                var a3 = Keep(Put(map, D("DoomAltar", 3), r.Min + new IntVec3(9, 0, 1)));
                var c3 = a3.TryGetComp<CompDNDMDoomAltar>();
                s = new Snap(map);
                ok = c3.Fire(IncidentDefOf.ManhunterPack, out used);
                p0 = Pts(map);
                t.Check(ok && s.NewHostiles().Any(p => p.MentalStateDef == MentalStateDefOf.ManhunterPermanent), "Mk. III: a manhunter pack (" + s.NewHostiles().Count + " animals, " + used?.points.ToString("0") + " points)");
                call = Gizmo(a3, "DNDM_AngelThreats_DoomCall".Translate());
                t.Check(c3.CooldownLeft == 0 && call != null && !call.Disabled, "Mk. III: no cooldown, the gizmo stays ready");
                s.Clean();
                yield return 1;

                s = new Snap(map);
                c3.auto = true;
                int before = c3.lastFireTick;
                // it picks a random threat of its list; one that finds nothing on the test map does not count: up to four rounds
                for (int i = 0; i < 4 && c3.lastFireTick <= before; i++)
                {
                    c3.nextAutoTick = Find.TickManager.TicksGame;
                    yield return 260;
                }
                t.Check(c3.lastFireTick > before && c3.nextAutoTick > Find.TickManager.TicksGame + 4 * GenDate.TicksPerDay,
                    "\"by itself\": it called a threat on its own and waits 5 days for the next (" + (c3.nextAutoTick - Find.TickManager.TicksGame) + " ticks)");
                c3.auto = false;
                s.Clean();
                Gone(a1); Gone(a3);
                yield return 1;
            }

            // 4. Summoning Circle: timer, animals, off switch, mechanoids -----------------------------------------------------------------
            {
                var sc = Keep(Put(map, D("Summoning", 1), r.Min + new IntVec3(1, 0, 6)));
                var cs = sc.TryGetComp<CompDNDMSummoning>();
                int now = Find.TickManager.TicksGame;
                t.Check(cs != null && Math.Abs(cs.nextTick - (now + 4 * GenDate.TicksPerDay)) < 2, "Mk. I: first summoning in 4 days (" + (cs.nextTick - now) + " ticks)");
                var s = new Snap(map);
                cs.nextTick = now;
                yield return 260;
                var anim = s.NewHostiles().Where(p => p.RaceProps.Animal && p.MentalStateDef == MentalStateDefOf.ManhunterPermanent).ToList();
                t.Check(anim.Count > 0, "a manhunter pack arrived (" + anim.Count + " " + anim.FirstOrDefault()?.def.label + ")");
                t.Check(cs.nextTick - Find.TickManager.TicksGame > 3 * GenDate.TicksPerDay, "next one in 4 days again");
                s.Clean();

                s = new Snap(map);
                sc.TryGetComp<CompFlickable>().SwitchIsOn = false;
                cs.nextTick = Find.TickManager.TicksGame;
                yield return 260;
                t.Check(s.NewHostiles().Count == 0, "switched off: nothing comes");
                sc.TryGetComp<CompFlickable>().SwitchIsOn = true;
                s.Clean();

                if (Faction.OfMechanoids != null)
                {
                    g.Set(K + "SummonMechs", true); Apply();
                    var choir = Keep(Put(map, D("Choir", 3), r.Min + new IntVec3(3, 0, 8)));   // the Choir must leave the circle's raid alone
                    s = new Snap(map);
                    cs.nextTick = Find.TickManager.TicksGame;
                    yield return 260;
                    var mechs = s.NewHostiles().Where(p => p.Faction == Faction.OfMechanoids).ToList();
                    t.Check(mechs.Count > 0, "with mechanoids on: " + mechs.Count + " mechanoids (" + string.Join(", ", mechs.Select(p => p.def.label).Distinct()) + ")");
                    int mechLords = s.NewLords().Count(l => l.faction == Faction.OfMechanoids);
                    t.Check(mechLords == 1, "a Choir Mk. III on the map: the summoned mechanoids still come as one raid (" + mechLords + " lords)");
                    s.Clean();
                    Gone(choir);
                    g.Set(K + "SummonMechs", false); Apply();
                }
                else t.Note("no mechanoid faction in this game: mechanoid summoning not checked");
                Gone(sc);
                yield return 1;
            }

            // 5. Trumpet: first after a day, a storyteller threat, big chance, timer ------------------------------------------------------
            {
                var tr = Keep(Put(map, D("Trumpet", 2), r.Min + new IntVec3(6, 0, 6)));
                var ct = tr.TryGetComp<CompDNDMTrumpet>();
                int now = Find.TickManager.TicksGame;
                t.Check(ct != null && Math.Abs(ct.nextTick - (now + GenDate.TicksPerDay)) < 2, "first fanfare a day after building it (" + (ct.nextTick - now) + " ticks)");
                g.Set(K + "TrumpetBigChance", 1f); Apply();
                var hb = Keep(Put(map, D("Herald", 3), r.Min + new IntVec3(9, 0, 6)));   // 35 points of a fresh test colony are too few for any big threat
                t.Note("threat points for the trumpet: " + Pts(map).ToString("0"));
                var s = new Snap(map);
                ct.nextTick = Find.TickManager.TicksGame;
                yield return 260;
                bool big = Find.Storyteller.difficulty.allowBigThreats;
                t.Check(ct.last != null && AngelThreatsFire.IsThreat(ct.last) && (!big || ct.last.category == IncidentCategoryDefOf.ThreatBig),
                    "Mk. II sounded: " + ct.last?.defName + " (" + ct.last?.category?.defName + ")");
                t.Check(s.NewLetters().Count == 0 || s.NewLetters().Any(l => (l as ChoiceLetter)?.Text.ToString().Contains(KeyStart("DNDM_AngelThreats_TrumpetLetter")) == true),
                    "its letter names the trumpet (" + s.NewLetters().Count + " letters)");
                t.Check(ct.nextTick - Find.TickManager.TicksGame > 2 * GenDate.TicksPerDay, "next fanfare in 3 days (" + (ct.nextTick - Find.TickManager.TicksGame) + " ticks)");
                s.Clean();
                yield return 30;
                s.Clean();
                Gone(hb);
                g.Set(K + "TrumpetBigChance", 0f); Apply();
                s = new Snap(map);
                ct.last = null;
                ct.nextTick = Find.TickManager.TicksGame;
                yield return 260;
                // a big one only counts when no small threat can fire on the map right now (refire days of the earlier steps, points):
                // with chance 0 the pick tries the small ones first, so a direct pick shows which case this is
                bool smallPossible = !AngelThreatsFire.TrumpetPick(map, 0f, out var direct, out _) || direct?.category == IncidentCategoryDefOf.ThreatSmall;
                t.Check(ct.last != null && (ct.last.category == IncidentCategoryDefOf.ThreatSmall || !smallPossible),
                    "big chance 0: " + ct.last?.defName + " (" + ct.last?.category?.defName + "; small first, big only when no small one can fire"
                    + (smallPossible ? "" : ": none can now, the direct pick is " + direct?.defName) + ")");
                s.Clean();
                yield return 30;
                s.Clean();
                Gone(tr);
            }
        }
    }
}
#endif
