using System.Linq;
using AbilityUser;
using RimWorld;
using TorannMagic.Utils;
using UnityEngine;
using Verse;
using System.Collections.Generic;
using HarmonyLib;
using TorannMagic.TMDefs;

namespace TorannMagic
{
    public abstract class CompAbilityUserTMBase : CompAbilityUser
    {
        public int customIndex = -2;

        public TM_CustomClass customClass = null;
        private List<TM_CustomClass> advClasses;
        public List<TM_CustomClass> AdvancedClasses
        {
            get => advClasses ?? (advClasses = new List<TM_CustomClass>());
            set => advClasses = value;
        }

        protected int age = -1;

        protected int autocastTick = 0;
        protected int nextAICastAttemptTick = 0;

        public bool canDeathRetaliate = false;
        protected bool deathRetaliating = false;
        protected int ticksTillRetaliation = 600;
        public bool IsDeathRetaliating => deathRetaliating;
        public int TicksTillRetaliation => ticksTillRetaliation;

        public float arcalleumCooldown = 0f;
        public float arcaneRes = 1;
        public float coolDown = 1;
        public float xpGain = 1;

        public float weaponDamage = 1;

        // Cache values set in TM_PawnTracker
        public bool IsFaceless;
        public bool TickConditionsMet;

        //public List<TMDefs.TM_CustomClass> CombinedCustomClasses
        //{
        //    get
        //    {
        //        List<TMDefs.TM_CustomClass> combinedCustomClasses = new List<TMDefs.TM_CustomClass>();
        //        combinedCustomClasses.AddRange(AdvancedClasses);
        //        if (this.customClass != null)
        //        {
        //            combinedCustomClasses.Add(this.customClass);
        //        }
        //        return combinedCustomClasses;
        //    }
        //}

        //public List<TMAbilityDef> CombinedCustomAbilities
        //{
        //    get
        //    {
        //        List<TMAbilityDef> combinedCustomAbilities = new List<TMAbilityDef>();
        //        if (this.customClass != null)
        //        {
        //            combinedCustomAbilities.AddRange(customClass.classFighterAbilities);
        //        }
        //        if (this.AdvancedClasses != null && AdvancedClasses.Count > 0)
        //        {
        //            foreach (TMDefs.TM_CustomClass cc in this.AdvancedClasses)
        //            {
        //                combinedCustomAbilities.AddRange(cc.classFighterAbilities);
        //            }
        //        }
        //        return combinedCustomAbilities;
        //    }
        //}

        private static readonly SimpleCache<int, Material> traitCache = new SimpleCache<int, Material>(5);
        private static readonly System.Func<Pawn, Material> ResolveTraitMaterialFunc = ResolveTraitMaterial;

        private static Material ResolveTraitMaterial(Pawn pawn)
        {
            var traits = pawn?.story?.traits?.allTraits;
            if (traits == null) return null;
            for (int i = 0; i < traits.Count; i++)
            {
                var iconInfo = TraitIconMap.TryGetValue(traits[i].def);
                if (iconInfo != null) return iconInfo.IconMaterial;
            }
            return null;
        }

        protected void DrawMark(Material material, Vector3 scale, float xOffset = 0, float yOffset = 0)
        {
            Vector3 vector = Pawn.Drawer.DrawPos;
            vector.x += .45f + xOffset;
            vector.z += .45f + yOffset;
            vector.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            const float angle = 0f;

            Matrix4x4 matrix = default(Matrix4x4);
            matrix.SetTRS(vector, Quaternion.AngleAxis(angle, Vector3.up), scale);

            Graphics.DrawMesh(MeshPool.plane10, matrix, material, 0);
        }

        [StaticConstructorOnStartup]
        private static class TintedTraitMaterialCache
        {
            private static readonly Dictionary<(Material, Color32), Material> Cache = new Dictionary<(Material, Color32), Material>();

            public static Material GetTinted(Material baseMat, Color color)
            {
                if (baseMat == null) return null;
                Color32 keyColor = color;
                var key = (baseMat, keyColor);
                if (!Cache.TryGetValue(key, out Material tinted) || tinted == null)
                {
                    tinted = new Material(baseMat) { color = color };
                    Cache[key] = tinted;
                }
                return tinted;
            }
        }

        // Scan for a trait and draw mark if there is one that applies. If you know the trait, use the specific DrawMark above
        protected void DrawMark()
        {
            Material material = traitCache.GetOrCreate(Pawn.thingIDNumber, Pawn, ResolveTraitMaterialFunc, 5);

            if (material != null)
            {
                if (customClass != null)
                {
                    material = TintedTraitMaterialCache.GetTinted(material, customClass.classIconColor);
                }
                DrawMark(material, new Vector3(.28f, 1f, .28f));
            }
        }
    }
}
