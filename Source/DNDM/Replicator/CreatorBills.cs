using RimWorld;
using UnityEngine;
using Verse;

namespace DNDM
{
    /// <summary>Turns resolved preset lines into Creator bills (used by the dialog and by tests).</summary>
    public static class CreatorBills
    {
        public static bool HasBillFor(BillStack stack, CreatorLine l)
        {
            if (stack == null || l?.def == null) return false;
            for (int i = 0; i < stack.Count; i++)
                if (stack[i] is Bill_DNDMReplicate b && b.targetDef == l.def && (b.stuffDef == l.stuff || !l.def.MadeFromStuff)) return true;
            return false;
        }

        /// <summary>X = target count ("do until X") or number of runs ("X times").</summary>
        public static void ApplyRepeat(Bill_DNDMReplicate bill, BillRepeatModeDef m, int x, int perRun)
        {
            bill.repeatMode = m ?? BillRepeatModeDefOf.TargetCount;
            if (bill.repeatMode == BillRepeatModeDefOf.TargetCount)
            {
                bill.targetCount = Mathf.Max(1, x);
                bill.unpauseWhenYouHave = Mathf.Max(0, bill.targetCount - Mathf.Max(1, perRun));
            }
            else if (bill.repeatMode == BillRepeatModeDefOf.RepeatCount) bill.repeatCount = Mathf.Max(1, x);
        }

        public struct Result { public int added, skipped, failed, capped; }

        /// <summary>One bill per line: one stack (or one thing) per run, "until X" = line target by default.</summary>
        public static Result AddLines(BillStack stack, System.Collections.Generic.List<CreatorLine> lines, BillRepeatModeDef repeat, bool skipExisting)
        {
            var r = new Result();
            if (stack == null || lines == null || ReplicatorModule.Recipe == null) return r;
            foreach (var l in lines)
            {
                if (skipExisting && HasBillFor(stack, l)) { r.skipped++; continue; }
                if (stack.Count >= ITab_DNDMReplicatorBills.MaxBills) { r.capped++; continue; }
                if (!ReplicatorCatalog.TestMake(l.def, l.stuff, out _)) { r.failed++; continue; }
                var bill = new Bill_DNDMReplicate(ReplicatorModule.Recipe);
                int perRun = l.AmountPerRun;
                bill.SetTarget(l.def, l.stuff, perRun, l.quality);
                // gear counts what colonists wear/carry, so "one per colonist" really stops at one each
                if (l.def.IsApparel || l.def.IsWeapon) bill.includeEquipped = true;
                int x = repeat == BillRepeatModeDefOf.RepeatCount ? Mathf.CeilToInt(l.target / (float)perRun) : l.target;
                ApplyRepeat(bill, repeat, x, perRun);
                stack.AddBill(bill);
                r.added++;
            }
            return r;
        }
    }
}
