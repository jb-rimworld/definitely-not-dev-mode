using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>Angel's genes (Biotech): bad genes, smog, weak mechanitors.</summary>
    public sealed class AngelGenesModule : DNDMAngelModule
    {
        public static AngelGenesModule Instance;
        public AngelGenesModule() { Instance = this; }
        public override string Id => "AngelGenes";
        public override int Order => 2130;
        public override bool Available => ModsConfig.BiotechActive;

        // settings fields (bound in tools/settings/parts/angelgenes.py), OnDefsLoaded and Apply come with the area's families
    }
}
