using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>Angel's unknown (Anomaly): more horrors, weaker containment.</summary>
    public sealed class AngelUnknownModule : DNDMAngelModule
    {
        public static AngelUnknownModule Instance;
        public AngelUnknownModule() { Instance = this; }
        public override string Id => "AngelUnknown";
        public override int Order => 2140;
        public override bool Available => ModsConfig.AnomalyActive;

        // settings fields (bound in tools/settings/parts/angelunknown.py), OnDefsLoaded and Apply come with the area's families
    }
}
