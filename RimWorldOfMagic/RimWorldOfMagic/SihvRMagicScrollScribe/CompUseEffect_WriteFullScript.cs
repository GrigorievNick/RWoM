using RimWorld;
using Verse;

namespace TorannMagic.SihvRMagicScrollScribe
{
    public class CompUseEffect_WriteFullScript : CompUseEffect
    {
        public static bool UsesBetaAdeptScribingGate(Pawn pawn)
            => ClassProgression.ClassProgressionFeature.Enabled
                && ClassProgression.ClassIdentity.StoredComponent(pawn)?.DebugKeepClassic != true;

        private static ThingDef DirectBetaAdeptTomeFor(Pawn subject)
        {
            if (subject == null || subject.Dead || !ClassProgression.ClassIdentity.TryGetState(subject, out var state)
                || (state.Vocation & ClassProgression.Vocation.Mage) == 0)
                return null;

            foreach (var path in state.Disciplines)
            {
                if (path == null || path.Stage < ClassProgression.InitiationStage.Adept)
                    continue;

                if (ClassProgression.CustomClassProgression.IsCustomProfileId(path.ClassId))
                {
                    var cls = ClassProgression.CustomClassProgression.FindClassByProfileId(path.ClassId);
                    if (cls == null || !cls.isMage) continue;
                    var customScript = cls.fullScript ?? cls.tornScript;
                    if (customScript != null) return customScript;
                    continue;
                }

                if (path.Domain != ClassProgression.DisciplineDomain.Magic)
                    continue;

                if (path.ClassId == "rwom.shadow")
                {
                    var shadowBook = TorannMagicDefOf.BookOfShadow ?? DefDatabase<ThingDef>.GetNamedSilentFail("BookOfShadow");
                    if (shadowBook != null) return shadowBook;
                    continue;
                }

                var profile = ClassProgression.ClassIdentity.Profile(path.ClassId);
                if (profile?.adeptBook != null)
                    return profile.adeptBook;
            }

            return null;
        }

        public static ThingDef BetaAdeptTomeFor(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.Downed
                || (pawn.IsSlave && ModOptions.Settings.Instance?.SlavesCanScribe != true))
                return null;

            return DirectBetaAdeptTomeFor(pawn)
                ?? (TorannMagic.SpiritHostActivities.Soul(pawn) is Pawn soul && !TorannMagic.ManaAllergy.HasManaAllergy(soul)
                    ? DirectBetaAdeptTomeFor(soul)
                    : null);
        }

        private static string SafeTr(string key, params NamedArgument[] args)
            => LanguageDatabase.activeLanguage != null
                ? (args != null && args.Length > 0 ? key.Translate(args).ToString() : key.Translate().ToString())
                : key;

        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            if (!UsesBetaAdeptScribingGate(p))
                return base.CanBeUsedBy(p);

            if (p == null || p.Dead || p.Downed)
                return false;

            if (p.IsSlave && ModOptions.Settings.Instance?.SlavesCanScribe != true)
                return (AcceptanceReport)SafeTr("TM_SlaveScribeFail", parent?.def?.label ?? string.Empty);

            return BetaAdeptTomeFor(p) != null
                ? base.CanBeUsedBy(p)
                : (AcceptanceReport)SafeTr("TM_AdeptScribingRequiresAdept");
        }

        public override void DoEffect(Pawn user)
        {
            ThingDef tempPod = null;
            IntVec3 currentPos = parent.PositionHeld;
            Map map = parent.Map;

            if (UsesBetaAdeptScribingGate(user))
            {
                if (parent?.def == null)
                    return;

                if (user != null && user.IsSlave && ModOptions.Settings.Instance?.SlavesCanScribe != true)
                {
                    Messages.Message("TM_SlaveScribeFail".Translate(parent.def.label), MessageTypeDefOf.RejectInput);
                    return;
                }

                tempPod = BetaAdeptTomeFor(user);
                if (tempPod == null)
                {
                    Messages.Message("TM_AdeptScribingRequiresAdept".Translate(), MessageTypeDefOf.RejectInput);
                    return;
                }

                if (parent.Destroyed || map == null)
                    return;

                this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                SihvSpawnThings.SpawnThingDefOfCountAt(tempPod, 1, new TargetInfo(currentPos, map));
                return;
            }

            CompAbilityUserMagic comp = user.GetCompAbilityUserMagic();

            if (parent.def != null && comp != null)
            {
                if (user.IsSlave && !ModOptions.Settings.Instance.SlavesCanScribe)
                {                    
                    Messages.Message("TM_SlaveScribeFail".Translate(
                        parent.def.label
                    ), MessageTypeDefOf.RejectInput);
                    tempPod = null;
                }
                else
                {
                    if (ClassProgression.ClassIdentity.HasShadowWritingDiscipline(user, ClassProgression.DisciplineDomain.Magic))
                    {
                        tempPod = TorannMagicDefOf.BookOfShadow;
                        this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (comp.customClass != null && comp.customClass.fullScript != null)
                    {
                        tempPod = comp.customClass.fullScript;
                        this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (TryResolveBetaCustomFullScript(user, out ThingDef betaCustomFull))
                    {
                        tempPod = betaCustomFull;
                        this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (parent.def != null && ClassProgression.ClassIdentity.IsFireMage(user))
                    {
                        tempPod = ThingDef.Named("BookOfInnerFire");
                        this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (parent.def != null && ClassProgression.ClassIdentity.IsIceMage(user))
                    {
                        tempPod = ThingDef.Named("BookOfHeartOfFrost");
                        this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (parent.def != null && ClassProgression.ClassIdentity.IsLightningMage(user))
                    {
                        tempPod = ThingDef.Named("BookOfStormBorn");
                        this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (parent.def != null && ClassProgression.ClassIdentity.IsArcanist(user))
                    {
                        tempPod = ThingDef.Named("BookOfArcanist");
                        this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (parent.def != null && ClassProgression.ClassIdentity.IsPaladin(user))
                    {
                        tempPod = ThingDef.Named("BookOfValiant");
                        this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (parent.def != null && ClassProgression.ClassIdentity.IsSummoner(user))
                    {
                        tempPod = ThingDef.Named("BookOfSummoner");
                        this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (parent.def != null && ClassProgression.ClassIdentity.IsDruid(user))
                    {
                        tempPod = ThingDef.Named("BookOfDruid");
                        this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (parent.def != null && (ClassProgression.ClassIdentity.IsBaseNecromancer(user) || ClassProgression.ClassIdentity.IsLich(user)))
                    {
                        tempPod = ThingDef.Named("BookOfNecromancer");
                        this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (parent.def != null && ClassProgression.ClassIdentity.IsPriest(user))
                    {
                        tempPod = ThingDef.Named("BookOfPriest");
                        this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (parent.def != null && ClassProgression.ClassIdentity.IsBard(user))
                    {
                        tempPod = ThingDef.Named("BookOfBard");
                        this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (parent.def != null && (TorannMagic.ClassProgression.ClassIdentity.IsSuccubus(user) || TorannMagic.ClassProgression.ClassIdentity.IsWarlock(user)))
                    {
                        tempPod = ThingDef.Named("BookOfDemons");
                        this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (parent.def != null && (ClassProgression.ClassIdentity.IsGeomancer(user)))
                    {
                        tempPod = TorannMagicDefOf.BookOfEarth;
                        this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (parent.def != null && ((user.story.traits.HasTrait(TorannMagicDefOf.Technomancer) || ClassProgression.ClassIdentity.IsTechnomancer(user))))
                    {
                        tempPod = TorannMagicDefOf.BookOfMagitech;
                        this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (parent.def != null && (ClassProgression.ClassIdentity.IsBloodMage(user)))
                    {
                        tempPod = TorannMagicDefOf.BookOfHemomancy;
                        this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (parent.def != null && (ClassProgression.ClassIdentity.IsEnchanter(user)))
                    {
                        tempPod = TorannMagicDefOf.BookOfEnchanter;
                        this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (parent.def != null && (ClassProgression.ClassIdentity.IsChronomancer(user)))
                    {
                        tempPod = TorannMagicDefOf.BookOfChronomancer;
                        this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (parent.def != null && (ClassProgression.ClassIdentity.IsChaosMage(user)))
                    {
                        tempPod = TorannMagicDefOf.BookOfChaos;
                        this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (parent.def != null && (ClassProgression.ClassIdentity.IsBrightmage(user)))
                    {
                        tempPod = TorannMagicDefOf.BookOfTheSun;
                        this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (parent.def != null && (ClassProgression.ClassIdentity.IsShaman(user)))
                    {
                        tempPod = TorannMagicDefOf.BookOfShamanism;
                        this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (parent.def != null && (ClassProgression.ClassIdentity.IsGolemancer(user)))
                    {
                        tempPod = DefDatabase<ThingDef>.GetNamedSilentFail("BookOfGolemancy");
                        if (tempPod != null) this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (parent.def != null && (ClassProgression.ClassIdentity.IsEmpath(user)))
                    {
                        tempPod = DefDatabase<ThingDef>.GetNamedSilentFail("BookOfEmpathy");
                        if (tempPod != null) this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (parent.def != null && ClassProgression.ClassIdentity.TryGetState(user, out var weatherState) && weatherState.Find(ClassProgression.WeatherMageProgression.Id) != null)
                    {
                        tempPod = DefDatabase<ThingDef>.GetNamedSilentFail("BookOfWeather");
                        if (tempPod != null) this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else if (parent.def != null && (user.story.traits.HasTrait(TorannMagicDefOf.TM_Gifted) || user.story.traits.HasTrait(TorannMagicDefOf.TM_Wanderer) || TM_Calc.IsMagicUser(user)))
                    {
                        tempPod = TM_Data.MageBookList().RandomElement();
                        this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    }
                    else
                    {
                        Messages.Message("NotGiftedPawn".Translate(
                                user.LabelShort
                            ), MessageTypeDefOf.RejectInput);
                    }
                }
            }
            if (tempPod != null)
            {                
                SihvSpawnThings.SpawnThingDefOfCountAt(tempPod, 1, new TargetInfo(currentPos, map));
            }

        }

        private static bool TryResolveBetaCustomFullScript(Pawn user, out ThingDef script)
        {
            script = null;
            if (!ClassProgression.ClassIdentity.TryGetState(user, out var state)) return false;
            foreach (var d in state.Disciplines)
            {
                if (d == null || !ClassProgression.CustomClassProgression.IsCustomProfileId(d.ClassId)) continue;
                var cls = ClassProgression.CustomClassProgression.FindClassByProfileId(d.ClassId);
                if (cls == null || !cls.isMage) continue;
                script = cls.fullScript ?? cls.tornScript;
                if (script != null) return true;
            }
            return false;
        }
    }
}
