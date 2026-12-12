using System;
using HarmonyLib;
using System.Collections.Generic;
using Verse;
using System.Linq;
using System.Text;
using UnityEngine;
using RimWorld;
using AbilityUser;

namespace TorannMagic.ModOptions
{ 
    [StaticConstructorOnStartup]
    public abstract class Constants
    {
        private static bool pawnInFlight = false;

        public static bool GetPawnInFlight()
        {
            return pawnInFlight;
        }

        public static bool SetPawnInFlight(bool inFlight)
        {
            pawnInFlight = inFlight;
            return true;
        }

        static List<IntVec3> growthCells = new List<IntVec3>();

        public static List<IntVec3> GetGrowthCells()
        {
            return growthCells;
        }

        public static List<IntVec3> SetGrowthCells(List<IntVec3> cells)
        {
            growthCells.AddRange(cells);
            return growthCells;
        }

        public static void RemoveGrowthCell(IntVec3 cell)
        {
            growthCells.Remove(cell);
        }

        private static int lastGrowthMoteTick;

        public static void SetLastGrowthMoteTick(int value)
        {
            lastGrowthMoteTick = value;
        }

        public static int GetLastGrowthMoteTick()
        {
            return lastGrowthMoteTick;
        }

        private static int technoWeaponCount;

        public static void SetTechnoWeaponCount(int value)
        {
            technoWeaponCount = value;
        }

        public static int GetTechnoWeaponCount()
        {
            return technoWeaponCount;
        }

        private static bool bypassPrediction = false;

        public static bool GetBypassPrediction()
        {
            return bypassPrediction;
        }

        public static bool SetBypassPrediction(bool value)
        {
            bypassPrediction = value;
            return bypassPrediction;
        }

        private static ApparelPolicy undeadApparelPolicy;

        public static ApparelPolicy GetUndeadApparelPolicy()
        {
            return undeadApparelPolicy;
        }

        public static void SetUndeadApparelPolicy()
        {
            var database = Current.Game?.outfitDatabase;
            if (database == null) return;
            ApparelPolicy defaultPolicy = database.DefaultOutfit();
            string undeadLabel = LanguageDatabase.activeLanguage != null ? "TM_UndeadVerbatum".Translate().ToString() : "Undead";

            ApparelPolicy existingPolicy = null;
            foreach (ApparelPolicy ap in database.AllOutfits)
            {
                if (ap == null || ap == defaultPolicy) continue;
                if (ap.id == 67 || string.Equals(ap.label, undeadLabel, StringComparison.Ordinal))
                {
                    existingPolicy = ap;
                    break;
                }
            }
            if (existingPolicy != null)
            {
                if (defaultPolicy != null && ReferenceEquals(existingPolicy.filter, defaultPolicy.filter))
                {
                    var cloned = new ThingFilter();
                    cloned.CopyAllowancesFrom(defaultPolicy.filter);
                    existingPolicy.filter = cloned;
                }
                undeadApparelPolicy = existingPolicy;
            }
            else
            {
                undeadApparelPolicy = database.MakeNewOutfit();
                bool idTaken = false;
                foreach (ApparelPolicy ap in database.AllOutfits)
                {
                    if (ap != null && ap != undeadApparelPolicy && ap.id == 67)
                    {
                        idTaken = true;
                        break;
                    }
                }
                if (!idTaken)
                {
                    undeadApparelPolicy.id = 67;
                }
                undeadApparelPolicy.label = undeadLabel;
                if (undeadApparelPolicy.filter == null || (defaultPolicy != null && ReferenceEquals(undeadApparelPolicy.filter, defaultPolicy.filter)))
                {
                    undeadApparelPolicy.filter = new ThingFilter();
                }
                if (defaultPolicy?.filter != null)
                {
                    undeadApparelPolicy.filter.CopyAllowancesFrom(defaultPolicy.filter);
                }
                var deadmanFilter = DefDatabase<SpecialThingFilterDef>.GetNamedSilentFail("AllowDeadmansApparel");
                if (deadmanFilter != null)
                {
                    undeadApparelPolicy.filter.SetAllow(deadmanFilter, true);
                }
            }
        }

        private static readonly List<Pawn> overdrivePawns = new List<Pawn>();
        private static System.WeakReference<Game> overdriveGame = null;

        private static List<Pawn> CurrentOverdriveList()
        {
            Game current = Current.Game;
            if (current != null)
            {
                if (overdriveGame != null && overdriveGame.TryGetTarget(out Game prev))
                {
                    if (!ReferenceEquals(prev, current))
                    {
                        overdrivePawns.Clear();
                        overdriveGame = new System.WeakReference<Game>(current);
                    }
                }
                else
                {
                    if (overdriveGame != null) overdrivePawns.Clear();
                    overdriveGame = new System.WeakReference<Game>(current);
                }
            }
            return overdrivePawns;
        }

        public static bool ClearOverdrivePawns()
        {
            List<Pawn> list = CurrentOverdriveList();
            list.Clear();
            return list.Count == 0;
        }

        public static List<Pawn> SetOverdrivePawnList(List<Pawn> value)
        {
            List<Pawn> list = CurrentOverdriveList();
            if (value != null)
            {
                for (int i = 0; i < value.Count; i++)
                {
                    list.AddDistinct<Pawn>(value[i]);
                }
            }
            return list;
        }

        public static List<Pawn> GetOverdrivePawnList()
        {
            return CurrentOverdriveList();
        }

        private static int pistolSpecCount;

        public static void SetPistolSpecCount(int value)
        {
            pistolSpecCount = value;
            if (pistolSpecCount >= 20)
            {
                pistolSpecCount = 0;
            }
        }

        public static int GetPistolSpecCount()
        {
            return pistolSpecCount;
        }

        private static int rifleSpecCount;

        public static void SetRifleSpecCount(int value)
        {
            rifleSpecCount = value;
            if (rifleSpecCount >= 20)
            {
                rifleSpecCount = 0;
            }
        }

        public static int GetRifleSpecCount()
        {
            return rifleSpecCount;
        }

        private static int shotgunSpecCount;

        public static void SetShotgunSpecCount(int value)
        {
            shotgunSpecCount = value;
            if(shotgunSpecCount >= 20)
            {
                shotgunSpecCount = 0;
            }
        }

        public static int GetShotgunSpecCount()
        {
            return shotgunSpecCount;
        }

        //private static List<Texture> cloaks;
        //public static List<Texture> GetCloaks()
        //private static HashSet<Material> cloaks;
        //public static HashSet<Material> GetCloaks()
        //private static Material[] cloaks;
        //public static Material[] GetCloaks()
        //private static HashSet<Texture> cloaks;
        //public static HashSet<Texture> GetCloaks()
        private static Texture[] cloaks;
        public static Texture[] GetCloaks()
        {
            return cloaks;
        }

        //public static List<Texture> cloaksNorth;
        //public static List<Texture> GetCloaksNorth()
        //private static Material[] cloaksNorth;
        //public static Material[] GetCloaksNorth()
        //private static HashSet<Material> cloaksNorth;
        //public static HashSet<Material> GetCloaksNorth()
        private static Texture[] cloaksNorth;
        public static Texture[] GetCloaksNorth()
        {
            return cloaksNorth;
        }

        public static void InitializeCloaks()
        {
            //cloaksNorth = new HashSet<Material> {
            cloaksNorth = new Texture[] {
                MaterialPool.MatFrom("Equipment/opencloak_Female_north").mainTexture,
                MaterialPool.MatFrom("Equipment/opencloak_Hulk_north").mainTexture,
                MaterialPool.MatFrom("Equipment/opencloak_Male_north").mainTexture,
                MaterialPool.MatFrom("Equipment/opencloak_Thin_north").mainTexture,
                MaterialPool.MatFrom("Equipment/opencloak_Fat_north").mainTexture,
                MaterialPool.MatFrom("Equipment/demonlordcloakc_Female_north").mainTexture,
                MaterialPool.MatFrom("Equipment/demonlordcloakc_Hulk_north").mainTexture,
                MaterialPool.MatFrom("Equipment/demonlordcloakc_Male_north").mainTexture,
                MaterialPool.MatFrom("Equipment/demonlordcloakc_Thin_north").mainTexture,
                MaterialPool.MatFrom("Equipment/demonlordcloakc_Fat_north").mainTexture,
                MaterialPool.MatFrom("Equipment/mop_Female_north").mainTexture,
                MaterialPool.MatFrom("Equipment/mop_Hulk_north").mainTexture,
                MaterialPool.MatFrom("Equipment/mop_Male_north").mainTexture,
                MaterialPool.MatFrom("Equipment/mop_Thin_north").mainTexture,
                MaterialPool.MatFrom("Equipment/mop_Fat_north").mainTexture
            };
            //cloaks = new HashSet<Material>
            //cloaks = new[] 
            cloaks = new Texture[] 
            {
                ///
                //MaterialPool.MatFrom("Equipment/opencloak_Female_east").mainTexture,
                MaterialPool.MatFrom("Equipment/opencloak_Female_south").mainTexture,
                //MaterialPool.MatFrom("Equipment/opencloak_Fat_east").mainTexture,
                MaterialPool.MatFrom("Equipment/opencloak_Fat_south").mainTexture,
                //MaterialPool.MatFrom("Equipment/opencloak_Hulk_east").mainTexture,
                MaterialPool.MatFrom("Equipment/opencloak_Hulk_south").mainTexture,
                //MaterialPool.MatFrom("Equipment/opencloak_Thin_east").mainTexture,
                MaterialPool.MatFrom("Equipment/opencloak_Thin_south").mainTexture,
                //MaterialPool.MatFrom("Equipment/opencloak_Male_east").mainTexture,
                MaterialPool.MatFrom("Equipment/opencloak_Male_south").mainTexture,
                //MaterialPool.MatFrom("Equipment/demonlordcloakc_Female_east").mainTexture,
                MaterialPool.MatFrom("Equipment/demonlordcloakc_Female_south").mainTexture,
                //MaterialPool.MatFrom("Equipment/demonlordcloakc_Fat_east").mainTexture,
                MaterialPool.MatFrom("Equipment/demonlordcloakc_Fat_south").mainTexture,
                //MaterialPool.MatFrom("Equipment/demonlordcloakc_Hulk_east").mainTexture,
                MaterialPool.MatFrom("Equipment/demonlordcloakc_Hulk_south").mainTexture,
                //MaterialPool.MatFrom("Equipment/demonlordcloakc_Thin_east").mainTexture,
                MaterialPool.MatFrom("Equipment/demonlordcloakc_Thin_south").mainTexture,
                //MaterialPool.MatFrom("Equipment/demonlordcloakc_Male_east").mainTexture,
                MaterialPool.MatFrom("Equipment/demonlordcloakc_Male_south").mainTexture,
                //MaterialPool.MatFrom("Equipment/mop_Female_east").mainTexture,
                MaterialPool.MatFrom("Equipment/mop_Female_south").mainTexture,
                //MaterialPool.MatFrom("Equipment/mop_Fat_east").mainTexture,
                MaterialPool.MatFrom("Equipment/mop_Fat_south").mainTexture,
                //MaterialPool.MatFrom("Equipment/mop_Hulk_east").mainTexture,
                MaterialPool.MatFrom("Equipment/mop_Hulk_south").mainTexture,
                //MaterialPool.MatFrom("Equipment/mop_Thin_east").mainTexture,
                MaterialPool.MatFrom("Equipment/mop_Thin_south").mainTexture,
                //MaterialPool.MatFrom("Equipment/mop_Male_east").mainTexture,
                MaterialPool.MatFrom("Equipment/mop_Male_south").mainTexture
                ///
                //MaterialPool.MatFrom("Equipment/opencloak_Female_east"),
                //MaterialPool.MatFrom("Equipment/opencloak_Female_south"),
                //MaterialPool.MatFrom("Equipment/opencloak_Fat_east"),
                //MaterialPool.MatFrom("Equipment/opencloak_Fat_south"),
                //MaterialPool.MatFrom("Equipment/opencloak_Hulk_east"),
                //MaterialPool.MatFrom("Equipment/opencloak_Hulk_south"),
                //MaterialPool.MatFrom("Equipment/opencloak_Thin_east"),
                //MaterialPool.MatFrom("Equipment/opencloak_Thin_south"),
                //MaterialPool.MatFrom("Equipment/opencloak_Male_east"),
                //MaterialPool.MatFrom("Equipment/opencloak_Male_south"),
                //MaterialPool.MatFrom("Equipment/demonlordcloakc_Female_east"),
                //MaterialPool.MatFrom("Equipment/demonlordcloakc_Female_south"),
                //MaterialPool.MatFrom("Equipment/demonlordcloakc_Fat_east"),
                //MaterialPool.MatFrom("Equipment/demonlordcloakc_Fat_south"),
                //MaterialPool.MatFrom("Equipment/demonlordcloakc_Hulk_east"),
                //MaterialPool.MatFrom("Equipment/demonlordcloakc_Hulk_south"),
                //MaterialPool.MatFrom("Equipment/demonlordcloakc_Thin_east"),
                //MaterialPool.MatFrom("Equipment/demonlordcloakc_Thin_south"),
                //MaterialPool.MatFrom("Equipment/demonlordcloakc_Male_east"),
                //MaterialPool.MatFrom("Equipment/demonlordcloakc_Male_south"),
                //MaterialPool.MatFrom("Equipment/mop_Female_east"),
                //MaterialPool.MatFrom("Equipment/mop_Female_south"),
                //MaterialPool.MatFrom("Equipment/mop_Fat_east"),
                //MaterialPool.MatFrom("Equipment/mop_Fat_south"),
                //MaterialPool.MatFrom("Equipment/mop_Hulk_east"),
                //MaterialPool.MatFrom("Equipment/mop_Hulk_south"),
                //MaterialPool.MatFrom("Equipment/mop_Thin_east"),
                //MaterialPool.MatFrom("Equipment/mop_Thin_south"),
                //MaterialPool.MatFrom("Equipment/mop_Male_east"),
                //MaterialPool.MatFrom("Equipment/mop_Male_south")
            };
            ///
            //Constants.cloaks = new List<Texture>();
            //Constants.cloaks.Clear();
            //Constants.cloaksNorth = new List<Texture>();
            //Constants.cloaksNorth.Clear();
            //Constants.cloaksNorth.Add(MaterialPool.MatFrom("Equipment/opencloak_Female_north").mainTexture);
            //Constants.cloaksNorth.Add(MaterialPool.MatFrom("Equipment/opencloak_Hulk_north").mainTexture);
            //Constants.cloaksNorth.Add(MaterialPool.MatFrom("Equipment/opencloak_Male_north").mainTexture);
            //Constants.cloaksNorth.Add(MaterialPool.MatFrom("Equipment/opencloak_Thin_north").mainTexture);
            //Constants.cloaksNorth.Add(MaterialPool.MatFrom("Equipment/opencloak_Fat_north").mainTexture);
            //Constants.cloaks.Add(MaterialPool.MatFrom("Equipment/opencloak_Female_east").mainTexture);
            //Constants.cloaks.Add(MaterialPool.MatFrom("Equipment/opencloak_Female_south").mainTexture);
            //Constants.cloaks.Add(MaterialPool.MatFrom("Equipment/opencloak_Fat_east").mainTexture);
            //Constants.cloaks.Add(MaterialPool.MatFrom("Equipment/opencloak_Fat_south").mainTexture);
            //Constants.cloaks.Add(MaterialPool.MatFrom("Equipment/opencloak_Hulk_east").mainTexture);
            //Constants.cloaks.Add(MaterialPool.MatFrom("Equipment/opencloak_Hulk_south").mainTexture);
            //Constants.cloaks.Add(MaterialPool.MatFrom("Equipment/opencloak_Thin_east").mainTexture);
            //Constants.cloaks.Add(MaterialPool.MatFrom("Equipment/opencloak_Thin_south").mainTexture);
            //Constants.cloaks.Add(MaterialPool.MatFrom("Equipment/opencloak_Male_east").mainTexture);
            //Constants.cloaks.Add(MaterialPool.MatFrom("Equipment/opencloak_Male_south").mainTexture);
            //Constants.cloaksNorth.Add(MaterialPool.MatFrom("Equipment/demonlordcloakc_Female_north").mainTexture);
            //Constants.cloaksNorth.Add(MaterialPool.MatFrom("Equipment/demonlordcloakc_Hulk_north").mainTexture);
            //Constants.cloaksNorth.Add(MaterialPool.MatFrom("Equipment/demonlordcloakc_Male_north").mainTexture);
            //Constants.cloaksNorth.Add(MaterialPool.MatFrom("Equipment/demonlordcloakc_Thin_north").mainTexture);
            //Constants.cloaksNorth.Add(MaterialPool.MatFrom("Equipment/demonlordcloakc_Fat_north").mainTexture);
            //Constants.cloaks.Add(MaterialPool.MatFrom("Equipment/demonlordcloakc_Female_east").mainTexture);
            //Constants.cloaks.Add(MaterialPool.MatFrom("Equipment/demonlordcloakc_Female_south").mainTexture);
            //Constants.cloaks.Add(MaterialPool.MatFrom("Equipment/demonlordcloakc_Fat_east").mainTexture);
            //Constants.cloaks.Add(MaterialPool.MatFrom("Equipment/demonlordcloakc_Fat_south").mainTexture);
            //Constants.cloaks.Add(MaterialPool.MatFrom("Equipment/demonlordcloakc_Hulk_east").mainTexture);
            //Constants.cloaks.Add(MaterialPool.MatFrom("Equipment/demonlordcloakc_Hulk_south").mainTexture);
            //Constants.cloaks.Add(MaterialPool.MatFrom("Equipment/demonlordcloakc_Thin_east").mainTexture);
            //Constants.cloaks.Add(MaterialPool.MatFrom("Equipment/demonlordcloakc_Thin_south").mainTexture);
            //Constants.cloaks.Add(MaterialPool.MatFrom("Equipment/demonlordcloakc_Male_east").mainTexture);
            //Constants.cloaks.Add(MaterialPool.MatFrom("Equipment/demonlordcloakc_Male_south").mainTexture);
            //cloaks.AddRangeToArray(cloaksNorth); main graphic only  checks for "south" version of each body type, harmony patch looks at pawn rotation instead of drawn graphic texture now
        }

        public static Dictionary<string,IEnumerable<Gizmo>> reducedGizmoList;
        public static IEnumerable<Gizmo> GetReducedDraftGizmos(string hash, IEnumerable<Gizmo> list)
        {            
            if(reducedGizmoList == null)
            {
                reducedGizmoList = new Dictionary<string, IEnumerable<Gizmo>>();
            }
            if (hash == "clear")
            {
                reducedGizmoList.Clear();
                return null;
            }
            if (!reducedGizmoList.ContainsKey(hash))
            {
                List<Gizmo> glist = list.ToList();
                for (int i = 0; i < glist.Count; i++)
                {
                    if (glist[i].GetType() == typeof(Command_PawnAbility))
                    {
                        glist.Remove(glist[i]);
                        i--;
                    }
                }
                reducedGizmoList.Add(hash, glist);
            }
            if(reducedGizmoList != null)
            {
                return reducedGizmoList[hash];
            }
            else
            {
                return null;
            }
        }

        private static Pawn iconPawn = null;
        private static Dictionary<PawnAbility, int> iconOffset = new Dictionary<PawnAbility, int>();
        public static int GetGizmoCount(Pawn p, PawnAbility pa)
        {
            if(iconPawn != p)
            {
                iconPawn = p;
                iconOffset.Clear();
                iconAnchorY = 0;
                iconAnchorX = 0;
            }

            if (iconOffset.ContainsKey(pa))
            {
                return iconOffset[pa];
            }
            else
            {
                int count = iconOffset.Count;
                iconOffset.Add(pa, count);
                return count;
            }            
        }

        private static float iconAnchorX = 0f;
        private static float iconAnchorY = 0f;
        public static void IconAnchor(Rect r)
        {
            if(iconAnchorX == 0)
            {
                iconAnchorX = r.x;
            }
            else if (iconAnchorX > r.x)
            {
                iconAnchorX = r.x;                
            }
            if(iconAnchorY == 0)
            {
                iconAnchorY = r.y;
            }
            else if(iconAnchorY > r.y)
            {
                iconAnchorY = r.y;
            }
        }

        public static Vector2 GetIconVector()
        {
            return new Vector2(iconAnchorX + Settings.Instance.iconPosition.x, iconAnchorY + Settings.Instance.iconPosition.y);
        }
    }
}
