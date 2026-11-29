using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>Angel's gravship (Odyssey): slower engines, thirstier fuel.</summary>
    public sealed class AngelGravshipModule : DNDMAngelModule
    {
        public static AngelGravshipModule Instance;
        public AngelGravshipModule() { Instance = this; }
        public override string Id => "AngelGravship";
        public override int Order => 2150;
        public override bool Available => ModsConfig.OdysseyActive;

        // settings fields (bound in tools/settings/parts/angelgravship.py), OnDefsLoaded and Apply come with the area's families
    }
}
