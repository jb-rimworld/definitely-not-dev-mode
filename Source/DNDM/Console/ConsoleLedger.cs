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
    /// Per game state of the Console area: the ledger, frozen needs and pawns freed from work incapabilities. Saved through the
    /// framework (<c>r.SaveData</c>, inside JB Framework's game component), so a save names no class of this mod. Only ints, strings and
    /// defs are saved (no references): removing the mod or losing a world pawn never leaves a dangling reference.
    /// </summary>
    public sealed class ConsoleState
    {
        /// <summary>The state of the running game (a new one per game; see <see cref="Reset"/>).</summary>
        public static ConsoleState Instance;

        public List<ConsoleLedgerEntry> ledger = new List<ConsoleLedgerEntry>();
        public List<ConsoleFrozenNeed> frozen = new List<ConsoleFrozenNeed>();
        List<int> freedList = new List<int>();

        /// <summary>Pawns whose work incapabilities are lifted (read by the work tag patch, hot path).</summary>
        public static readonly HashSet<int> Freed = new HashSet<int>();

        /// <summary>The framework's per-game reset (new game, or before a save is read).</summary>
        public static void Reset() { Instance = new ConsoleState(); Freed.Clear(); }

        public static ConsoleState Get() => Instance ?? (Current.Game != null ? Instance = new ConsoleState() : null);

        /// <summary>SaveData callback (and the legacy component's ExposeData for saves made before 2.0's save support).</summary>
        public static void Expose() => (Instance ?? (Instance = new ConsoleState())).ExposeData();

        public void ExposeData()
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

        /// <summary>Every tick from the mod's OnTick (framework): keeps frozen needs full, follows the area switch, prunes old entries.</summary>
        public void Tick(int ticks)
        {
            if (ticks % 60 != 0) return;
            if (ticks % 60000 == 0) Prune();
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

        /// <summary>
        /// Right after the pawn's own needs fell (Pawn_NeedsTracker's 150-tick interval, see Patch_ConsoleFrozenNeedsInterval): its kept-full
        /// needs go back to full at once, so no hunger or rest factor (Angel's Glutton Bell, world rules, genes) ever shows between two
        /// of the 60-tick top-ups of <see cref="Tick"/>. Kept-full means full.
        /// </summary>
        public void TopUpNow(Pawn p)
        {
            if (p?.needs == null || frozen.Count == 0) return;
            int id = p.thingIDNumber;
            bool any = false;
            for (int i = 0; i < frozen.Count; i++) if (frozen[i].pawnId == id) { any = true; break; }
            if (!any || !DNDMAreas.Works("Console")) return;
            for (int i = 0; i < frozen.Count; i++)
            {
                if (frozen[i].pawnId != id) continue;
                Need n = p.needs.TryGetNeed(frozen[i].need);
                if (n != null && n.CurLevel < n.MaxLevel) n.CurLevel = n.MaxLevel;
            }
        }

        /// <summary>Prepare for removal: forgets the ledger, frozen needs and freed pawns (work incapabilities come back at once).</summary>
        public void ClearAll(List<string> report)
        {
            int n = ledger.Count + frozen.Count + Freed.Count;
            var freedIds = new HashSet<int>(Freed);
            ledger.Clear(); frozen.Clear(); Freed.Clear(); freedList.Clear();
            foreach (Pawn p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive)
                if (freedIds.Contains(p.thingIDNumber)) p.Notify_DisabledWorkTypesChanged();
            if (n > 0) report?.Add("Console: ledger, kept-full needs and freed pawns cleared (" + n + " entries)");
        }

        /// <summary>
        /// Frozen-need and freed entries of pawns that are dead or no longer exist are dropped once a day (the list never grows forever).
        /// The ledger itself is capped by its own setting.
        /// </summary>
        public int Prune()
        {
            var alive = new HashSet<int>();
            foreach (Pawn p in PawnsFinder.All_AliveOrDead) if (p != null && !p.Dead && !p.Destroyed && !p.Discarded) alive.Add(p.thingIDNumber);
            int n = frozen.RemoveAll(f => !alive.Contains(f.pawnId));
            int before = Freed.Count;
            Freed.RemoveWhere(id => !alive.Contains(id));
            return n + before - Freed.Count;
        }
    }

    /// <summary>
    /// The Console's game component of saves made before 2.0's save support. Kept (same name) only so those saves load: its
    /// ExposeData reads the old fields into <see cref="ConsoleState"/>; the framework never writes it again and drops it after the load
    /// (<c>r.LegacyComponent</c>), so new saves name no class of this mod.
    /// </summary>
    public class GameComponent_DNDMConsole : GameComponent
    {
        public GameComponent_DNDMConsole(Game game) { }

        public override void ExposeData()
        {
            if (Scribe.mode == LoadSaveMode.Saving) return;   // never written (the framework strips it anyway)
            ConsoleState.Expose();
        }
    }
}
