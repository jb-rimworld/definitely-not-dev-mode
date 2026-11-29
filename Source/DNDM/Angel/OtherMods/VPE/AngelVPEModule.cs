using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>Angel's psycasts (Vanilla Psycasts Expanded).</summary>
    public sealed class AngelVPEModule : DNDMAngelModule
    {
        public const string PackageId = "VanillaExpanded.VPsycastsE";
        public static AngelVPEModule Instance;
        public AngelVPEModule() { Instance = this; }
        public override string Id => "AngelVPE";
        public override int Order => 2220;
        public override bool Available => OtherMods.Active(PackageId);

        // settings fields (bound in tools/settings/parts/angelvpe.py), OnDefsLoaded and Apply come with the area's families
    }
}
