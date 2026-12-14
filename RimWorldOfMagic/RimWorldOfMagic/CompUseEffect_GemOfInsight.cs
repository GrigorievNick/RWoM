using RimWorld;
using Verse;
using System.Collections.Generic;
using System.Linq;

namespace TorannMagic
{
    public class CompUseEffect_GemOfInsight : CompUseEffect
    {
        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            string dn = parent?.def?.defName;
            if (dn == "GemstoneOfInsight_Magic" || dn == "GemstoneOfInsight_Might")
            {
                bool magicGem = dn == "GemstoneOfInsight_Magic";
                if (!ClassProgression.MulticlassSystem.CanUseGemOfInsight(p, magicGem, out string reason))
                    return !string.IsNullOrEmpty(reason) ? (AcceptanceReport)reason : (AcceptanceReport)false;
            }
            return base.CanBeUsedBy(p);
        }

        public override void DoEffect(Pawn user)
        {
            string dn = parent?.def?.defName;
            if (dn == "GemstoneOfInsight_Magic" || dn == "GemstoneOfInsight_Might")
            {
                bool magicGem = dn == "GemstoneOfInsight_Magic";
                if (!ClassProgression.MulticlassSystem.CanUseGemOfInsight(user, magicGem, out string reason))
                {
                    ClassProgression.MulticlassSystem.SafeNotify(
                        !string.IsNullOrEmpty(reason)
                            ? reason
                            : (LanguageDatabase.activeLanguage != null && "TM_CannotUseGemOfInsight".CanTranslate()
                                ? "TM_CannotUseGemOfInsight".Translate(user?.LabelShort ?? "").ToString()
                                : "Cannot use Gemstone of Insight."),
                        user, MessageTypeDefOf.RejectInput);
                    return;
                }

                bool wasAlreadyClassed = ClassProgression.MulticlassSystem.CountOwnedClasses(user) > 0;
                TraitDef grantedTrait = magicGem ? TorannMagicDefOf.TM_Gifted : TorannMagicDefOf.PhysicalProdigy;
                user.story.traits.GainTrait(new Trait(grantedTrait, 0, false));
                this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);

                if (wasAlreadyClassed && LanguageDatabase.activeLanguage != null && "TM_Multiclass_GemAwakenedHint".CanTranslate())
                {
                    ClassProgression.MulticlassSystem.SafeNotify(
                        "TM_Multiclass_GemAwakenedHint".Translate(user.LabelShort, grantedTrait.degreeDatas[0].label).ToString(),
                        user, MessageTypeDefOf.PositiveEvent);
                }
                return;
            }

            Log.Message("TM_ItemUseFailed".Translate("Unrecognized Gemstone of Insight"));
        }

        private void RemoveTrait(int index, List<Trait> traits)
        {
            traits.Remove(traits[index]);            
        }
    }
}
