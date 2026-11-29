#if JB_TESTS
// dndm.devilsbots: the Devil's Bots of the MiscRobots area (2.2). Needs Misc. Robots in the run (lowercase packageId as an extra):
//   JBFramework/tools/jbmod DefinitelyNotDevMode test dndm.devilsbots <label> haplo.miscellaneous.robots
// Places real stations, lets them send their bots out by themselves, then checks the real effects: speeds, skills, no damage,
// no battery drain, a hauling job done, the Omni bot's work givers, the setting switch for damage.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using JBFramework.Testing;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using static DNDM.Testing.DNDMTestKit;
using static DNDM.Testing.AreaKit;

namespace DNDM.Testing
{
    sealed class DevilsBotsSuite : OtherModSuite
    {
        public override string Name => "dndm.devilsbots";
        public override int MaxTicks => ShotDir != null ? 120000 : 30000;   // the pictures may move the clock to daylight

        static readonly string[] Kinds = { "Hauler", "Cleaner", "Builder", "Miner", "Farmer", "Cook", "Crafter", "Medic", "Scholar", "Omni" };

        /// <summary>The colonists leave one work type to the bots for a while: priority 0, the old values returned for <see cref="Restore"/>.</summary>
        internal static List<(Pawn, int)> Idle(Map map, WorkTypeDef w)
        {
            var prio = new List<(Pawn, int)>();
            foreach (var c in map.mapPawns.FreeColonistsSpawned)
                if (c.workSettings != null && c.workSettings.EverWork && !c.WorkTypeIsDisabled(w)) { prio.Add((c, c.workSettings.GetPriority(w))); c.workSettings.SetPriority(w, 0); }
            return prio;
        }

        internal static void Restore(List<(Pawn, int)> prio, WorkTypeDef w)
        {
            foreach (var (c, pr) in prio) if (!c.Destroyed && c.workSettings != null && !c.WorkTypeIsDisabled(w)) c.workSettings.SetPriority(w, pr);
        }

        /// <summary>The pawn is busy hauling steel right now (a haul job or steel in its hands).</summary>
        internal static bool HaulingSteel(Pawn p) => p != null && (p.carryTracker?.CarriedThing?.def == ThingDefOf.Steel || (p.CurJob?.targetA.Thing?.def == ThingDefOf.Steel && p.CurJob.def == JobDefOf.HaulToCell));

        Pawn BotOf(Map map, Thing station, string botDef, int waitedFor)
        {
            var d = T(botDef);
            return map.mapPawns.AllPawnsSpawned.FirstOrDefault(p => p.def == d && p.Position.InHorDistOf(station.Position, 30f));
        }

        protected override IEnumerable<int> Body(TestContext t, SettingsGuard g)
        {
            if (OtherKit.Absent(t, MiscRobotsModule.Instance, "Misc. Robots")) yield break;
            var map = t.Map;
            int mark = t.Mark();
            var m = MiscRobotsModule.Instance;

            // defs: 10 kinds x 3 tiers, kind = race = station's spawn name, nothing of Misc. Robots / ++ reused --------------------
            DevilsBots.Collect();
            t.Check(DevilsBots.Bots.Count == 30 && DevilsBots.Stations.Count == 30, "30 Devil's bots and 30 stations (" + DevilsBots.Bots.Count + "/" + DevilsBots.Stations.Count + ")");
            bool names = true;
            foreach (var k in Kinds)
                for (int i = 1; i <= 3; i++)
                {
                    string mk = "Mk" + (i == 1 ? "I" : i == 2 ? "II" : "III");
                    var bot = T("DNDM_Bot_" + k + "_" + mk);
                    var kind = DefDatabase<PawnKindDef>.GetNamedSilentFail("DNDM_Bot_" + k + "_" + mk);
                    var st = T("DNDM_BotStation_" + k + "_" + mk);
                    names &= bot != null && kind != null && kind.race == bot && st != null && st.GetCompProperties<CompProperties_DNDMBotStation>() != null
                             && bot.race?.mechEnabledWorkTypes?.Count > 0 && st.tradeability == Tradeability.None && st.designatorDropdown?.defName == "DNDM_Group_MiscRobots_" + k;
                }
            t.Check(names, "every kind and tier: bot, pawn kind of the same name, its own station in the family dropdown");
            var mrNames = DefDatabase<ThingDef>.AllDefsListForReading.Where(d => d.defName.StartsWith("AIRobot_") || d.defName.StartsWith("RPP_")).ToList();
            t.Check(mrNames.All(d => d.GetModExtension<DNDMDefExtension>() == null), "no def of Misc. Robots / ++ was touched or renamed (" + mrNames.Count + " of theirs)");
            t.Check(!DefDatabase<RecipeDef>.AllDefsListForReading.Any(r => r.ProducedThingDef != null && DevilsBots.Stations.Contains(r.ProducedThingDef)), "no crafting recipe for a Devil's station");
            Entries(t, g, "miscrobots", "DNDM_BotStation_Hauler_MkIII", "DNDM_BotStation_Omni_MkI");
            g.Set("dndm.miscRobotsBotsOn", false); Apply();
            t.Check(OtherKit.Entry(T("DNDM_BotStation_Hauler_MkI"))?.Visible != true && OtherKit.Entry(T("DNDM_MiscRobots_Station"))?.Visible == true,
                    "family Devil's Bots off: the bot stations are hidden, the Robot Station stays");
            g.Set("dndm.miscRobotsBotsOn", true); Apply();

            if (!Field(map, 20, 14, out var r)) { t.Check(false, "a free field"); yield break; }
            Clear(map, r);

            // a hauler Mk. III rolls out by itself ---------------------------------------------------------------------------
            var st3 = Keep(Put(map, T("DNDM_BotStation_Hauler_MkIII"), r.Min + new IntVec3(2, 0, 2)));
            var power = (st3 as ThingWithComps)?.GetComp<CompPowerTrader>();
            t.Check(power != null && power.PowerOn && Mathf.Approximately(power.PowerOutput, 0f), "the station is on without power (0 W)");
            Pawn h = null;
            for (int i = 0; i < 6 && h == null; i++) { yield return 100; h = BotOf(map, st3, "DNDM_Bot_Hauler_MkIII", i); }
            t.Check(h != null && MiscRobotsModule.IsRobot(h) && h.Faction == Faction.OfPlayer, "the station sent its Devil's Hauler Bot Mk. III out by itself (" + h?.GetType().Name + ")");
            if (h == null) yield break;
            // bots are not kept for the clean-up: their station destroys them (Misc. Robots), a second destroy would be a red error
            yield return 60;
            float ws = h.GetStatValue(StatDefOf.WorkSpeedGlobal), mv = h.GetStatValue(StatDefOf.MoveSpeed), carry = h.GetStatValue(StatDefOf.CarryingCapacity);
            var mrHauler = T("AIRobot_Hauler");
            float mrMove = mrHauler?.GetStatValueAbstract(StatDefOf.MoveSpeed) ?? 4.75f;
            t.Check(Mathf.Abs(ws - 12f) < 0.5f, "work speed x12 at Mk. III (" + ws.ToString("0.##") + ")");
            t.Check(mv > 20f && mv > mrMove * 4f, "move speed " + mv.ToString("0.#") + " (Misc. Robots' hauler: " + mrMove.ToString("0.##") + ")");
            t.Check(carry >= 1000f, "carrying capacity " + carry.ToString("0"));
            var skill = h.skills?.GetSkill(SkillDefOf.Construction);
            // levelInt: a hauler's construction counts as "disabled" (its race only hauls), so Level reads 0 while the skill is set
            t.Check(skill != null && skill.levelInt == 20, "skills at 20 (Construction " + skill?.levelInt + ")");
            h.TakeDamage(new DamageInfo(DamageDefOf.Cut, 30f));
            h.TakeDamage(new DamageInfo(DamageDefOf.Bomb, 50f));
            t.Check(!h.health.hediffSet.hediffs.Any(x => x is Hediff_Injury) && !h.Dead && !h.Destroyed, "a cut and a bomb leave no wound");
            h.needs.rest.CurLevel = 0.8f;

            // hauling: steel into a stockpile ---------------------------------------------------------------------------------
            var zone = new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile, map.zoneManager);
            map.zoneManager.RegisterZone(zone);
            var zc = new CellRect(r.maxX - 3, r.minZ + 1, 3, 3);
            foreach (var c in zc) zone.AddCell(c);
            var steel = Drop(map, ThingDefOf.Steel, 60, r.Min + new IntVec3(10, 0, 10));
            if (h.playerSettings != null) h.playerSettings.AreaRestrictionInPawnCurrentMap = null;
            var hp = Idle(map, WorkTypeDefOf.Hauling);
            bool hauled = false, sawHaul = false;
            for (int i = 0; i < 150 && !hauled; i++)
            {
                yield return 20;
                sawHaul |= HaulingSteel(h);
                hauled = zc.Cells.Any(c => c.GetThingList(map).Any(x => x.def == ThingDefOf.Steel));
            }
            Restore(hp, WorkTypeDefOf.Hauling);
            t.Check(sawHaul && hauled, "the hauler bot carried the steel into the stockpile (hauling seen " + sawHaul + ", in the stockpile " + hauled + ")");
            t.Check(h.needs.rest.CurLevel >= 0.799f, "after ~3,000 ticks of work the battery is where it was (" + h.needs.rest.CurLevel.ToStringPercent() + ")");
            foreach (var c in zc) foreach (var x in c.GetThingList(map).Where(x => x.def == ThingDefOf.Steel).ToList()) x.Destroy();
            if (!steel.Destroyed) steel.Destroy();
            zone.Delete();

            // Omni Mk. I: every work giver, slower tier numbers -----------------------------------------------------------------
            var st1 = Keep(Put(map, T("DNDM_BotStation_Omni_MkI"), r.Min + new IntVec3(5, 0, 2)));
            Pawn o = null;
            for (int i = 0; i < 6 && o == null; i++) { yield return 100; o = BotOf(map, st1, "DNDM_Bot_Omni_MkI", i); }
            t.Check(o != null, "the Omni station sent its bot out");
            if (o != null)
            {
                var givers = (Call(o, "GetWorkGivers", false) as IList)?.Cast<WorkGiver>().ToList() ?? new List<WorkGiver>();
                var cooking = DefDatabase<WorkTypeDef>.GetNamedSilentFail("Cooking");
                t.Check(givers.Any(w => w.def.workType == WorkTypeDefOf.Construction) && givers.Any(w => w.def.workType == cooking)
                        && givers.Any(w => w.def.workType == WorkTypeDefOf.Doctor) && givers.Any(w => w.def.workType == WorkTypeDefOf.Hauling),
                        "the Omni bot works as builder, cook, doctor and hauler (" + givers.Select(w => w.def.workType.defName).Distinct().Count() + " work types)");
                t.Check(!o.WorkTypeIsDisabled(WorkTypeDefOf.Construction) && !o.WorkTypeIsDisabled(cooking) && !o.WorkTypeIsDisabled(WorkTypeDefOf.Doctor),
                        "and the game lets it (construction, cooking, doctor not disabled)");
                t.Check(Mathf.Abs(o.GetStatValue(StatDefOf.WorkSpeedGlobal) - 3f) < 0.3f && o.skills.GetSkill(SkillDefOf.Construction).Level == 12, "Mk. I numbers: work x3, skills 12");
                // real work: a steel wall blueprint next to it, the steel on the floor; the Omni bot delivers and builds
                var wallCell = r.Min + new IntVec3(8, 0, 5);
                var bp = GenConstruct.PlaceBlueprintForBuild(ThingDefOf.Wall, wallCell, map, Rot4.North, Faction.OfPlayer, ThingDefOf.Steel);
                var wallSteel = Drop(map, ThingDefOf.Steel, 20, wallCell + new IntVec3(2, 0, 0));
                if (o.playerSettings != null) o.playerSettings.AreaRestrictionInPawnCurrentMap = null;
                var prio = Idle(map, WorkTypeDefOf.Construction);    // the colonists leave it to the bot for a moment
                bool sawBuild = false, built = false;
                for (int i = 0; i < 150 && !built; i++)
                {
                    yield return 20;
                    var wt = o.CurJob?.workGiverDef?.workType;
                    sawBuild |= wt == WorkTypeDefOf.Construction;
                    built = wallCell.GetThingList(map).Any(x => x.def == ThingDefOf.Wall);
                }
                Restore(prio, WorkTypeDefOf.Construction);
                t.Check(sawBuild, "the Omni bot took a construction job by itself");
                t.Check(built, "and the wall stands");
                foreach (var x in wallCell.GetThingList(map).Where(x => x.def == ThingDefOf.Wall || x is Blueprint || x is Frame).ToList()) x.Destroy();
                if (!bp.Destroyed) bp.Destroy();
                if (!wallSteel.Destroyed) wallSteel.Destroy();
            }

            // settings: live, on the defs --------------------------------------------------------------------------------------
            g.Set("dndm.miscRobotsBotMoveSpeedIII", 30f); Apply();
            t.Check(h.GetStatValue(StatDefOf.MoveSpeed) > mv + 4f, "Mk. III move speed setting 30: " + h.GetStatValue(StatDefOf.MoveSpeed).ToString("0.#"));
            g.Set("dndm.miscRobotsBotInvincible", false); Apply();
            var cut = new DamageInfo(DamageDefOf.Cut, 3f);
            cut.SetIgnoreArmor(true);   // the bot's armour deflects a light cut now and then: the test is about the setting, not luck
            float dmgFactor = h.GetStatValue(StatDefOf.IncomingDamageFactor);
            h.TakeDamage(cut);
            t.Check(dmgFactor > 0.5f && h.health.hediffSet.hediffs.Any(x => x is Hediff_Injury), "invincibility off: a cut wounds the bot (damage x" + dmgFactor.ToString("0.##") + ")");
            g.Set("dndm.miscRobotsBotInvincible", true); Apply();
            int before = h.health.hediffSet.hediffs.Count(x => x is Hediff_Injury);
            h.TakeDamage(cut);
            t.Check(h.health.hediffSet.hediffs.Count(x => x is Hediff_Injury) == before, "and back on: no new wound");
            g.Set("dndm.miscRobotsBotNoBattery", false); Apply();
            t.Check(h.GetStatValue(StatDefOf.RestFallRateFactor) > 0.5f, "battery setting off: the bot drains like any robot");
            g.Set("dndm.miscRobotsBotNoBattery", true); Apply();
            t.Check(h.GetStatValue(StatDefOf.RestFallRateFactor) < 0.001f, "and on again");

            // switched off with "switched-off areas also stop what stands": the bots are plain robots, and Devil's again afterwards
            foreach (var (what, off, on) in new (string, Action, Action)[]
            {
                ("the area", () => g.Section("miscrobots", false), () => g.Section("miscrobots", true)),
                ("the Devil's Bots family", () => g.Set("dndm.miscRobotsBotsOn", false), () => g.Set("dndm.miscRobotsBotsOn", true)),
            })
            {
                off(); g.Set("dndm.offStopsStanding", true); Apply();
                float dmgOff = h.GetStatValue(StatDefOf.IncomingDamageFactor), mvOff = h.GetStatValue(StatDefOf.MoveSpeed), restOff = h.GetStatValue(StatDefOf.RestFallRateFactor);
                t.Check(dmgOff > 0.5f && restOff > 0.5f && Mathf.Abs(mvOff - mrMove) < 0.6f,
                        what + " off with \"also stop\": a plain robot (damage x" + dmgOff.ToString("0.##") + ", battery x" + restOff.ToString("0.##") + ", move " + mvOff.ToString("0.##") + ", Misc. Robots' hauler " + mrMove.ToString("0.##") + ")");
                on(); g.Set("dndm.offStopsStanding", false); Apply();
                t.Check(h.GetStatValue(StatDefOf.IncomingDamageFactor) < 0.001f && h.GetStatValue(StatDefOf.MoveSpeed) > mv, "on again: Devil's numbers again");
            }

            // the station goes, its bot goes with it (Misc. Robots' own rule) ---------------------------------------------------
            Gone(st3);
            yield return 30;
            t.Check(h.Destroyed || !h.Spawned, "station gone: its bot goes with it");

            // pictures for the Workshop page (only with JB_UI_SHOTS): every kind of Devil's bot in front of its station, Devil's mechs
            if (ShotDir != null) foreach (var y in Pictures(t, map)) yield return y;
            t.CheckNoRedErrors(mark, "no red errors from the Devil's Bots");
        }

        static readonly (string kind, int tier)[] ShotBots =
        {
            ("Hauler", 3), ("Cleaner", 2), ("Builder", 3), ("Miner", 1), ("Farmer", 2), ("Cook", 3), ("Crafter", 1), ("Medic", 2), ("Scholar", 3), ("Omni", 3),
        };

        static void Quiet()
        {
            try { foreach (var l in Find.LetterStack.LettersListForReading.ToList()) Find.LetterStack.RemoveLetter(l); } catch { }
            try { Messages.Clear(); } catch { }
            foreach (var w in Find.WindowStack.Windows.ToList()) if (!(w is ImmediateWindow)) w.Close(false);
            Find.Selector.ClearSelection();
        }

        /// <summary>The pawn stands still at <paramref name="cell"/>, facing south (a long wait job; drafted when it can be).</summary>
        static void Pose(Pawn p, IntVec3 cell)
        {
            p.Position = cell; p.Notify_Teleported(); p.pather?.StopDead(); p.jobs.StopAll();
            if (p.drafter != null && p.drafter.ShowDraftGizmo) p.drafter.Drafted = true;
            var j = JobMaker.MakeJob(p.Drafted ? JobDefOf.Wait_Combat : JobDefOf.Wait);
            j.expiryInterval = 100000;
            p.jobs.StartJob(j, JobCondition.InterruptForced);
            p.Rotation = Rot4.South;
        }

        IEnumerable<int> Pictures(TestContext t, Map map)
        {
            var tm = Find.TickManager;
            var speed = tm.CurTimeSpeed;
            if (!Field(map, 26, 12, out var r)) { t.Check(false, "a free 26x12 field for the pictures"); yield break; }
            Clear(map, r);
            Calm(t, map);
            try { var wm = map.weatherManager; wm.curWeather = WeatherDefOf.Clear; wm.lastWeather = WeatherDefOf.Clear; } catch { }
            int hour = GenLocalDate.HourOfDay(map);
            if (hour < 9 || hour > 15) tm.DebugSetTicksGame(tm.TicksGame + ((36 - hour) % 24) * 2500);

            // one station per kind in a row, mixed tiers (the tint shows the tier); each bot rolls out and is posed in front of it
            var stations = new List<(Thing st, string bot)>();
            for (int i = 0; i < ShotBots.Length; i++)
            {
                var (kind, tier) = ShotBots[i];
                string mk = "Mk" + (tier == 1 ? "I" : tier == 2 ? "II" : "III");
                stations.Add((Keep(Put(map, T("DNDM_BotStation_" + kind + "_" + mk), r.Min + new IntVec3(2 + i * 2, 0, 7))), "DNDM_Bot_" + kind + "_" + mk));
            }
            var bots = new Pawn[stations.Count];
            for (int w = 0; w < 12 && bots.Any(b => b == null); w++)
            {
                yield return 100;
                for (int i = 0; i < stations.Count; i++) if (bots[i] == null && stations[i].st != null) bots[i] = BotOf(map, stations[i].st, stations[i].bot, w);
            }
            t.Check(bots.All(b => b != null), "pictures: every station sent its bot out (" + bots.Count(b => b != null) + " of " + bots.Length + ")");

            // Devil's mechs (Biotech): a gestator with a militor, a scyther and a lancer that have a Devil's Core
            var mechs = new List<Pawn>();
            var gm = GenesModule.Instance;
            if (ModsConfig.BiotechActive && gm != null && gm.Available && DevilsCore.Def != null)
            {
                var gest = Keep(Spawn(map, gm.gestator, null, r.Min + new IntVec3(19, 0, 2), Rot4.South)) as Building_DNDMGestator;
                foreach (var (race, tier) in new[] { ("Mech_Militor", 3), ("Mech_Scyther", 2), ("Mech_Lancer", 3) })
                {
                    var d = DefDatabase<ThingDef>.GetNamedSilentFail(race);
                    var mech = d == null || gest == null ? null : Keep(gest.MakeCore(d, tier));
                    if (mech != null) mechs.Add(mech);
                }
                t.Check(mechs.Count == 3, "pictures: three Devil's mechs with a core (" + mechs.Count + ")");
            }
            else t.Note("pictures: no Biotech in this run, no Devil's mechs in the picture");

            tm.CurTimeSpeed = TimeSpeed.Normal;
            try
            {
                using (t.ScreenHeight(1080))
                {
                    for (int i = 0; i < bots.Length; i++) if (bots[i] != null && bots[i].Spawned) Pose(bots[i], r.Min + new IntVec3(2 + i * 2, 0, 5));
                    for (int i = 0; i < mechs.Count; i++) if (mechs[i].Spawned) Pose(mechs[i], r.Min + new IntVec3(4 + i * 4, 0, 2));
                    var center = r.Min + new IntVec3(11, 0, 5);
                    // the harness drops the first picture of a run, and the first frames after a camera jump draw no pawns: settle, then look
                    for (int k = 0; k < 2; k++)
                    {
                        Quiet();
                        Find.CameraDriver.SetRootPosAndSize(center.ToVector3Shifted(), 5.5f);
                        foreach (var y in t.Frames(8)) yield return y;
                        Find.CameraDriver.SetRootPosAndSize(center.ToVector3Shifted(), 5f);
                        foreach (var y in t.Frames(30)) yield return y;
                        t.Check(Shot(t, k == 0 ? "bots_warmup" : "bots_row"), "picture " + (k == 0 ? "(warm-up)" : "of the bots and mechs"));
                    }
                    Quiet();
                    Find.CameraDriver.SetRootPosAndSize((r.Min + new IntVec3(8, 0, 4)).ToVector3Shifted(), 3.5f);
                    foreach (var y in t.Frames(30)) yield return y;
                    t.Check(Shot(t, "bots_close"), "close picture of the bots and mechs");
                }
            }
            finally
            {
                foreach (var p in mechs) if (p.drafter != null && !p.Destroyed) p.drafter.Drafted = false;
                tm.CurTimeSpeed = speed;
            }
        }
    }
}
#endif
