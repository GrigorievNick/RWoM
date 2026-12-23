using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using RimWorld;
using TorannMagic;
using TorannMagic.Campaign;
using TorannMagic.ColonyAtlas;
using TorannMagic.Core.Atlas;
using TorannMagic.ModOptions;
using Verse;

namespace RWoM.RegressionTests;

internal static class CampaignAndP3ToggleTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("P3.ColonyAtlasToggleZeroesBonuses", ColonyAtlasToggleZeroesBonuses);
        yield return new("P3.StuffArcaneResistanceToggleZeroesBonus", StuffArcaneResistanceToggleZeroesBonus);
        yield return new("P3.CampaignSettingsRoundTrip", CampaignSettingsRoundTrip);
        yield return new("P3.CampaignStorylineToggleAndChronicle", CampaignStorylineToggleAndChronicle);
        yield return new("P3.CampaignLegacySaveCatchupNoSpam", CampaignLegacySaveCatchupNoSpam);
        yield return new("P3.CampaignLetterDefXmlExists", CampaignLetterDefXmlExists);
        yield return new("P3.AcademyCampaignRoundTripAndChoices", AcademyCampaignRoundTripAndChoices);
        yield return new("P3.TowerOdysseySpiritCampaignRoundTrip", TowerOdysseySpiritCampaignRoundTrip);
    }

    private static Settings EnsureSettings()
        => Settings.Instance ?? new Settings();

    private static void ColonyAtlasToggleZeroesBonuses(RuntimeFixture f)
    {
        var s = EnsureSettings();
        bool prev = s.enableColonyAtlas;
        bool prevAlways = s.alwaysShowColonyAtlasTab;
        try
        {
            var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            var atlas = new GameComponent_ColonyAtlas(game);
            s.enableColonyAtlas = false;
            Check.Equal(0f, atlas.GetBonus(AtlasStatType.ManaRegen), "Atlas GetBonus must be 0 when enableColonyAtlas=false");
            Check.Equal(0f, atlas.GetExternalStatBonus("MoveSpeed", default, AtlasExternalStatTarget.Colonists), "Atlas external stat bonus must be 0 when disabled");
            Check.Equal(0f, atlas.GetCustomBonus("any"), "Atlas custom bonus must be 0 when disabled");

            var worker = new MainButtonWorker_ColonyAtlas();
            Check.Equal(false, worker.Visible, "Colony Atlas button must stay hidden when enableColonyAtlas=false");
        }
        finally
        {
            s.enableColonyAtlas = prev;
            s.alwaysShowColonyAtlasTab = prevAlways;
        }
    }

    private static void StuffArcaneResistanceToggleZeroesBonus(RuntimeFixture f)
    {
        var s = EnsureSettings();
        bool prev = s.enableStuffArcaneResistance;
        try
        {
            var part = new StatPart_ArcaneResistanceFromStuff();
            s.enableStuffArcaneResistance = false;
            float val = 0.25f;
            var pawn = (Pawn)RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
            part.TransformValue(StatRequest.For(pawn), ref val);
            Check.Equal(0.25f, val, "StatPart_ArcaneResistanceFromStuff must not alter value when toggle is off");
            Check.Equal(null, part.ExplanationPart(StatRequest.For(pawn)), "ExplanationPart must return null when toggle is off");
        }
        finally
        {
            s.enableStuffArcaneResistance = prev;
        }
    }

    private static void CampaignSettingsRoundTrip(RuntimeFixture f)
    {
        var s = new Settings
        {
            enableColonyAtlas = false,
            alwaysShowColonyAtlasTab = true,
            enableStuffArcaneResistance = false,
            enableUndeadSlotLimit = false,
            enableRWoMStoryline = false
        };
        string path = Path.Combine(f.WorkingDirectory, "p3-settings.xml");
        Scribe.saver.InitSaving(path, "Settings");
        s.ExposeData();
        Scribe.saver.FinalizeSaving();

        var loaded = new Settings();
        Scribe.loader.InitLoading(path);
        loaded.ExposeData();
        Scribe.loader.FinalizeLoading();

        Check.Equal(false, loaded.enableColonyAtlas, "enableColonyAtlas round-trips");
        Check.Equal(true, loaded.alwaysShowColonyAtlasTab, "alwaysShowColonyAtlasTab round-trips");
        Check.Equal(false, loaded.enableStuffArcaneResistance, "enableStuffArcaneResistance round-trips");
        Check.Equal(false, loaded.enableUndeadSlotLimit, "enableUndeadSlotLimit round-trips");
        Check.Equal(false, loaded.enableRWoMStoryline, "enableRWoMStoryline round-trips");
    }

    private static void CampaignStorylineToggleAndChronicle(RuntimeFixture f)
    {
        var s = EnsureSettings();
        bool prev = s.enableRWoMStoryline;
        try
        {
            var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            var comp = new GameComponent_RWoMCampaign(game);

            s.enableRWoMStoryline = false;
            comp.EvaluateProgression(GenDate.TicksPerDay * 100);
            Check.Equal(RWoMStoryArcStep.None, comp.CurrentStep, "Story arc must not advance when enableRWoMStoryline=false");

            string path = Path.Combine(f.WorkingDirectory, "campaign.xml");
            Scribe.saver.InitSaving(path, "Campaign");
            comp.ExposeData();
            Scribe.saver.FinalizeSaving();

            var loaded = new GameComponent_RWoMCampaign(game);
            Scribe.loader.InitLoading(path);
            loaded.ExposeData();
            Scribe.loader.FinalizeLoading();
            Check.Equal(RWoMStoryArcStep.None, loaded.CurrentStep, "Campaign state round-trips cleanly");
        }
        finally
        {
            s.enableRWoMStoryline = prev;
        }
    }

    private static void CampaignLegacySaveCatchupNoSpam(RuntimeFixture f)
    {
        var oldGame = Current.Game;
        try
        {
            var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            var tm = new TickManager();
            typeof(TickManager).GetField("ticksGameInt", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .SetValue(tm, GenDate.TicksPerDay * 60);
            typeof(Game).GetField("tickManager", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)!
                .SetValue(game, tm);
            Current.Game = game;

            var comp = new GameComponent_RWoMCampaign(game);
            comp.LoadedGame();
            Check.Equal(true, comp.Initialized, "Legacy save marks campaign initialized");
            Check.Equal(RWoMStoryArcStep.Step4_UnstableRift, comp.CurrentStep, "Day 60 legacy save skips earlier starter steps");
        }
        finally
        {
            Current.Game = oldGame;
        }
    }

    private static void CampaignLetterDefXmlExists(RuntimeFixture f)
    {
        string xmlPath = Path.Combine(f.Repository, "v1.7", "Defs", "Campaign", "TM_Campaign_Defs.xml");
        Check.Equal(true, File.Exists(xmlPath), "TM_Campaign_Defs.xml exists");
        string xml = File.ReadAllText(xmlPath);
        Check.Equal(true, xml.Contains("<defName>TM_StoryChoiceLetter</defName>"), "Defines TM_StoryChoiceLetter");
        Check.Equal(true, xml.Contains("TorannMagic.Campaign.ChoiceLetter_RWoMStory"), "Uses ChoiceLetter_RWoMStory");
        Check.Equal(true, File.Exists(Path.Combine(f.Repository, "v1.7", "Languages", "English", "Keyed", "TM_Campaign.xml")), "EN TM_Campaign.xml exists");
        Check.Equal(true, File.Exists(Path.Combine(f.Repository, "v1.7", "Languages", "Russian", "Keyed", "TM_Campaign.xml")), "RU TM_Campaign.xml exists");
    }

    private static void AcademyCampaignRoundTripAndChoices(RuntimeFixture f)
    {
        var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
        var comp = new GameComponent_RWoMCampaign(game);
        typeof(GameComponent_RWoMCampaign).GetField("activeScenarioTag", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .SetValue(comp, "academy");
        typeof(GameComponent_RWoMCampaign).GetField("academyAct", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .SetValue(comp, 2);

        comp.ResolveChoice("academy_tomes", "B");
        comp.ResolveChoice("academy_ending", "A");

        Check.Equal("seal", comp.AcademyTomeChoice, "Academy tome choice recorded as seal");
        Check.Equal("council", comp.AcademyEndingChoice, "Academy ending choice recorded as council");
        Check.Equal(5, comp.AcademyAct, "Academy ending sets act state to 5 (completed)");

        string path = Path.Combine(f.WorkingDirectory, "academy-campaign.xml");
        Scribe.saver.InitSaving(path, "Campaign");
        comp.ExposeData();
        Scribe.saver.FinalizeSaving();

        var loaded = new GameComponent_RWoMCampaign(game);
        Scribe.loader.InitLoading(path);
        loaded.ExposeData();
        Scribe.loader.FinalizeLoading();

        Check.Equal("academy", loaded.ActiveScenarioTag, "Academy scenario tag round-trips");
        Check.Equal(5, loaded.AcademyAct, "Academy act round-trips");
        Check.Equal("seal", loaded.AcademyTomeChoice, "Academy tome choice round-trips");
        Check.Equal("council", loaded.AcademyEndingChoice, "Academy ending choice round-trips");
    }

    private static void TowerOdysseySpiritCampaignRoundTrip(RuntimeFixture f)
    {
        var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
        var comp = new GameComponent_RWoMCampaign(game);

        comp.ResolveChoice("tower_disciples", "A");
        comp.ResolveChoice("tower_ending", "B");
        comp.ResolveChoice("odyssey_hunters", "B");
        comp.ResolveChoice("odyssey_ending", "A");
        comp.ResolveChoice("spirit_path", "A");
        comp.ResolveChoice("spirit_ending", "B");

        string path = Path.Combine(f.WorkingDirectory, "all-campaigns.xml");
        Scribe.saver.InitSaving(path, "Campaign");
        comp.ExposeData();
        Scribe.saver.FinalizeSaving();

        var loaded = new GameComponent_RWoMCampaign(game);
        Scribe.loader.InitLoading(path);
        loaded.ExposeData();
        Scribe.loader.FinalizeLoading();

        Check.Equal("spare", loaded.TowerDiscipleChoice, "Tower disciple choice round-trips");
        Check.Equal("seal", loaded.TowerEndingChoice, "Tower ending choice round-trips");
        Check.Equal(5, loaded.TowerAct, "Tower completed state round-trips");
        Check.Equal("defend", loaded.OdysseyHunterChoice, "Odyssey hunter choice round-trips");
        Check.Equal("merge", loaded.OdysseyEndingChoice, "Odyssey ending choice round-trips");
        Check.Equal(6, loaded.OdysseyAct, "Odyssey completed state round-trips");
        Check.Equal("guardian", loaded.SpiritPathChoice, "Spirit path choice round-trips");
        Check.Equal("warden", loaded.SpiritEndingChoice, "Spirit ending choice round-trips");
        Check.Equal(4, loaded.SpiritAct, "Spirit completed state round-trips");
    }
}
