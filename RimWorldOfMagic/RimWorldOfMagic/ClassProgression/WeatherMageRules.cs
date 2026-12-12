using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace TorannMagic.ClassProgression
{
    public sealed class WeatherMageCompatibility : DefModExtension
    {
        public bool canDisperse;
        public bool canShortenFallout;
    }

    internal static class WeatherMageRules
    {
        private const int MinimumFalloutTicks = 15000;
        private static readonly HashSet<string> Dispersible = new HashSet<string>(StringComparer.Ordinal)
        {
            "Fog", "Rain", "DryThunderstorm", "RainyThunderstorm", "FoggyRain", "SnowHard", "SnowGentle"
        };

        private static readonly HashSet<string> HazardousDispersible = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Weather_Toxic", "ToxRain", "ToxicRain", "AcidRain", "RG_AcidRain", "VEE_AcidRain"
        };

        internal static bool CanDisperse(WeatherDef weather, bool forced)
            => !forced && weather != null && weather.defName != "Clear" && weather.defName != "Underground"
                && (Dispersible.Contains(weather.defName) || weather.GetModExtension<WeatherMageCompatibility>()?.canDisperse == true);

        internal static bool CanDisperseAtRank(WeatherDef weather, bool forced, int powerRank)
        {
            if (CanDisperse(weather, forced)) return true;
            if (forced || powerRank < 2 || weather == null || weather.defName == "Clear" || weather.defName == "Underground")
                return false;
            return HazardousDispersible.Contains(weather.defName)
                || ((weather.isBad || weather.rainRate > 0f || weather.snowRate > 0f) && weather != TorannMagicDefOf.TM_HailstormWD);
        }

        internal static bool IsRainmakerAllowedWeather(WeatherDef weather, bool hasForcedWeather)
        {
            if (hasForcedWeather || weather == null || weather.defName == "Underground" || weather == TorannMagicDefOf.TM_HailstormWD)
                return false;
            return weather.defName == "Clear"
                || Dispersible.Contains(weather.defName)
                || weather.GetModExtension<WeatherMageCompatibility>()?.canDisperse == true;
        }

        internal static bool IsMapInVacuum(Map map)
            => map?.info != null && Find.WorldGrid != null && map.Biome?.inVacuum == true;

        internal static bool CanRainmakerAlter(Map map, out string blockedLabel)
        {
            blockedLabel = null;
            var weather = map?.weatherManager?.curWeather;
            if (weather == null || map.generatorDef?.isUnderground == true || weather.defName == "Underground" || IsMapInVacuum(map))
            {
                blockedLabel = weather?.label ?? weather?.defName ?? "Underground";
                return false;
            }
            WeatherDef forced = map.weatherDecider?.ForcedWeather;
            bool externalForced = forced != null || (map.GameConditionManager != null && WeatherMageEffects.HasExternalWeather(map, false));
            if (!IsRainmakerAllowedWeather(weather, externalForced))
            {
                blockedLabel = (forced ?? weather).label ?? (forced ?? weather).defName;
                return false;
            }
            return true;
        }

        internal static int FalloutRemainingAfter(int remaining)
            => Math.Min(remaining, Math.Max(MinimumFalloutTicks, remaining / 2));

        internal static int ConditionRemainingAfter(int remaining, int powerRank)
        {
            if (remaining <= 0) return 0;
            if (powerRank <= 0) return FalloutRemainingAfter(remaining);
            if (powerRank == 1) return Math.Min(remaining, Math.Max(10000, (int)Math.Round(remaining * 0.40)));
            if (powerRank == 2) return Math.Min(remaining, Math.Max(5000, (int)Math.Round(remaining * 0.30)));
            return remaining <= 30000 ? 0 : Math.Min(remaining, (int)Math.Round(remaining * 0.20));
        }

        internal static bool TryDisperse(Map map, int powerRank = 0)
        {
            var weather = map?.weatherManager;
            if (weather == null || !CanDisperseAtRank(weather.curWeather, map.weatherDecider?.ForcedWeather != null, powerRank))
                return false;
            weather.TransitionTo(WeatherDefOf.Clear);
            return true;
        }

        private static bool IsOwnBeneficialWeatherCondition(GameCondition current)
        {
            if (current == null || current.def == null) return true;
            if (current is GameCondition_WeatherFertility
                || current is GameCondition_WeatherFront
                || current is GameCondition_WeatherArcaneAurora
                || current is GameCondition_WeatherSanctuary)
                return true;
            string dn = current.def.defName;
            return dn == "Aurora" || dn == "TM_DivineBlessing" || dn == "ManaSurge";
        }

        internal static bool MatchesAtmosphericSpectrum(GameConditionDef def, int versatilityRank, bool sovereign = false)
        {
            if (def == null) return false;
            if (def == GameConditionDefOf.ToxicFallout || def.GetModExtension<WeatherMageCompatibility>()?.canShortenFallout == true)
                return true;
            string dn = def.defName ?? string.Empty;
            if (versatilityRank >= 1 || sovereign)
            {
                if (dn == "ColdSnap" || dn == "HeatWave") return true;
            }
            if (versatilityRank >= 2 || sovereign)
            {
                if (dn == "VolcanicWinter" || dn == "Flashstorm" || dn == "AcidicSmog" || dn == "Weather_Toxic" || dn == "ToxicRain"
                    || (def.natural && dn != "Eclipse" && dn != "SolarFlare" && dn != "Aurora"))
                    return true;
            }
            if (versatilityRank >= 3 || sovereign)
            {
                if (def.natural && dn != "Aurora") return true;
            }
            return false;
        }

        internal static GameCondition FindDispersibleCondition(Map map, int powerRank, int versatilityRank, bool sovereign = false)
        {
            // Conditions inherited from the world manager apply to other maps as well.
            // Do not remove external condition makers or quest-owned conditions.
            var local = map?.GameConditionManager?.ActiveConditions;
            if (local == null) return null;
            int floor = powerRank <= 0 ? MinimumFalloutTicks : (powerRank == 1 ? 10000 : (powerRank == 2 ? 5000 : 0));
            return local
                .Where(current => current != null
                    && !IsOwnBeneficialWeatherCondition(current)
                    && (sovereign || !current.Permanent)
                    && current.conditionCauser == null
                    && current.quest == null
                    && MatchesAtmosphericSpectrum(current.def, versatilityRank, sovereign)
                    && (sovereign || current.TicksLeft > floor))
                .OrderByDescending(current => current.Permanent ? int.MaxValue : current.TicksLeft)
                .FirstOrDefault();
        }

        private static GameCondition LocalFallout(Map map)
            => FindDispersibleCondition(map, 0, 0, false);

        internal static bool CanShortenLocalFallout(Map map)
            => CanShortenCondition(map, 0, 0);

        internal static bool TryShortenLocalFallout(Map map)
            => TryShortenCondition(map, 0, 0);

        internal static bool CanShortenCondition(Map map, int powerRank, int versatilityRank)
            => FindDispersibleCondition(map, powerRank, versatilityRank, false) != null;

        internal static bool TryShortenCondition(Map map, int powerRank, int versatilityRank)
        {
            var condition = FindDispersibleCondition(map, powerRank, versatilityRank, false);
            if (condition == null) return false;
            int after = ConditionRemainingAfter(condition.TicksLeft, powerRank);
            if (after <= 0)
            {
                condition.End();
            }
            else
            {
                condition.TicksLeft = after;
            }
            return true;
        }
    }
}
