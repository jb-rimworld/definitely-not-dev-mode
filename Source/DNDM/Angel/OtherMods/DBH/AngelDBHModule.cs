using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Angel's plumbing (Dubs Bad Hygiene). One family: Angel's Leaky Pipe Mk. I-III. While one works on a map, DBH's bladder and
    /// hygiene fall faster for every colonist there (x1.5 / x2.5 / x4 by default, strongest pipe counts). No reflection and no compile
    /// reference: DBH reads both rates from stats (<c>BladderRateMultiplier</c>, <c>HygieneRateMultiplier</c>, verified against
    /// BadHygiene.dll 1.7: <c>Need_Bladder.BladderRate</c> / <c>Need_Hygiene.HygieneRate</c>), so one <see cref="DNDMStatRules"/> rule each does it.
    /// </summary>
    public sealed class AngelDBHModule : DNDMAngelModule
    {
        public const string PackageId = "Dubwise.DubsBadHygiene";
        public static AngelDBHModule Instance;
        public AngelDBHModule() { Instance = this; }
        public override string Id => "AngelDBH";
        public override int Order => 2210;
        public override bool Available => OtherMods.Active(PackageId);

        // ---------------- settings (bound in tools/settings/parts/angeldbh.py) ----------------
        /// <summary>How much faster bladder and hygiene fall, Mk. I / II / III.</summary>
        public float[] leakFactor = { 1.5f, 2.5f, 4f };
        /// <summary>The pipe speeds up the hygiene need / the bladder need (each can be left to DBH).</summary>
        public bool leakHygiene = true, leakBladder = true;


        public override void OnDefsLoaded()
        {
            var bladder = DefDatabase<StatDef>.GetNamedSilentFail("BladderRateMultiplier");
            var hygiene = DefDatabase<StatDef>.GetNamedSilentFail("HygieneRateMultiplier");
            if (bladder == null || hygiene == null)
                OtherMods.Once("angeldbh", "Angel's Leaky Pipe: Dubs Bad Hygiene's stats BladderRateMultiplier / HygieneRateMultiplier not found" +
                                           " (a DBH update?): the pipe does nothing until the mod is fixed.");
            AngelModSources.StatRule(bladder, "AngelDBH.Leaky.Bladder", "AngelDBH", "LeakyPipe", "DNDM_AngelDBH_Label", t => AngelModSources.At(leakFactor, t), () => leakBladder);
            AngelModSources.StatRule(hygiene, "AngelDBH.Leaky.Hygiene", "AngelDBH", "LeakyPipe", "DNDM_AngelDBH_Label", t => AngelModSources.At(leakFactor, t), () => leakHygiene);
            AngelModSources.InspectText("AngelDBH", "LeakyPipe", t => "DNDM_AngelDBH_Status".Translate(DNDMText.Dec(AngelModSources.At(leakFactor, t), "0.##"),
                (leakBladder ? "DNDM_AngelDBH_Bladder".Translate().Resolve() : "") + (leakBladder && leakHygiene ? " + " : "") + (leakHygiene ? "DNDM_AngelDBH_Hygiene".Translate().Resolve() : "")).Resolve());
        }

        public override void Apply() => AngelModSources.Reset();
    }
}
