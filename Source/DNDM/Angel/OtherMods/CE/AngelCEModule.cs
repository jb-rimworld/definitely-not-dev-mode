using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>Angel's quartermaster (Combat Extended).</summary>
    public sealed class AngelCEModule : DNDMAngelModule
    {
        public const string PackageId = "CETeam.CombatExtended";
        public static AngelCEModule Instance;
        public AngelCEModule() { Instance = this; }
        public override string Id => "AngelCE";
        public override int Order => 2230;
        public override bool Available => OtherMods.Active(PackageId);

        // settings fields (bound in tools/settings/parts/angelce.py), OnDefsLoaded and Apply come with the area's families
    }
}
