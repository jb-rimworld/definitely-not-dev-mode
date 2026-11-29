using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>Angel's mind: colonists who are sadder, slower to learn, sleepless, hungry, quarrelsome.</summary>
    public sealed class AngelMindModule : DNDMAngelModule
    {
        public static AngelMindModule Instance;
        public AngelMindModule() { Instance = this; }
        public override string Id => "AngelMind";
        public override int Order => 2030;

        // settings fields (bound in tools/settings/parts/angelmind.py), OnDefsLoaded and Apply come with the area's families
    }
}
