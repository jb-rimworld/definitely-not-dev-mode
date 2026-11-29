using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>Angel's decay: rust, blight, sparks and animals that forget their training.</summary>
    public sealed class AngelDecayModule : DNDMAngelModule
    {
        public static AngelDecayModule Instance;
        public AngelDecayModule() { Instance = this; }
        public override string Id => "AngelDecay";
        public override int Order => 2060;

        // settings fields (bound in tools/settings/parts/angeldecay.py), OnDefsLoaded and Apply come with the area's families
    }
}
