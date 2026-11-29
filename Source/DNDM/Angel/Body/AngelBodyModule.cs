using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>Angel's body: colonists who are fragile, clumsy and sickly.</summary>
    public sealed class AngelBodyModule : DNDMAngelModule
    {
        public static AngelBodyModule Instance;
        public AngelBodyModule() { Instance = this; }
        public override string Id => "AngelBody";
        public override int Order => 2040;

        // settings fields (bound in tools/settings/parts/angelbody.py), OnDefsLoaded and Apply come with the area's families
    }
}
