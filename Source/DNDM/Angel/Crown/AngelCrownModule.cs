using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>Angel's crown (Royalty): stricter nobles, psychic static.</summary>
    public sealed class AngelCrownModule : DNDMAngelModule
    {
        public static AngelCrownModule Instance;
        public AngelCrownModule() { Instance = this; }
        public override string Id => "AngelCrown";
        public override int Order => 2110;
        public override bool Available => ModsConfig.RoyaltyActive;

        // settings fields (bound in tools/settings/parts/angelcrown.py), OnDefsLoaded and Apply come with the area's families
    }
}
