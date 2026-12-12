using System.Reflection;
using RimWorld;
using TorannMagic;
using TorannMagic.TMDefs;
using TorannMagic.ClassProgression;
using Verse;
using static RWoM.RegressionTests.GrimoireProgressionTests;

namespace RWoM.RegressionTests;

// Live report (card 118): a Brightmage reading the Heal scroll kept the
// knowledge entry (rwom.tm_heal learned=True) across saves, but the ability
// vanished from the bar on reload — the custom-class restore gate
// (TM_ClassState.IsMagicPowerAuthorized) only accepted standalone owners and
// the pawn's own class lists, so a scroll spell legitimately learned from
// ANOTHER class's power list (Paladin's Heal, Arcanist's Blink, Heart of
// Frost's Rainmaker) was not re-granted while "already knows" blocked
// re-learning. The fix authorizes a power when its knowledge entry is
// learned: legitimate ownership comes from the knowledge store, unlearned
// off-class powers stay unauthorized.
internal static class KnowledgeRestoreTests
{
    private static readonly BindingFlags Flags =
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    public static IEnumerable<TestCase> Cases()
    {
        yield return new("KnowledgeRestore.LearnedEntryAuthorizesOffClassPower", LearnedEntryAuthorizesOffClassPower);
        yield return new("KnowledgeRestore.UnlearnedEntryStaysUnauthorized", UnlearnedEntryStaysUnauthorized);
        yield return new("KnowledgeRestore.NoKnowledgeCompStaysUnauthorized", NoKnowledgeCompStaysUnauthorized);
        yield return new("KnowledgeRestore.PaidLegacySharedScrollSurvivesMissingKnowledge", PaidLegacySharedScrollSurvivesMissingKnowledge);
        yield return new("KnowledgeRestore.UnlearnedSharedScrollIsNotRecovered", UnlearnedSharedScrollIsNotRecovered);
        yield return new("KnowledgeRestore.CustomScrollCommitsKnowledgeOnlyAfterPayment", CustomScrollCommitsKnowledgeOnlyAfterPayment);
    }

    private static (Pawn pawn, CompAbilityUserMagic magic, MagicPower healPower) CustomMage(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);
        var (pawn, magic, _) = PawnWithComps(true, false);
        pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.TM_Brightmage));
        var customClass = new TM_CustomClass
        {
            classTrait = TorannMagicDefOf.TM_Brightmage,
            classMageAbilities = new List<TMAbilityDef>(),
            learnableSpells = new List<Verse.ThingDef>()
        };
        Set(magic, "customClass", customClass);
        return (pawn, magic, MagicDataHealOwner(magic));
    }

    private static MagicPower MagicDataHealOwner(CompAbilityUserMagic magic)
    {
        // Heal's canonical owner lives in the Paladin family list.
        var power = magic.MagicData.MagicPowersP.FirstOrDefault(p => p.abilityDef == TorannMagicDefOf.TM_Heal);
        if (power == null) throw new System.InvalidOperationException("Heal power owner missing from MagicData");
        return power;
    }

    private static AbilityKnowledgeComp AttachKnowledge(Pawn pawn)
    {
        var comp = new AbilityKnowledgeComp { parent = pawn };
        pawn.AllComps.Add(comp);
        Set(comp, "legacyImported", true);
        Set(comp, "pendingReconcile", false);
        return comp;
    }

    private static bool Authorized(CompAbilityUserMagic magic, MagicPower power)
    {
        var state = typeof(TM_ClassState).GetMethod("IsMagicPowerAuthorized", Flags)!;
        return (bool)state.Invoke(null, new object?[] { magic, power })!;
    }

    private static void PaidLegacySharedScrollSurvivesMissingKnowledge(RuntimeFixture f)
    {
        var (pawn,magic,heal)=CustomMage(f);
        AttachKnowledge(pawn);
        foreach(var def in new[]{TorannMagicDefOf.TM_Heal,TorannMagicDefOf.TM_Blink,TorannMagicDefOf.TM_Rainmaker})
        {
            var oldItem=def.learnItem;
            var item=(ThingDef)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            item.defName=def==TorannMagicDefOf.TM_Rainmaker?"SpellOf_Rain":def==TorannMagicDefOf.TM_Heal?"SpellOf_Heal":"SpellOf_Blink";
            def.learnItem=item;
            var owner = def == TorannMagicDefOf.TM_Heal ? heal : magic.MagicData.AllMagicPowers.Single(p => p.TMabilityDefs.Contains(def));
            owner.learned=true;
            try { Check.Equal(true,Authorized(magic,owner),"paid canonical shared scroll survives missing dual-write: "+def.defName); }
            finally { def.learnItem=oldItem; }
        }
    }

    private static void UnlearnedSharedScrollIsNotRecovered(RuntimeFixture f)
    {
        var (pawn,magic,heal)=CustomMage(f);AttachKnowledge(pawn);heal.learned=false;
        Check.Equal(false,Authorized(magic,heal),"missing receipt must not grant a shared spell");
        var unrelated=magic.MagicData.MagicPowersP.First(p=>!p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Heal));unrelated.learned=true;
        Check.Equal(false,Authorized(magic,unrelated),"a former class power is not a shared-scroll receipt");
    }

    private static void CustomScrollCommitsKnowledgeOnlyAfterPayment(RuntimeFixture f)
    {
        var (pawn,magic,owner)=CustomMage(f);var knowledge=AttachKnowledge(pawn);
        var oldGame=Current.Game;var ability=TorannMagicDefOf.TM_Heal;var oldItem=ability.learnItem;var oldInit=ability.shouldInitialize;var oldClass=ability.abilityClass;
        try
        {
            Current.Game=(Game)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Game));
            Set(Current.Game,"maps",new List<Map>());Set(Current.Game,"tickManager",new TickManager());Set(Current.Game,"uniqueIDsManager",new UniqueIDsManager());
            var item=(ThingDef)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            item.defName="SpellOf_Heal";item.destroyable=true;item.category=ThingCategory.Item;item.stackLimit=25;item.thingClass=typeof(SharedClassScrollTests.ObservedScroll);item.comps=[];
            ability.learnItem=item;ability.shouldInitialize=false;ability.abilityClass=typeof(AbilityUser.PawnAbility);owner.learned=false;
            var scroll=new SharedClassScrollTests.ObservedScroll{def=item,stackCount=1};
            var effect=new CompUseEffect_LearnSpell{parent=scroll};
            var method=typeof(CompUseEffect_LearnSpell).GetMethod("CompleteCustomScroll",Flags)!;
            bool Complete()=>(bool)method.Invoke(effect,[pawn,magic,owner,ability])!;
            scroll.beforeDestroy=()=>throw new InvalidOperationException("custom-payment-before");
            bool failed=false;
            try { Complete(); } catch(TargetInvocationException ex) when(ex.InnerException?.Message=="custom-payment-before") { failed=true; }
            Check.Equal(true,failed,"failed physical payment reaches caller");
            Check.Equal(false,owner.learned,"failed payment cannot grant legacy ownership");
            Check.Equal(null,knowledge.Find(SpellIds.Of(ability)),"failed payment cannot create authoritative knowledge");
            Check.Equal(false,scroll.Destroyed,"failed payment retains scroll");
            int calls=0;
            scroll.beforeDestroy=()=>{
                calls++;Check.Equal(false,owner.learned,"receipt is not committed before destruction");
                Complete();Check.Equal(false,owner.learned,"reentrant completion cannot grant early");
            };
            scroll.afterDestroy=()=>throw new InvalidOperationException("custom-payment-after");
            Complete();
            Check.Equal(1,calls,"reentrant callback cannot consume twice");
            Check.Equal(true,scroll.Destroyed,"payment is committed");
            Check.Equal(true,owner.learned,"legacy receipt survives post-destruction callback exception");
            Check.Equal(true,knowledge.Find(SpellIds.Of(ability))?.learned==true,"knowledge receipt follows actual payment");
            Check.Equal(false,Complete(),"already learned completion cannot charge again");
        }
        finally { Current.Game=oldGame;ability.learnItem=oldItem;ability.shouldInitialize=oldInit;ability.abilityClass=oldClass; }
    }

    // The reporter's save state: knowledge holds rwom.tm_heal learned=True;
    // the Heal power sits in another class's family list on a custom mage.
    private static void LearnedEntryAuthorizesOffClassPower(RuntimeFixture f)
    {
        var (pawn, magic, healPower) = CustomMage(f);
        var knowledge = AttachKnowledge(pawn);
        var entry = knowledge.GetOrCreate(SpellIds.Of(TorannMagicDefOf.TM_Heal), 0);
        entry.learned = true;

        Check.Equal(true, Authorized(magic, healPower),
            "a learned knowledge entry authorizes the off-class scroll power");
    }

    // An entry that was written unlearned must not grant the ability.
    private static void UnlearnedEntryStaysUnauthorized(RuntimeFixture f)
    {
        var (pawn, magic, healPower) = CustomMage(f);
        var knowledge = AttachKnowledge(pawn);
        var entry = knowledge.GetOrCreate(SpellIds.Of(TorannMagicDefOf.TM_Heal), 0);
        entry.learned = false;

        Check.Equal(false, Authorized(magic, healPower),
            "an unlearned knowledge entry keeps the off-class power unauthorized");
    }

    // Old saves without the knowledge comp must behave exactly as before the
    // fix: the gate stays closed.
    private static void NoKnowledgeCompStaysUnauthorized(RuntimeFixture f)
    {
        var (pawn, magic, healPower) = CustomMage(f);
        AttachKnowledge(pawn);
        pawn.AllComps.Remove(pawn.AllComps.OfType<AbilityKnowledgeComp>().Single());

        Check.Equal(false, Authorized(magic, healPower),
            "without a knowledge comp the off-class power stays unauthorized");
    }
}
