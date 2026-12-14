using UnityEngine;
using Verse;

namespace TorannMagic
{
    [StaticConstructorOnStartup]
    public static class TexButton
    {
        public static Texture2D TMTex_SkillPointDim = ContentFinder<Texture2D>.Get("UI/SkillPointDim", true);
        public static Texture2D TMTex_SkillPointUsed = ContentFinder<Texture2D>.Get("UI/SkillPointUsed", true);

        public static Texture2D TMTex_RayOfHope = TMAbilityIconTheme.GetUiTexture("UI/rayofhope", true);
        public static Texture2D TMTex_Tendril = TMAbilityIconTheme.GetUiTexture("UI/tendril", true);
        public static Texture2D TMTex_Firebolt = ContentFinder<Texture2D>.Get("Spells/firebolt", true);
        public static Texture2D TMTex_Fireball = ContentFinder<Texture2D>.Get("Spells/fireball4", true);
        public static Texture2D TMTex_MeteorShower = ContentFinder<Texture2D>.Get("Spells/meteor1", true);
        public static Texture2D TMTex_Soothe = TMAbilityIconTheme.GetUiTexture("UI/soothe", true);
        public static Texture2D TMTex_FrostRay = ContentFinder<Texture2D>.Get("Spells/FrostRay", true);
        public static Texture2D TMTex_IceBolt = ContentFinder<Texture2D>.Get("Spells/Icebolt", true);
        public static Texture2D TMTex_Snowball = ContentFinder<Texture2D>.Get("Spells/Snowball", true);
        public static Texture2D TMTex_AMP = TMAbilityIconTheme.GetUiTexture("UI/amp", true);
        public static Texture2D TMTex_LightningBolt = TMAbilityIconTheme.GetUiTexture("UI/lightningbolt2", true);
        public static Texture2D TMTex_LightningCloud = TMAbilityIconTheme.GetUiTexture("UI/stormcloud", true);
        public static Texture2D TMTex_LightingStorm = TMAbilityIconTheme.GetUiTexture("UI/lightningstorm", true);
        public static Texture2D TMTex_Shadow = TMAbilityIconTheme.GetUiTexture("UI/shadow", true);
        public static Texture2D TMTex_Blink = TMAbilityIconTheme.GetUiTexture("UI/blink", true);
        public static Texture2D TMTex_Summon = TMAbilityIconTheme.GetUiTexture("UI/summon", true);
        public static Texture2D TMTex_MagicMissile = ContentFinder<Texture2D>.Get("Spells/MagicMissile", true);
        public static Texture2D TMTex_Teleport = TMAbilityIconTheme.GetUiTexture("UI/teleport", true);
        public static Texture2D TMT_Tex_Heal = TMAbilityIconTheme.GetUiTexture("UI/Heal", true);
        public static Texture2D TMT_Tex_Shield = TMAbilityIconTheme.GetUiTexture("UI/Shield", true);
        public static Texture2D TMTex_ValiantCharge = TMAbilityIconTheme.GetUiTexture("UI/valiantcharge", true);
        public static Texture2D TMTex_Overwhelm = TMAbilityIconTheme.GetUiTexture("UI/overwhelm", true);
        public static Texture2D TMTex_Sprint = TMAbilityIconTheme.GetUiTexture("UI/sprint", true);
        public static Texture2D TMTex_Fortitude = TMAbilityIconTheme.GetUiTexture("UI/fortitude", true);
        public static Texture2D TMTex_Grapple = TMAbilityIconTheme.GetUiTexture("UI/grapplinghook", true);
        public static Texture2D TMTex_Cleave = TMAbilityIconTheme.GetUiTexture("UI/cleave", true);
        public static Texture2D TMTex_Whirlwind = TMAbilityIconTheme.GetUiTexture("UI/whirlwind", true);

        internal static void RefreshTheme()
        {
            TMTex_RayOfHope = TMAbilityIconTheme.GetUiTexture("UI/rayofhope", false) ?? TMTex_RayOfHope;
            TMTex_Tendril = TMAbilityIconTheme.GetUiTexture("UI/tendril", false) ?? TMTex_Tendril;
            TMTex_Soothe = TMAbilityIconTheme.GetUiTexture("UI/soothe", false) ?? TMTex_Soothe;
            TMTex_AMP = TMAbilityIconTheme.GetUiTexture("UI/amp", false) ?? TMTex_AMP;
            TMTex_LightningBolt = TMAbilityIconTheme.GetUiTexture("UI/lightningbolt2", false) ?? TMTex_LightningBolt;
            TMTex_LightningCloud = TMAbilityIconTheme.GetUiTexture("UI/stormcloud", false) ?? TMTex_LightningCloud;
            TMTex_LightingStorm = TMAbilityIconTheme.GetUiTexture("UI/lightningstorm", false) ?? TMTex_LightingStorm;
            TMTex_Shadow = TMAbilityIconTheme.GetUiTexture("UI/shadow", false) ?? TMTex_Shadow;
            TMTex_Blink = TMAbilityIconTheme.GetUiTexture("UI/blink", false) ?? TMTex_Blink;
            TMTex_Summon = TMAbilityIconTheme.GetUiTexture("UI/summon", false) ?? TMTex_Summon;
            TMTex_Teleport = TMAbilityIconTheme.GetUiTexture("UI/teleport", false) ?? TMTex_Teleport;
            TMT_Tex_Heal = TMAbilityIconTheme.GetUiTexture("UI/Heal", false) ?? TMT_Tex_Heal;
            TMT_Tex_Shield = TMAbilityIconTheme.GetUiTexture("UI/Shield", false) ?? TMT_Tex_Shield;
            TMTex_ValiantCharge = TMAbilityIconTheme.GetUiTexture("UI/valiantcharge", false) ?? TMTex_ValiantCharge;
            TMTex_Overwhelm = TMAbilityIconTheme.GetUiTexture("UI/overwhelm", false) ?? TMTex_Overwhelm;
            TMTex_Sprint = TMAbilityIconTheme.GetUiTexture("UI/sprint", false) ?? TMTex_Sprint;
            TMTex_Fortitude = TMAbilityIconTheme.GetUiTexture("UI/fortitude", false) ?? TMTex_Fortitude;
            TMTex_Grapple = TMAbilityIconTheme.GetUiTexture("UI/grapplinghook", false) ?? TMTex_Grapple;
            TMTex_Cleave = TMAbilityIconTheme.GetUiTexture("UI/cleave", false) ?? TMTex_Cleave;
            TMTex_Whirlwind = TMAbilityIconTheme.GetUiTexture("UI/whirlwind", false) ?? TMTex_Whirlwind;
        }
    }
}
