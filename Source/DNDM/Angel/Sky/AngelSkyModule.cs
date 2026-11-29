using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>Angel's sky: map conditions and weather that never end, map temperature, lightning.</summary>
    public sealed class AngelSkyModule : DNDMAngelModule
    {
        public static AngelSkyModule Instance;
        public AngelSkyModule() { Instance = this; }
        public override string Id => "AngelSky";
        public override int Order => 2020;

        // settings fields (bound in tools/settings/parts/angelsky.py), OnDefsLoaded and Apply come with the area's families
    }
}
