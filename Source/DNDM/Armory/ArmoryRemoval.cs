using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using Verse;

namespace DNDM
{
    /// <summary>
    /// Removal step of the Armory, after the generic one (DNDMSave.RemoveArea takes the gear itself: on the ground, in shelves and
    /// containers, carried, equipped and worn, and the bills). Weapons and apparel leave more traces than buildings: every save keeps
    /// them by def name in thing filters (outfit policies, stockpiles, shelves, bill ingredient filters), in wounds (the weapon that
    /// caused them), in the battle log and in tales. Without DNDM each of those is a red "Could not load reference to ThingDef named
    /// DNDM_Armory_...". This step takes the Armory's defs out of all of them.
    /// </summary>
    internal static class ArmoryRemoval
    {
        static readonly Dictionary<Type, FieldInfo[]> defFields = new Dictionary<Type, FieldInfo[]>();

        static bool Ours(Def d) => d is ThingDef td && ArmoryModule.Instance != null
                                   && (ArmoryModule.Instance.ItemDefs.Contains(td) || td.GetModExtension<DNDMDefExtension>()?.category == "Armory");

        public static void Run(List<string> report)
        {
            if (Current.Game == null || ArmoryModule.Instance == null) return;
            int n = 0;
            try { n += Jobs(); } catch (Exception e) { report?.Add("Armory: jobs: " + e.Message); }
            try { n += Filters(); } catch (Exception e) { report?.Add("Armory: filters: " + e.Message); }
            try { n += Wounds(); } catch (Exception e) { report?.Add("Armory: wounds: " + e.Message); }
            try { n += BattleLog(); } catch (Exception e) { report?.Add("Armory: battle log: " + e.Message); }
            try { n += Tales(); } catch (Exception e) { report?.Add("Armory: tales: " + e.Message); }
            report?.Add("DNDM_Armory_Removal".Translate(n).Resolve());
        }

        /// <summary>Pawns busy with an Armory bill or the Armory's work giver stop (a saved job names its work giver and bill).</summary>
        static int Jobs()
        {
            int n = 0;
            var m = ArmoryModule.Instance;
            foreach (var map in Find.Maps)
                foreach (var p in map.mapPawns.AllPawnsSpawned.ToList())
                {
                    var j = p.CurJob;
                    if (j == null || p.jobs == null) continue;
                    bool ours = (j.workGiverDef != null && j.workGiverDef.defName.StartsWith("DNDM_Armory"))
                                || (j.bill?.recipe != null && m.IsRecipe(j.bill.recipe))
                                || (j.RecipeDef != null && m.IsRecipe(j.RecipeDef));
                    if (!ours) continue;
                    p.jobs.StopAll();
                    n++;
                }
            return n;
        }

        /// <summary>Every thing filter a save keeps that can name an item: outfits, storage (zones, buildings, groups), bills.</summary>
        static int Filters()
        {
            var filters = new HashSet<ThingFilter>();
            foreach (var p in Current.Game.outfitDatabase?.AllOutfits ?? new List<ApparelPolicy>()) if (p?.filter != null) filters.Add(p.filter);
            foreach (var map in Find.Maps)
            {
                foreach (var z in map.zoneManager.AllZones) if (z is IStoreSettingsParent sp && sp.GetStoreSettings()?.filter != null) filters.Add(sp.GetStoreSettings().filter);
                foreach (var g in map.storageGroups?.StorageGroupsForReading ?? new List<StorageGroup>()) if (g.GetStoreSettings()?.filter != null) filters.Add(g.GetStoreSettings().filter);
                foreach (var t in map.listerThings.AllThings)
                {
                    if (t is IStoreSettingsParent sp && sp.GetStoreSettings()?.filter != null) filters.Add(sp.GetStoreSettings().filter);
                    if (t is ThingWithComps tw)
                        foreach (var c in tw.AllComps) if (c is IStoreSettingsParent cp && cp.GetStoreSettings()?.filter != null) filters.Add(cp.GetStoreSettings().filter);
                    if (t is IBillGiver bg && bg.BillStack != null)
                        foreach (var b in bg.BillStack.Bills) if (b?.ingredientFilter != null) filters.Add(b.ingredientFilter);
                }
                foreach (var p in map.mapPawns.AllPawns)
                    if (p.BillStack != null) foreach (var b in p.BillStack.Bills) if (b?.ingredientFilter != null) filters.Add(b.ingredientFilter);
            }
            // the gear, and the benches too: stockpile filters list every minifiable building (BuildingsProduction)
            var defs = DefDatabase<ThingDef>.AllDefsListForReading.Where(Ours).ToList();
            int n = 0;
            foreach (var f in filters)
                foreach (var d in defs)
                    if (f.Allows(d)) { f.SetAllow(d, false); n++; }
            return n;
        }

        static IEnumerable<Pawn> Pawns()
        {
            var seen = new HashSet<Pawn>();
            foreach (var map in Find.Maps)
            {
                foreach (var p in map.mapPawns.AllPawns) if (p != null && seen.Add(p)) yield return p;
                var held = new List<Thing>();
                ThingOwnerUtility.GetAllThingsRecursively(map, held, true);
                foreach (var t in held.Concat(map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse)))
                {
                    var p = t as Pawn ?? (t as Corpse)?.InnerPawn;
                    if (p != null && seen.Add(p)) yield return p;
                }
            }
            foreach (var c in Find.WorldObjects.Caravans) foreach (var p in c.PawnsListForReading) if (p != null && seen.Add(p)) yield return p;
            foreach (var p in Find.WorldPawns.AllPawnsAliveOrDead) if (p != null && seen.Add(p)) yield return p;
        }

        /// <summary>Wounds remember the weapon that caused them (Hediff.sourceDef): forget it, the wound stays.</summary>
        static int Wounds()
        {
            int n = 0;
            foreach (var p in Pawns())
            {
                var hs = p.health?.hediffSet?.hediffs;
                if (hs == null) continue;
                foreach (var h in hs) if (h?.sourceDef != null && Ours(h.sourceDef)) { h.sourceDef = null; n++; }
            }
            return n;
        }

        static FieldInfo[] DefFieldsOf(Type t)
        {
            if (defFields.TryGetValue(t, out var fs)) return fs;
            var list = new List<FieldInfo>();
            for (var x = t; x != null && x != typeof(object); x = x.BaseType)
                foreach (var f in x.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (typeof(Def).IsAssignableFrom(f.FieldType)) list.Add(f);
            return defFields[t] = list.ToArray();
        }

        static bool NamesOurs(object o)
        {
            if (o == null) return false;
            foreach (var f in DefFieldsOf(o.GetType())) if (f.GetValue(o) is Def d && Ours(d)) return true;
            return false;
        }

        /// <summary>Battle log entries that name a Devil's weapon or projectile (weaponDef, projectileDef, ownerDef ...) are dropped.</summary>
        static int BattleLog()
        {
            int n = 0;
            var log = Find.BattleLog;
            if (log == null) return 0;
            foreach (var battle in log.Battles)
                n += battle.Entries.RemoveAll(NamesOurs);
            return n;
        }

        /// <summary>Tales: a pawn's remembered weapon/apparel is forgotten; a tale about the gear itself is dropped.</summary>
        static int Tales()
        {
            int n = 0;
            var tales = Find.TaleManager?.AllTalesListForReading;
            if (tales == null) return 0;
            for (int i = tales.Count - 1; i >= 0; i--)
            {
                var tale = tales[i];
                if (tale == null) continue;
                bool drop = false;
                for (var x = tale.GetType(); x != null && x != typeof(object); x = x.BaseType)
                    foreach (var f in x.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        var v = f.GetValue(tale);
                        if (v is TaleData_Pawn pd)
                        {
                            if (pd.primaryEquipment != null && Ours(pd.primaryEquipment)) { pd.primaryEquipment = null; n++; }
                            if (pd.notableApparel != null && Ours(pd.notableApparel)) { pd.notableApparel = null; n++; }
                        }
                        else if (v is TaleData_Thing td && td.thingDef != null && Ours(td.thingDef)) drop = true;
                        else if (v is TaleData_Def dd && dd.def != null && Ours(dd.def)) drop = true;
                    }
                if (drop) { tales.RemoveAt(i); n++; }
            }
            return n;
        }
    }
}
