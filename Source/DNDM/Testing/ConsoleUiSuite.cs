#if JB_TESTS
// dndm.consoleui: the Devil's Console window at three screen sizes (1280x720, 1920x1080, 2560x1440: the test screen is 2560x1440 and the UI
// scale makes it look like the smaller ones, exactly as a player's UI scale does), every page of a colonist, an animal, a mech and a
// corpse drawn, layout parts inside the window, nothing thrown; with JB_UI_SHOTS one screenshot per size and page.
//   JB_UI_SHOTS=1 JBFramework/tools/jbmod DefinitelyNotDevMode test dndm.consoleui <label>
using System.Collections.Generic;
using System.Linq;
using JBFramework.Testing;
using RimWorld;
using UnityEngine;
using Verse;
using static DNDM.Testing.DNDMTestKit;
using static DNDM.Testing.AreaKit;

namespace DNDM.Testing
{
    sealed class ConsoleUiSuite : KitTestSuite
    {
        public override string Name => "dndm.consoleui";
        public override int MaxTicks => 60000;

        static bool Inside(Rect a, Rect b, float slack = 0.5f) => a.xMin >= b.xMin - slack && a.yMin >= b.yMin - slack && a.xMax <= b.xMax + slack && a.yMax <= b.yMax + slack;
        static string R(Rect r) => "(" + r.x.ToString("0") + "," + r.y.ToString("0") + " " + r.width.ToString("0") + "x" + r.height.ToString("0") + ")";

        public override IEnumerable<int> Run(TestContext t)
        {
            var made = new List<Thing>();
            float scale0 = Prefs.UIScale;
            var g = new SettingsGuard();
            try { foreach (var y in Body(t, made, g)) yield return y; }
            finally
            {
                Prefs.UIScale = scale0;
                g.Restore();
                ConsoleKit.CloseAll();
                foreach (var x in made) Gone(x);
            }
        }

        IEnumerable<int> Body(TestContext t, List<Thing> made, SettingsGuard g)
        {
            var map = t.Map;
            if (!Field(map, 20, 14, out var r)) { t.Check(false, "a free 20x14 field"); yield break; }
            Clear(map, r);
            var cell = r.CenterCell;
            var con = Spawn(map, ConsoleKit.Console, null, cell, Rot4.North) as Building_DNDMConsole;
            made.Add(con);
            var p = Colonist(map, cell); made.Add(p);
            p.Position = cell; p.Notify_Teleported(); p.jobs.StopAll(); if (p.drafter != null) p.drafter.Drafted = true;
            var p2 = Colonist(map, cell + new IntVec3(3, 0, 0)); made.Add(p2);
            var dog = ConsoleKit.Animal(map, "Husky", cell + new IntVec3(-3, 0, 0), Faction.OfPlayer); if (dog != null) made.Add(dog);
            Pawn mech = null;
            var mk = ModsConfig.BiotechActive ? DefDatabase<PawnKindDef>.GetNamedSilentFail("Mech_Militor") : null;
            if (mk != null) { mech = PawnGenerator.GeneratePawn(new PawnGenerationRequest(mk, Faction.OfPlayer, forceGenerateNewPawn: true)); GenSpawn.Spawn(mech, cell + new IntVec3(0, 0, 3), map); made.Add(mech); }
            var dead = Colonist(map, cell); made.Add(dead);
            dead.Position = cell + new IntVec3(1, 0, 1); dead.Notify_Teleported(); dead.Kill(null);
            var corpse = dead.Corpse; if (corpse != null) made.Add(corpse);
            // a wounded, long-trait pawn makes the pages realistic
            var leg = p.health.hediffSet.GetNotMissingParts().FirstOrDefault(x => x.def == BodyPartDefOf.Leg);
            p.health.AddHediff(HediffMaker.MakeHediff(HediffDefOf.Cut, p, leg), leg);

            Find.CameraDriver.SetRootPosAndSize(cell.ToVector3Shifted(), 14f);
            // the UI scale turns the real (virtual) screen into the size a player would have: 1280x720, 1920x1080, 2560x1440
            var sizes = new[] { (720f, "1280x720"), (1080f, "1920x1080"), (1440f, "2560x1440") };
            int shots = 0;
            foreach (var (h, tag) in sizes)
            {
                Prefs.UIScale = Screen.height / h;
                foreach (var y in Frames(4)) yield return y;
                t.Note(tag + ": UI " + UI.screenWidth + "x" + UI.screenHeight + " (real " + Screen.width + "x" + Screen.height + ", scale " + Prefs.UIScale.ToString("0.###") + ")");
                var screen = new Rect(0f, 0f, UI.screenWidth, UI.screenHeight);
                var dlg = new Dialog_DNDMConsole(con, p);
                dlg.forcePause = false;      // a paused game stops the test runner's ticks
                Find.WindowStack.Add(dlg);
                foreach (var y in Frames(4)) yield return y;
                t.Check(Inside(dlg.windowRect, screen), tag + ": window " + R(dlg.windowRect) + " inside the screen " + R(screen));
                t.Check(dlg.windowRect.width >= Mathf.Min(1000f, screen.width - 24f) - 1f && dlg.windowRect.height >= Mathf.Min(720f, screen.height - 24f) - 1f, tag + ": window uses its design size or the screen");
                dlg.ActFillAll();   // an undo step, so the header shows the Undo button
                var targets = new List<(Thing who, string name)> { (p, "colonist") };
                if (dog != null) targets.Add((dog, "animal"));
                if (mech != null) targets.Add((mech, "mech"));
                if (corpse != null) targets.Add((corpse, "corpse"));
                foreach (var (who, name) in targets)
                {
                    dlg.Select(who);
                    if (who == p) dlg.other = p2;
                    var pages = dlg.Pages();
                    t.Check(pages.Count > 0, tag + " " + name + ": pages " + string.Join(", ", pages));
                    foreach (var page in pages)
                    {
                        if (name != "colonist" && (page == "Health" || page == "Needs" || page == "Skills" || page == "Traits")) continue;
                        dlg.tab = page;
                        foreach (var y in Frames(3)) yield return y;
                        int f0 = Time.frameCount;
                        foreach (var y in Frames(2)) yield return y;
                        var L = dlg.Last;
                        bool drawn = L.Page == page && L.Frame >= f0 - 1;
                        t.Check(drawn && L.PageError == null, tag + " " + name + " " + page + ": drawn, nothing thrown" + (L.PageError != null ? " (" + L.PageError + ")" : ""));
                        bool inside = Inside(L.Targets, L.In) && Inside(L.Header, L.In) && Inside(L.Tabs, L.In) && Inside(L.Body, L.In) && Inside(L.Foot, L.In)
                            && L.Targets.xMax <= L.Body.xMin && L.Tabs.yMax <= L.Body.yMin + 0.5f && L.Body.yMax <= L.Foot.yMin + 0.5f && L.Body.height >= 200f;
                        t.Check(inside, tag + " " + name + " " + page + ": targets " + R(L.Targets) + ", tabs " + R(L.Tabs) + " (" + L.TabRows + " rows), body " + R(L.Body) + " inside " + R(L.In));
                        if (Shot("dndm_console_" + tag + "_" + name + "_" + page)) shots++;
                        foreach (var y in Frames(2)) yield return y;
                    }
                }
                // the Overview with a picker open (backstory list on the right)
                dlg.Select(p);
                dlg.tab = "Overview";
                dlg.OpenPick("Childhood");
                foreach (var y in Frames(4)) yield return y;
                t.Check(dlg.Last.PageError == null, tag + ": Overview with the childhood picker drawn");
                if (Shot("dndm_console_" + tag + "_colonist_Overview_picker")) shots++;
                foreach (var y in Frames(2)) yield return y;
                dlg.Close(false);
                foreach (var y in Frames(2)) yield return y;
            }
            if (ShotDir != null) t.Check(shots > 0, "screenshots written: " + shots);
        }
    }
}
#endif
