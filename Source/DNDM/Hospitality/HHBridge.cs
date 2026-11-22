using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Soft bridge to Hearth &amp; Harbor (H&amp;H). DNDM has no compile-time reference to any H&amp;H DLL: everything goes through the
    /// game's own incident def, a few reflected public members and two Harmony patches that are only applied when H&amp;H is loaded.
    /// Every call is wrapped, so an H&amp;H update that renames something costs one log line and the feature stops, nothing else.
    /// </summary>
    public static class HHBridge
    {
        public const string PackageId = "juliusberger00.hearthharbor";
        static bool? active;

        /// <summary>H&amp;H is in the active mod list and its main assembly is loaded.</summary>
        public static bool Active
        {
            get
            {
                if (active == null)
                {
                    try { active = ModsConfig.IsActive(PackageId) && AccessTools.TypeByName("Hearth.Guests.GuestArrival") != null; }
                    catch (Exception e) { DNDMLog.Warn("Hospitality: could not check for Hearth & Harbor: " + e.Message); active = false; }
                }
                return active.Value;
            }
        }

        static readonly HashSet<string> warned = new HashSet<string>();
        static void WarnOnce(string key, string msg) { if (warned.Add(key)) DNDMLog.Warn("Hospitality: " + msg); }

        // ------------------------------------------------------------------ money (Hearth.Money is a struct with a long constructor)
        static Type moneyType;
        static Type MoneyType => moneyType ?? (moneyType = AccessTools.TypeByName("Hearth.Money"));
        const long PerSilver = 100_000L;

        public static object MoneyFromSilver(double silver) => Activator.CreateInstance(MoneyType, (long)Math.Round(silver * PerSilver, MidpointRounding.AwayFromZero));
        public static double SilverOf(object money) => money == null ? 0 : Convert.ToInt64(MoneyType.GetField("Micro").GetValue(money)) / (double)PerSilver;

        // ------------------------------------------------------------------ guests
        static IncidentDef arrivalDef;
        static FieldInfo registryInstance;
        static PropertyInfo registryRecords;

        /// <summary>Guest files in the H&amp;H registry (a record exists as soon as a guest is registered, also while a drop pod is still falling).</summary>
        static int GuestCount()
        {
            if (registryInstance == null)
            {
                var rt = AccessTools.TypeByName("Hearth.Guests.GuestRegistry");
                registryInstance = rt?.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
                registryRecords = rt?.GetProperty("Records", BindingFlags.Public | BindingFlags.Instance);
            }
            var reg = registryInstance?.GetValue(null);
            var list = reg != null ? registryRecords?.GetValue(reg) as IEnumerable : null;
            int n = 0; if (list != null) foreach (var _ in list) n++;
            return n;
        }

        /// <summary>
        /// Lets one H&amp;H guest group arrive through the mod's own arrival incident (so the door policy, faction choice, kind of stay
        /// and group size are the mod's). Returns the number of guests that arrived (0 = none, with <paramref name="why"/>).
        /// </summary>
        public static int TryArrival(Map map, out string why)
        {
            why = null;
            try
            {
                if (arrivalDef == null) arrivalDef = DefDatabase<IncidentDef>.GetNamedSilentFail("HH_GuestGroupArrival");
                if (arrivalDef == null) { why = "no arrival incident"; return 0; }
                var parms = new IncidentParms { target = map, forced = true, points = 100f };
                var worker = arrivalDef.Worker;
                if (!worker.CanFireNow(parms)) { why = "guests are switched off or nobody can come"; return 0; }
                int before = GuestCount();
                if (!worker.TryExecute(parms)) { why = "the door policy or the faction list said no"; return 0; }
                return Math.Max(1, GuestCount() - before);
            }
            catch (Exception e) { WarnOnce("arrival", "arrival failed: " + e.Message); why = "error, see log"; return 0; }
        }

        // ------------------------------------------------------------------ bank
        static MethodInfo receive;
        static PropertyInfo ready;

        public static bool BankReady
        {
            get
            {
                try
                {
                    if (ready == null) ready = AccessTools.TypeByName("Silverline.BankApi")?.GetProperty("Ready", BindingFlags.Public | BindingFlags.Static);
                    return ready != null && (bool)ready.GetValue(null);
                }
                catch (Exception e) { WarnOnce("bankready", "bank check failed: " + e.Message); return false; }
            }
        }

        /// <summary>Books silver from "world" straight into the Silverline colony account (no fee, no physical silver).</summary>
        public static bool DepositToBank(double silver, string memo)
        {
            try
            {
                if (!BankReady) return false;
                if (receive == null) receive = AccessTools.TypeByName("Silverline.BankApi")?.GetMethod("Receive", BindingFlags.Public | BindingFlags.Static);
                if (receive == null) { WarnOnce("receive", "BankApi.Receive not found"); return false; }
                return (bool)receive.Invoke(null, new object[] { "world", MoneyFromSilver(silver), memo, true });
            }
            catch (Exception e) { WarnOnce("deposit", "deposit failed: " + (e.InnerException ?? e).Message); return false; }
        }

        // ------------------------------------------------------------------ Harmony (only applied when Active)
        static bool patched;

        public static void ApplyPatches(Harmony harmony)
        {
            if (patched || !Active) return;
            patched = true;
            int ok = 0;
            ok += Patch(harmony, "Hearth.Casino.CasinoEngine", "Settle", nameof(CroupierPrefix));
            ok += Patch(harmony, "Hearth.Guests.DepartureReport", "Send", nameof(CriticPrefix));
            DNDMLog.Msg("Hospitality: Hearth & Harbor found, " + ok + "/2 patches applied.");
        }

        static int Patch(Harmony harmony, string type, string method, string prefix)
        {
            try
            {
                var t = AccessTools.TypeByName(type);
                var m = t != null ? AccessTools.Method(t, method) : null;
                if (m == null) { DNDMLog.Warn("Hospitality: " + type + "." + method + " not found, that Devil's item will do nothing."); return 0; }
                harmony.Patch(m, prefix: new HarmonyMethod(typeof(HHBridge), prefix));
                return 1;
            }
            catch (Exception e) { DNDMLog.Warn("Hospitality: patching " + type + "." + method + " failed: " + e.Message); return 0; }
        }

        /// <summary>CasinoEngine.Settle(comp, session, Money stake, Money payout, ...): rewrites the payout when a Devil's Croupier stands on that map.</summary>
        static void CroupierPrefix(object[] __args)
        {
            try
            {
                var map = (__args[0] as ThingComp)?.parent?.Map;
                if (map == null) return;
                var mode = HospitalityModule.CroupierModeOn(map);
                if (mode == CroupierMode.Off) return;
                if (mode == CroupierMode.HouseWins) { __args[3] = MoneyFromSilver(0); return; }
                double stake = SilverOf(__args[2]), want = stake * HospitalityModule.Instance.croupierLoseFactor;
                if (SilverOf(__args[3]) < want) __args[3] = MoneyFromSilver(want);
            }
            catch (Exception e) { WarnOnce("croupier", "croupier patch failed: " + e.Message); }
        }

        static FieldInfo meanSurplus, leaveReason;

        /// <summary>DepartureReport.Send(group, map): a Devil's Critic makes the report a five-star one.</summary>
        static void CriticPrefix(object[] __args)
        {
            try
            {
                if (!HospitalityModule.CriticStands()) return;
                var g = __args[0]; if (g == null) return;
                if (meanSurplus == null) { var gt = g.GetType(); meanSurplus = gt.GetField("MeanSurplus"); leaveReason = gt.GetField("LeaveReason"); }
                meanSurplus?.SetValue(g, 1f);                                    // "great" = five stars
                if ((leaveReason?.GetValue(g) as string) == "sentAway") leaveReason.SetValue(g, "devil"); // sent-away reports are capped at three stars otherwise
            }
            catch (Exception e) { WarnOnce("critic", "critic patch failed: " + e.Message); }
        }
    }
}
