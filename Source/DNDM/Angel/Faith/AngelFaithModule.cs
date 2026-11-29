using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>Angel's faith (Ideology): doubt, schisms, poor rituals.</summary>
    public sealed class AngelFaithModule : DNDMAngelModule
    {
        public static AngelFaithModule Instance;
        public AngelFaithModule() { Instance = this; }
        public override string Id => "AngelFaith";
        public override int Order => 2120;
        public override bool Available => ModsConfig.IdeologyActive;

        // settings fields (bound in tools/settings/parts/angelfaith.py), OnDefsLoaded and Apply come with the area's families
    }
}
