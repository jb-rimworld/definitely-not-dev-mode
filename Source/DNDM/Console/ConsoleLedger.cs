using System.Collections.Generic;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>One line of "what the Devil did".</summary>
    public class ConsoleLedgerEntry : IExposable
    {
        public int tick;
        public int pawnId = -1;
        public int consoleId = -1;
        public string pawnLabel;
        public string text;
        public bool final;

        public void ExposeData()
        {
            Scribe_Values.Look(ref tick, "tick", 0);
            Scribe_Values.Look(ref pawnId, "pawnId", -1);
            Scribe_Values.Look(ref consoleId, "consoleId", -1);
            Scribe_Values.Look(ref pawnLabel, "pawnLabel");
            Scribe_Values.Look(ref text, "text");
            Scribe_Values.Look(ref final, "final", false);
        }
    }

    /// <summary>A need kept at full for one pawn (by thingIDNumber, so no pawn reference is ever saved).</summary>
    public class ConsoleFrozenNeed : IExposable
    {
        public int pawnId;
        public NeedDef need;

        public void ExposeData()
        {
            Scribe_Values.Look(ref pawnId, "pawnId", 0);
            Scribe_Defs.Look(ref need, "need");
        }
    }

    /// <summary>
    /// Per game state of the Console area: the ledger, frozen needs and pawns freed from work incapabilities.
    /// Only ints, strings and defs are saved (no references), so removing the mod or losing a world pawn never leaves a
    /// dangling reference. Discovered by RimWorld through the (Game) constructor.
    /// </summary>
    public class GameComponent_DNDMConsole : GameComponent
    {
        public static GameComponent_DNDMConsole Instance;

        public List<ConsoleLedgerEntry> ledger = new List<ConsoleLedgerEntry>();
        public List<ConsoleFrozenNeed> frozen = new List<ConsoleFrozenNeed>();
        List<int> freedList = new List<int>();

        /// <summary>Pawns whose work incapabilities are lifted (read by the work tag patch, hot path).</summary>
        public static readonly HashSet<int> Freed = new HashSet<int>();

        public GameComponent_DNDMConsole(Game game) { Instance = this; Freed.Clear(); }

        public static GameComponent_DNDMConsole Get() => Instance ?? Current.Game?.GetComponent<GameComponent_DNDMConsole>();

        public override void ExposeData()
        {
            if (Scribe.mode == LoadSaveMode.Saving) { freedList.Clear(); freedList.AddRange(Freed); }
            Scribe_Collections.Look(ref ledger, "ledger", LookMode.Deep);
            Scribe_Collections.Look(ref frozen, "frozen", LookMode.Deep);
            Scribe_Collections.Look(ref freedList, "freed", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (ledger == null) ledger = new List<ConsoleLedgerEntry>();
                if (frozen == null) frozen = new List<ConsoleFrozenNeed>();
                if (freedList == null) freedList = new List<int>();
                frozen.RemoveAll(f => f == null || f.need == null);
                ledger.RemoveAll(e => e == null);
                Freed.Clear();
                foreach (int id in freedList) Freed.Add(id);
            }
        }

        public void Log(Pawn p, int consoleId, string text, bool final)
        {
            ledger.Add(new ConsoleLedgerEntry
            {
                tick = Find.TickManager?.TicksGame ?? 0,
                pawnId = p?.thingIDNumber ?? -1,
                pawnLabel = p?.LabelShortCap ?? "?",
                consoleId = consoleId,
                text = text,
                final = final,
            });
            int max = ConsoleModule.Instance?.ledgerMax ?? 400;
            if (ledger.Count > max) ledger.RemoveRange(0, ledger.Count - max);
        }

        // ---------------- frozen needs ----------------
        public bool IsFrozen(Pawn p, NeedDef d)
        {
            for (int i = 0; i < frozen.Count; i++)
                if (frozen[i].pawnId == p.thingIDNumber && frozen[i].need == d) return true;
            return false;
        }

        public void SetFrozen(Pawn p, NeedDef d, bool on)
        {
            frozen.RemoveAll(f => f.pawnId == p.thingIDNumber && f.need == d);
            if (on) frozen.Add(new ConsoleFrozenNeed { pawnId = p.thingIDNumber, need = d });
        }

        public static void SetFreed(Pawn p, bool on)
        {
            if (on) Freed.Add(p.thingIDNumber); else Freed.Remove(p.thingIDNumber);
            p.Notify_DisabledWorkTypesChanged();
        }

        static readonly Dictionary<int, Pawn> tmpById = new Dictionary<int, Pawn>();

        bool lastWorks = true;

        /// <summary>
        /// Freed pawns' disabled work lists are cached by vanilla (and emptied by our postfix); when the Console area stops or starts
        /// working, those caches are rebuilt so the old incapabilities come back at once (and go again).
        /// </summary>
        void CheckAreaSwitch(bool works)
        {
            if (works == lastWorks) return;
            lastWorks = works;
            if (Freed.Count == 0) return;
            foreach (Pawn p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive)
                if (Freed.Contains(p.thingIDNumber)) p.Notify_DisabledWorkTypesChanged();
        }

        public override void GameComponentTick()
        {
            if (Find.TickManager.TicksGame % 60 != 0) return;
            bool works = DNDMAreas.Works("Console");
            CheckAreaSwitch(works);
            if (frozen.Count == 0 || !works) return;
            tmpById.Clear();
            foreach (Pawn p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive) tmpById[p.thingIDNumber] = p;
            for (int i = 0; i < frozen.Count; i++)
            {
                if (!tmpById.TryGetValue(frozen[i].pawnId, out Pawn p) || p.needs == null) continue;
                Need n = p.needs.TryGetNeed(frozen[i].need);
                if (n != null && n.CurLevel < n.MaxLevel) n.CurLevel = n.MaxLevel;
            }
            tmpById.Clear();
        }
    }
}
