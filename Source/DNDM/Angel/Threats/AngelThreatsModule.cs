using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>Angel's threats: bigger raids, raids that bring company, threats on request.</summary>
    public sealed class AngelThreatsModule : DNDMAngelModule
    {
        public static AngelThreatsModule Instance;
        public AngelThreatsModule() { Instance = this; }
        public override string Id => "AngelThreats";
        public override int Order => 2010;

        // settings fields (bound in tools/settings/parts/angelthreats.py), OnDefsLoaded and Apply come with the area's families
    }
}
