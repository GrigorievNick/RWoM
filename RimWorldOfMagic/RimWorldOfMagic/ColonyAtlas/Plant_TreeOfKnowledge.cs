using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.ColonyAtlas
{
    // Multi-stage visual progression for Tree of Knowledge:
    //   0.00..0.08 : vanilla sowing graphic
    //   0.08..0.28 : Sprout (freshly planted seedling)
    //   0.28..0.55 : Bush (low leafy arcane shrub)
    //   0.55..0.85 : Immature (slender young tree)
    //   0.85..1.00 : Mature A/B (full ancient Tree of Knowledge)
    //   Leafless   : Leafless winter tree
    [StaticConstructorOnStartup]
    public sealed class Plant_TreeOfKnowledge : Plant
    {
        private static readonly Graphic sproutGraphic;
        private static readonly Graphic bushGraphic;

        static Plant_TreeOfKnowledge()
        {
            sproutGraphic = GraphicDatabase.Get<Graphic_Single>(
                "Things/Plant/TreeOfKnowledge_Sprout",
                ShaderDatabase.CutoutPlant,
                Vector2.one,
                Color.white);
            bushGraphic = GraphicDatabase.Get<Graphic_Single>(
                "Things/Plant/TreeOfKnowledge_Bush",
                ShaderDatabase.CutoutPlant,
                Vector2.one,
                Color.white);
        }

        public override Graphic Graphic
        {
            get
            {
                if (LifeStage == PlantLifeStage.Sowing)
                    return base.Graphic;

                if (LeaflessNow)
                    return base.Graphic;

                if (Growth < 0.28f)
                {
                    if (sproutGraphic != null && sproutGraphic != BaseContent.BadGraphic)
                        return sproutGraphic;
                    return base.Graphic;
                }

                if (Growth < 0.55f)
                {
                    if (bushGraphic != null && bushGraphic != BaseContent.BadGraphic)
                        return bushGraphic;
                    return base.Graphic;
                }

                // 0.55..0.85 uses immatureGraphicPath; >= 0.85 uses Mature A/B via base.Graphic
                if (Growth < 0.85f && def?.plant?.immatureGraphic != null)
                    return def.plant.immatureGraphic;

                return def?.graphic ?? base.Graphic;
            }
        }
    }
}
