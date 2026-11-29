using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>World rules: global input and output factors, no building needed (both ways: easier or harder).</summary>
    public sealed class WorldRulesModule : DNDMModule
    {
        public static WorldRulesModule Instance;
        public WorldRulesModule() { Instance = this; }
        public override string Id => "WorldRules";
        public override int Order => 915;
        public override bool HasBuildables => false;

        // settings fields (bound in tools/settings/parts/worldrules.py), OnDefsLoaded and Apply come with the area's families
    }
}
