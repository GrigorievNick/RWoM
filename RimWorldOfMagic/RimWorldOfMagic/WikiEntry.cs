using System.Collections.Generic;
using RimWorld;
using TorannMagic.ClassProgression;
using Verse;

namespace TorannMagic
{
    internal enum WikiSection
    {
        Path,
        Classes,
        Spells,
        Martial,
        Bestiary,
        Mechanics
    }

    internal sealed class WikiLink
    {
        public readonly string Label;
        public readonly WikiSection TargetSection;
        public readonly string TargetId;

        public WikiLink(string label, WikiSection targetSection, string targetId)
        {
            Label = label;
            TargetSection = targetSection;
            TargetId = targetId;
        }
    }

    internal sealed class WikiClassAbility
    {
        public TMAbilityDef Ability;
        public InitiationStage? Stage;
        public bool IsMartial;
        public bool IsScrollOrOptional;
    }

    internal sealed class WikiTable
    {
        public string Caption;
        public string[] Headers;
        public float[] ColumnWeights;
        public List<string[]> Rows = new List<string[]>();
    }

    internal sealed class WikiEntry
    {
        // Preserved public readonly fields for existing reflection-based tests.
        public readonly string Title;
        public readonly string Body;
        public readonly ThingDef Icon;

        // Extended metadata for the interactive Grimoire Wiki.
        public string Id;
        public string Subtitle;
        public string Category;
        public bool LearnedByPawn;
        public TMAbilityDef Ability;
        public List<TMAbilityDef> Ranks;
        public ClassDisciplineDef Discipline;
        public TraitDef ClassTrait;
        public string ClassId;
        public List<WikiClassAbility> ClassAbilities;
        public List<WikiTable> Tables;
        public List<ThingDef> RelatedThings;
        public List<WikiLink> Links;
        public List<string> Tags;
        public string InteractiveWidgetId;
        public string[] RequiredResearch;

        public WikiEntry(string title, string body, ThingDef icon = null)
        {
            Title = title ?? "";
            Body = body ?? "";
            Icon = icon;
        }
    }
}
