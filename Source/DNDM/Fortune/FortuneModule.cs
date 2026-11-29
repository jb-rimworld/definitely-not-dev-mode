using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>Devil's luck on demand: good events, good skies, smaller raids.</summary>
    public sealed class FortuneModule : DNDMModule
    {
        public static FortuneModule Instance;
        public FortuneModule() { Instance = this; }
        public override string Id => "Fortune";
        public override int Order => 940;

        // settings fields (bound in tools/settings/parts/fortune.py), OnDefsLoaded and Apply come with the area's families
    }
}
