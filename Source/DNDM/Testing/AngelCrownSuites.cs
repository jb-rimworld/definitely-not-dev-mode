#if JB_TESTS
// dndm.angelcrown: Angel's Etiquette Board and Angel's Psychic Static (Royalty). Every check measures the real effect: a royal room
// requirement of a real room, the mood offset of a real title thought, a permit's OnCooldown, the neural heat recovery stat and the
// psyfocus a real psychic entropy tick takes.
//   JBFramework/tools/jbmod <DNDM> test dndm.angelcrown <label>
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using JBFramework;
using JBFramework.Testing;
using RimWorld;
using UnityEngine;
using Verse;
using static DNDM.Testing.DNDMTestKit;
using static DNDM.Testing.AreaKit;

namespace DNDM.Testing
{
    /// <summary>Helpers of the W6a suites (Crown, Faith, Gravship).</summary>
    internal static class AngelDlcAKit
    {
        public static ThingDef Def(string area, string fam, int tier) => DefDatabase<ThingDef>.GetNamedSilentFail("DNDM_" + area + "_" + fam + "_Mk" + FaithUtil.Roman[tier - 1]);

        /// <summary>The six / three defs exist, sit in the Angel's tab, carry the area and tier, have the switch and the comp.</summary>
        public static void CheckDefs(TestContext t, string area, params string[] fams)
        {
            foreach (var f in fams)
                for (int tier = 1; tier <= 3; tier++)
                {
                    var d = Def(area, f, tier);
                    var ext = d?.GetModExtension<DNDMDefExtension>();
                    bool ok = d != null && ext?.category == area && ext.tier == tier && d.designationCategory == DNDMArchitect.Angels
                              && d.HasComp(typeof(CompFlickable)) && d.HasComp(typeof(CompAngelDlcA)) && d.tradeability == Tradeability.None
                              && d.label.Contains("Mk. " + FaithUtil.Roman[tier - 1]) && d.designatorDropdown?.defName == "DNDM_Group_" + area + "_" + f;
                    t.Check(ok, "def " + (d?.defName ?? f + " Mk. " + tier + " missing") + ": Angel's tab " + (d?.designationCategory?.defName) + ", label \"" + d?.label + "\"");
                }
        }

        /// <summary>Puts a finished building of the player on the map; the tier caches are cleared by its comp.</summary>
        public static Thing Place(Map map, ThingDef def, IntVec3 near, CellRect? avoid = null)
        {
            var c = CellFinder.RandomClosewalkCellNear(near, map, 8, x => x.Standable(map) && x.GetFirstBuilding(map) == null && (avoid == null || !avoid.Value.Contains(x)));
            if (!c.IsValid) c = CellFinder.RandomClosewalkCellNear(near, map, 20, x => x.Standable(map) && x.GetFirstBuilding(map) == null && (avoid == null || !avoid.Value.Contains(x)));
            if (!c.IsValid) return null;
            return Put(map, def, c);
        }
    }

    sealed class AngelCrownSuite : KitTestSuite
    {
        public override string Name => "dndm.angelcrown";
        public override int MaxTicks => 20000;

        readonly List<Thing> made = new List<Thing>();
        Thing Keep(Thing x) { if (x != null) made.Add(x); return x; }
        static ThingDef D(string fam, int tier) => AngelDlcAKit.Def("AngelCrown", fam, tier);

        public override IEnumerable<int> Run(TestContext t)
        {
            DNDMTestKit.Calm(t, t.Map);
            if (!ModsConfig.RoyaltyActive) { t.Check(AngelCrownModule.Instance == null || !AngelCrownModule.Instance.Available, "without Royalty the area is absent"); yield break; }
            var g = new SettingsGuard();
            var undo = new List<Action>();
            try { foreach (var y in Body(t, g, undo)) yield return y; }
            finally
            {
                foreach (var u in Enumerable.Reverse(undo)) { try { u(); } catch (Exception e) { t.Note("undo failed: " + e.Message); } }
                g.Restore();
                foreach (var x in Enumerable.Reverse(made)) Gone(x);
                made.Clear();
                AngelFamilyTier.ResetAll();
            }
        }

        IEnumerable<int> Body(TestContext t, SettingsGuard g, List<Action> undo)
        {
            var m = AngelCrownModule.Instance;
            var map = t.Map;
            t.Check(m != null && m.Available, "AngelCrown module registered");
            if (m == null) yield break;
            AngelDlcAKit.CheckDefs(t, "AngelCrown", "Etiquette", "Static");
            t.Check(Patched(typeof(RoomRequirement_Impressiveness), "Met") && Patched(typeof(RoomRequirement_Impressiveness), "Label"), "room requirement patched (Met, Label)");
            t.Check(Patched(typeof(FactionPermit), "OnCooldown", MethodType.Getter) && Patched(typeof(RoyalTitlePermitWorker), "FillAidOption") && Patched(typeof(Pawn_RoyaltyTracker), "RoyaltyTrackerTickInterval"),
                "permit cooldown readers transpiled (OnCooldown, FillAidOption, the ready message)");
            t.Check(Patched(typeof(Thought), "MoodOffset") && Patched(typeof(Thought_Memory), "MoodOffset") && Patched(typeof(Thought_DecreeUnmet), "MoodOffset"),
                "MoodOffset patched on Thought, Thought_Memory and the override that skips base (Thought_DecreeUnmet)");
            t.Check(Patched(typeof(Pawn_PsychicEntropyTracker), "PsychicEntropyTrackerTickInterval"), "psychic entropy tick patched");
            bool en = !(LanguageDatabase.activeLanguage?.folderName ?? "").StartsWith("German");
            t.Check(D("Etiquette", 1).description.Contains(en ? "x1.5" : "x1,5") && D("Static", 3).description.Contains("10 %"), "descriptions carry the numbers of the settings (Etiquette Mk. I x1.5, Static Mk. III 10 %)");
            if (!Field(map, 14, 12, out var r)) { t.Check(false, "a free 14x12 area"); yield break; }
            Clear(map, r);
            var center = r.CenterCell;

            // ---------------- baselines without any building ------------------------------------------------------------------------
            var noble = Keep(Colonist(map, center)) as Pawn;
            var psy = Keep(Colonist(map, center)) as Pawn;
            psy.ChangePsylinkLevel(1, false);
            yield return 2;
            // a real room with a gold legendary sculpture
            var inner = CellRect.CenteredOn(new IntVec3(r.minX + 4, 0, r.minZ + 4), 2);
            var room = BuildRoom(map, inner, made);
            foreach (var c in inner) if (c.GetEdifice(map) == null) map.terrainGrid.SetTerrain(c, TerrainDefOf.Concrete);
            var sdef = DefDatabase<ThingDef>.GetNamedSilentFail("SculptureLarge") ?? DefDatabase<ThingDef>.GetNamedSilentFail("SculptureSmall");
            var sc = ThingMaker.MakeThing(sdef, ThingDefOf.Gold);
            sc.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Legendary, ArtGenerationContext.Colony);
            sc.SetFaction(Faction.OfPlayer);
            Keep(GenSpawn.Spawn(sc, inner.CenterCell, map, WipeMode.Vanish));
            map.regionAndRoomUpdater.TryRebuildDirtyRegionsAndRooms();
            room = inner.CenterCell.GetRoom(map);
            Room R() { map.regionAndRoomUpdater.TryRebuildDirtyRegionsAndRooms(); return inner.CenterCell.GetRoom(map); }   // spawning elsewhere can rebuild regions: never keep a Room
            int Imp() => Mathf.RoundToInt(R()?.GetStat(RoomStatDefOf.Impressiveness) ?? 0f);   // the room's stats are recalculated now and then: ask again before each check
            yield return 2;
            float impr = room?.GetStat(RoomStatDefOf.Impressiveness) ?? 0f;
            int ir = Mathf.RoundToInt(impr);
            t.Note("test room impressiveness " + impr.ToString("0.0") + " (" + room?.CellCount + " cells, proper room " + room?.ProperRoom + ")");
            var req = m.RoyalRequirements.OfType<RoomRequirement_Impressiveness>().FirstOrDefault();
            t.Check(req != null && ir >= 2, "a royal impressiveness requirement and a room above 2 impressiveness");
            if (req == null || ir < 2) yield break;
            int oldNeed = req.impressiveness;
            undo.Add(() => req.impressiveness = oldNeed);
            req.impressiveness = ir;
            bool met0 = req.Met(room);
            var precept = new RoomRequirement_Impressiveness { impressiveness = ir };   // not royal: never touched
            // title thought
            Thought_Memory titleTh = null; float v0 = 0f;
            foreach (var n in new[] { "AteFoodInappropriateForTitle", "LostTitle", "DecreeFailed" })
            {
                var td = DefDatabase<ThoughtDef>.GetNamedSilentFail(n);
                if (td == null) continue;
                var th = ThoughtMaker.MakeThought(td) as Thought_Memory;
                if (th == null) continue;
                th.pawn = noble;
                float v = th.MoodOffset();
                if (v < 0f) { titleTh = th; v0 = v; break; }
            }
            t.Check(titleTh != null, "a negative title memory to measure (" + titleTh?.def.defName + " " + v0 + ")");
            var gained = DefDatabase<ThoughtDef>.GetNamedSilentFail("GainedTitle");
            Thought_Memory posTh = gained == null ? null : ThoughtMaker.MakeThought(gained) as Thought_Memory;
            if (posTh != null) posTh.pawn = noble;
            float pos0 = posTh?.MoodOffset() ?? 0f;
            var plain = ThoughtMaker.MakeThought(ThoughtDefOf.AteWithoutTable) as Thought_Memory;
            if (plain != null) plain.pawn = noble;
            float plain0 = plain?.MoodOffset() ?? 0f;
            // permit
            var permit = DefDatabase<RoyalTitlePermitDef>.AllDefsListForReading.FirstOrDefault(p => p.cooldownDays > 0f);
            var empire = Find.FactionManager.FirstFactionOfDef(FactionDefOf.Empire);
            int now = Find.TickManager.TicksGame;
            t.Check(permit != null && empire != null && now > 300, "a permit with a cooldown (" + permit?.defName + "), the Empire, game tick " + now);
            if (permit == null || empire == null || now <= 300) yield break;
            float oldDays = permit.cooldownDays;
            undo.Add(() => permit.cooldownDays = oldDays);
            permit.cooldownDays = (now - 101) / 60000f;          // used at tick 1, the cooldown ended 100 ticks ago
            var fp = new FactionPermit(empire, null, permit);
            SetField(fp, "lastUsedTick", 1);
            bool cool0 = fp.OnCooldown;
            int ticks0 = AngelCrownModule.PermitCooldownTicks(permit);
            // psyfocus and neural heat
            float rec0 = psy.GetStatValue(StatDefOf.PsychicEntropyRecoveryRate);
            float drop0 = PsyDrop(psy);
            t.Check(met0 && precept.Met(room) && !cool0 && ticks0 == permit.CooldownTicks, "baseline: the room meets the need " + ir + ", the permit is ready (" + ticks0 + " ticks)");

            // ---------------- Etiquette Board Mk. I ---------------------------------------------------------------------------------
            var board = Keep(AngelDlcAKit.Place(map, D("Etiquette", 1), new IntVec3(r.maxX - 2, 0, r.maxZ - 2), inner.ExpandedBy(2)));
            t.Check(board != null && m.EtiquetteOn(map) == 1, "Etiquette Board Mk. I stands and counts (tier " + m.EtiquetteOn(map) + ")");
            string insp = board?.GetInspectString() ?? "";
            t.Check(insp.Contains("DNDM_AngelCrown_Inspect".Translate("I").Resolve()), "inspect pane: \"" + insp.Replace("\n", " | ") + "\"");
            bool met1 = req.Met(R());
            string lab = req.Label(R());
            int need1 = Mathf.CeilToInt(ir * 1.5f - 0.0001f);
            t.Check(!met1 && lab.EndsWith("/" + need1), "royal requirement " + ir + " → " + need1 + " (x1.5): the room no longer meets it, label \"" + lab + "\"");
            ir = Imp(); precept.impressiveness = ir;
            t.Check(precept.Met(R()), "a non-royal impressiveness requirement of the same need is untouched (" + ir + ")");
            req.impressiveness = Mathf.Max(1, Mathf.FloorToInt(ir / 1.5f));
            t.Check(req.Met(R()), "need " + req.impressiveness + " x1.5 = " + Mathf.CeilToInt(req.impressiveness * 1.5f - 0.0001f) + " is still met by " + ir);
            req.impressiveness = ir;
            if (titleTh != null)
            {
                float v1 = titleTh.MoodOffset();
                float want = Mathf.Min(v0, Mathf.Max(v0 * 3f, -m.moodCap));
                t.Check(Mathf.Abs(v1 - want) < 0.01f, titleTh.def.defName + ": " + v0.ToString("0.##") + " → " + v1.ToString("0.##") + " (x3, cap -" + m.moodCap + ")");
                g.Set("dndm.angelcrownMoodCap", 2f); Apply();
                float v2 = titleTh.MoodOffset();
                t.Check(Mathf.Abs(v2 - Mathf.Min(v0, -2f)) < 0.01f, "cap 2: " + v2.ToString("0.##") + " (a thought already worse than -2 stays " + v0 + ")");
                g.Set("dndm.angelcrownMoodCap", 30f); Apply();
            }
            t.Check(posTh == null || Mathf.Abs(posTh.MoodOffset() - pos0) < 0.001f, "a positive title thought is untouched (" + pos0 + ")");
            t.Check(plain == null || Mathf.Abs(plain.MoodOffset() - plain0) < 0.001f, "a thought that has nothing to do with titles is untouched (" + plain0 + ")");
            bool cool1 = fp.OnCooldown;
            int ticks1 = AngelCrownModule.PermitCooldownTicks(permit);
            t.Check(cool1 && ticks1 == Mathf.RoundToInt(permit.CooldownTicks * 2f), "permit cooldown x2: " + permit.CooldownTicks + " → " + ticks1 + " ticks, on cooldown again: " + cool1);

            // Mk. III by tier change
            var board3 = KitTiers.Swap(board, KitTiers.SiblingAt(board.def, 3));
            made.Remove(board); Keep(board3);
            t.Check(board3?.def == D("Etiquette", 3) && m.EtiquetteOn(map) == 3, "tier change Etiquette Mk. I → Mk. III");
            int ticks3 = AngelCrownModule.PermitCooldownTicks(permit);
            t.Check(ticks3 == Mathf.RoundToInt(permit.CooldownTicks * 5f), "Mk. III: permit cooldown x5 (" + ticks3 + ")");
            if (titleTh != null)
            {
                float v3 = titleTh.MoodOffset();
                t.Check(Mathf.Abs(v3 - Mathf.Min(v0, Mathf.Max(v0 * 10f, -30f))) < 0.01f, "Mk. III: title thought x10 with cap 30: " + v3.ToString("0.##"));
            }
            // off switch on the building
            var fl = board3.TryGetComp<CompFlickable>();
            fl.SwitchIsOn = false;
            req.impressiveness = Imp();
            t.Check(m.EtiquetteOn(map) == 0 && req.Met(R()) && !fp.OnCooldown, "switched off: the room meets its need again, the permit is ready");
            fl.SwitchIsOn = true;
            t.Check(m.EtiquetteOn(map) == 3, "switched on again");
            // the switch-off rule: family off + "also stop what stands"
            g.Set("dndm.angelcrownOnEtiquette", false); g.Set("dndm.offStopsStanding", true); Apply();
            req.impressiveness = Imp();
            t.Check(m.EtiquetteOn(map) == 0 && req.Met(R()), "family off + \"switched-off areas also stop\": no effect");
            g.Set("dndm.angelcrownOnEtiquette", true); g.Set("dndm.offStopsStanding", false); Apply();
            Gone(board3);
            req.impressiveness = Imp();
            t.Check(m.EtiquetteOn(map) == 0 && req.Met(R()) && !fp.OnCooldown && (titleTh == null || Mathf.Abs(titleTh.MoodOffset() - v0) < 0.001f),
                "board gone: room, permit and mood back to vanilla");

            // ---------------- Psychic Static Mk. I -----------------------------------------------------------------------------------
            var st = Keep(AngelDlcAKit.Place(map, D("Static", 1), new IntVec3(r.maxX - 2, 0, r.maxZ - 2), inner.ExpandedBy(2)));
            float rec1 = psy.GetStatValue(StatDefOf.PsychicEntropyRecoveryRate);
            t.Check(rec0 > 0f && Mathf.Abs(rec1 - rec0 * 0.5f) < 0.0005f, "Static Mk. I: neural heat recovery " + rec0.ToString("0.###") + " → " + rec1.ToString("0.###") + " (x0.5)");
            string expl = StatDefOf.PsychicEntropyRecoveryRate.Worker.GetExplanationFull(StatRequest.For(psy), ToStringNumberSense.Absolute, rec1);
            t.Check(expl.Contains("DNDM_AngelCrown_StatStatic".Translate().Resolve()), "the stat explanation names the static");
            float drop1 = PsyDrop(psy);
            t.Check(drop0 > 0f && Mathf.Abs(drop1 - drop0 * 2f) < drop0 * 0.05f, "Static Mk. I: psyfocus per tick interval " + drop0.ToString("0.000000") + " → " + drop1.ToString("0.000000") + " (x2)");
            var foreigner = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Villager, Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => !f.IsPlayer && !f.HostileTo(Faction.OfPlayer) && f.def.humanlikeFaction), forceGenerateNewPawn: true));
            Keep(GenSpawn.Spawn(foreigner, CellFinder.StandableCellNear(center, map, 6f), map));
            float recF0 = foreigner.GetStatValue(StatDefOf.PsychicEntropyRecoveryRate);
            t.Check(!StatDefOf.PsychicEntropyRecoveryRate.Worker.GetExplanationFull(StatRequest.For(foreigner), ToStringNumberSense.Absolute, recF0).Contains("DNDM_AngelCrown_StatStatic".Translate().Resolve()), "a visitor is not affected (colonists only)");
            var st3 = KitTiers.Swap(st, KitTiers.SiblingAt(st.def, 3)); made.Remove(st); Keep(st3);
            float rec3 = psy.GetStatValue(StatDefOf.PsychicEntropyRecoveryRate);
            float drop3 = PsyDrop(psy);
            t.Check(Mathf.Abs(rec3 - rec0 * 0.1f) < 0.0005f && Mathf.Abs(drop3 - drop0 * 5f) < drop0 * 0.1f, "Static Mk. III: recovery x0.1 (" + rec3.ToString("0.####") + "), psyfocus x5 (" + drop3.ToString("0.000000") + ")");
            // the off switch on the static
            t.Check(Flick(st3, false), "the static has an off switch");
            float recOff = psy.GetStatValue(StatDefOf.PsychicEntropyRecoveryRate), dropOff = PsyDrop(psy);
            t.Check(m.StaticOn(map) == 0 && Mathf.Abs(recOff - rec0) < 0.0005f && Mathf.Abs(dropOff - drop0) < drop0 * 0.05f, "switched off: recovery and psyfocus back to vanilla (" + recOff.ToString("0.####") + ")");
            Flick(st3, true);
            t.Check(Mathf.Abs(psy.GetStatValue(StatDefOf.PsychicEntropyRecoveryRate) - rec0 * 0.1f) < 0.0005f, "switched on again: x0.1 again");
            Gone(st3);
            float recB = psy.GetStatValue(StatDefOf.PsychicEntropyRecoveryRate);
            t.Check(Mathf.Abs(recB - rec0) < 0.0005f && Mathf.Abs(PsyDrop(psy) - drop0) < drop0 * 0.05f, "static gone: recovery and psyfocus back to vanilla");
        }

        /// <summary>Psyfocus one real psychic entropy tick interval of 150 ticks takes from a colonist standing still at 90 %.</summary>
        static float PsyDrop(Pawn p)
        {
            var pe = p.psychicEntropy;
            pe.OffsetPsyfocusDirectly(0.9f - pe.CurrentPsyfocus);
            SetField(pe, "lastMeditationTick", -99999);
            float a = pe.CurrentPsyfocus;
            pe.PsychicEntropyTrackerTickInterval(150);
            return a - pe.CurrentPsyfocus;
        }
    }
}
#endif
