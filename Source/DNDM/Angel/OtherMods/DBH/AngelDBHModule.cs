using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>Angel's plumbing (Dubs Bad Hygiene).</summary>
    public sealed class AngelDBHModule : DNDMAngelModule
    {
        public const string PackageId = "Dubwise.DubsBadHygiene";
        public static AngelDBHModule Instance;
        public AngelDBHModule() { Instance = this; }
        public override string Id => "AngelDBH";
        public override int Order => 2210;
        public override bool Available => OtherMods.Active(PackageId);

        // settings fields (bound in tools/settings/parts/angeldbh.py), OnDefsLoaded and Apply come with the area's families
    }
}
