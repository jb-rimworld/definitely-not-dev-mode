using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>Angel's home: floors, turrets and gadgets that work against your colony.</summary>
    public sealed class AngelHomeModule : DNDMAngelModule
    {
        public static AngelHomeModule Instance;
        public AngelHomeModule() { Instance = this; }
        public override string Id => "AngelHome";
        public override int Order => 2050;

        // settings fields (bound in tools/settings/parts/angelhome.py), OnDefsLoaded and Apply come with the area's families
    }
}
