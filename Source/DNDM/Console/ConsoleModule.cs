using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>
    /// "Console": the Devil's Console (2x2 dais) and the Pocket Console (1x1 plate). A pawn standing on it (or any pawn in
    /// range) can be edited in one window: skills, traits, needs, health, age, story, social, status, DLC pages.
    /// Every edit uses the same vanilla calls the dev-mode debug actions use; each edit is one undo step inside the open
    /// window and one line in the "what the Devil did" ledger (ITab on the console).
    /// No DLC needed; the DLC pages show only when their DLC is active. Nothing here touches pawn generation, traders,
    /// quests or raids.
    /// Sub areas (switch whole pages off): Status, Resurrect, Genes, Faith, Royalty, Anomaly.
    /// Settings UI is not built here (the shared settings kit draws it); fields + Scribe keys below.
    /// </summary>
    public sealed class ConsoleModule : DNDMModule
    {
        public static ConsoleModule Instance;
        public override string Id => "Console";
        public override int Order => 1200;
        public override int ArchitectSection => 8;   // next to the Creator: the two "editor" tools sit together

        public const string DefConsole = "DNDM_Console_Devil";
        public const string DefPocket = "DNDM_Console_Pocket";
        public static readonly string[] SubAreas = { "Status", "Resurrect", "Genes", "Faith", "Royalty", "Anomaly" };

        // ---------------- settings (plain fields; the settings kit draws them) ----------------
        /// <summary>Cells around the Devil's Console whose pawns are listed (0 = only pawns standing on it).</summary>
        public float radius = 12f;
        /// <summary>Same for the Pocket Console.</summary>
        public float pocketRadius = 3f;
        /// <summary>List every pawn on the map, not only those in range.</summary>
        public bool mapWide = false;
        /// <summary>Visitors, traders, raiders and wild animals can be edited too (off = colonists, prisoners, slaves, colony animals and mechs only).</summary>
        public bool allowStrangers = true;
        /// <summary>The game pauses while the window is open.</summary>
        public bool pauseWhileOpen = true;
        /// <summary>Ask before steps that cannot be undone (recruit, faction, resurrect, mutants, training).</summary>
        public bool confirmFinal = true;
        /// <summary>Undo steps kept while the window is open.</summary>
        public int undoDepth = 60;
        /// <summary>Lines kept in the ledger (per game).</summary>
        public int ledgerMax = 400;
        /// <summary>Page switches (sub areas). Index = <see cref="SubAreas"/>.</summary>
        public bool[] on = { true, true, true, true, true, true };

        public ConsoleModule() { Instance = this; }

        public float RadiusOf(ThingDef d) => d != null && d.defName == DefPocket ? pocketRadius : radius;

        public override bool SubAreaOn(string sub)
        {
            int i = Array.IndexOf(SubAreas, sub);
            return i < 0 || on[i];
        }

        /// <summary>
        /// True when standing consoles work (switch-off rule: an area that is off still works unless "switched-off areas also stop working")
        /// and the given page is switched on (null page = area only).
        /// </summary>
        public static bool PageOn(string sub) => DNDMAreas.Works("Console") && (sub == null || Instance == null || Instance.SubAreaOn(sub));


        public void Clamp()
        {
            radius = Mathf.Clamp(radius, 0f, 60f);
            pocketRadius = Mathf.Clamp(pocketRadius, 0f, 30f);
            undoDepth = Mathf.Clamp(undoDepth, 1, 500);
            ledgerMax = Mathf.Clamp(ledgerMax, 20, 5000);
        }

        public override void Apply() => Clamp();
    }
}
