using System.Collections.Generic;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>
    /// The one place that says whether a feature area is on. An area id is a module id ("Walls", "Extras", a future
    /// "GeneLab") or a module id plus a sub area ("Extras/InstantDoor", "Walls/Free"). Backed by the existing settings:
    /// <see cref="DNDMModule.enabled"/> plus the module's own <see cref="DNDMModule.SubAreaOn"/>.
    /// A module that is not available (its DLC or mod is missing) is off.
    /// Adding an area = a new <see cref="DNDMModule"/> subclass (Id, Available) + defs whose DNDMDefExtension.category is that Id.
    /// </summary>
    public static class DNDMAreas
    {
        static readonly Dictionary<string, DNDMModule> byId = new Dictionary<string, DNDMModule>();

        static DNDMModule Module(string id)
        {
            if (id == null) return null;
            if (byId.Count != DNDMRegistry.Modules.Count)
            {
                byId.Clear();
                foreach (var m in DNDMRegistry.Modules) byId[m.Id] = m;
            }
            byId.TryGetValue(id, out var mod);
            return mod;
        }

        /// <summary>True when the area (and, for "Module/Sub", its module) is switched on and available.</summary>
        public static bool On(string areaId)
        {
            if (string.IsNullOrEmpty(areaId)) return true;
            int slash = areaId.IndexOf('/');
            string id = slash < 0 ? areaId : areaId.Substring(0, slash);
            DNDMModule m = Module(id);
            if (m == null || !m.enabled || !m.Available) return false;
            if (slash < 0) return true;
            return m.SubAreaOn(areaId.Substring(slash + 1));
        }

        /// <summary>Area id of a DNDM def ("Extras/InstantDoor"), null for foreign defs.</summary>
        public static string AreaOf(Def d)
        {
            var ext = d?.GetModExtension<DNDMDefExtension>();
            if (ext?.category == null) return null;
            string sub = Module(ext.category)?.SubAreaOf(d);
            return sub == null ? ext.category : ext.category + "/" + sub;
        }

        /// <summary>Visibility and placement check for one def: foreign defs are always on.</summary>
        public static bool DefOn(Def d)
        {
            string a = AreaOf(d);
            return a == null || On(a);
        }
    }

    /// <summary>
    /// Added at startup to every DNDM buildable (see <see cref="DNDMArchitect.Prepare"/>). Hides the build designator of a
    /// switched-off area and refuses new blueprints for it. Things that already stand are untouched, and reinstalling a
    /// minified one stays allowed (<c>thing != null</c>).
    /// </summary>
    public class PlaceWorker_DNDMGate : PlaceWorker
    {
        public override bool IsBuildDesignatorVisible(BuildableDef def) => DNDMAreas.DefOn(def);

        public override AcceptanceReport AllowsPlacing(BuildableDef checkingDef, IntVec3 loc, Rot4 rot, Map map, Thing thingToIgnore = null, Thing thing = null)
        {
            if (thing != null || DNDMAreas.DefOn(checkingDef)) return true;
            return new AcceptanceReport("DNDM_AreaOff".Translate());
        }
    }
}
