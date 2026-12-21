using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Xml.Linq;
using HarmonyLib;
using RimWorld;
using Steamworks;
using UnityEngine;
using Verse;
using Verse.Steam;

namespace TorannMagic.ModOptions
{
    public sealed class WorkshopChangelogItem
    {
        public string Version = string.Empty;
        public string Date = string.Empty;
        public string Note = string.Empty;
    }

    public sealed class RemoteModManifestEntry
    {
        public string Id = string.Empty;
        public string PackageId = string.Empty;
        public ulong WorkshopId;
        public string Name = string.Empty;
        public string Version = string.Empty;
        public string UpdatedDate = string.Empty;
        public List<WorkshopChangelogItem> Changelog = new List<WorkshopChangelogItem>();
    }

    public sealed class TrackedModStatus
    {
        public string Id = string.Empty;
        public string PackageId = string.Empty;
        public string ShortName = string.Empty;
        public string DisplayName = string.Empty;
        public ulong WorkshopId;

        public bool IsActive;
        public bool IsWorkshopInstall;
        public string InstalledVersion = string.Empty;
        public DateTime? LocalUpdatedUtc;
        public uint LocalSteamRtime;

        public bool SteamNeedsUpdate;
        public uint RemoteSteamRtime;
        public string RemoteVersion = string.Empty;
        public string RemoteUpdatedDate = string.Empty;
        public List<WorkshopChangelogItem> Changelog = new List<WorkshopChangelogItem>();

        public bool UpdateAvailable;

        public string EffectiveAvailableLabel
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(RemoteVersion))
                    return "v" + RemoteVersion;
                if (RemoteSteamRtime > 0)
                    return DateTimeOffset.FromUnixTimeSeconds(RemoteSteamRtime).UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                if (!string.IsNullOrWhiteSpace(RemoteUpdatedDate))
                    return RemoteUpdatedDate;
                return "Workshop";
            }
        }

        public string LocalDateLabel
            => LocalUpdatedUtc.HasValue
                ? LocalUpdatedUtc.Value.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : "—";
    }

    public static class TM_WorkshopUpdateMonitor
    {
        public const string RemoteManifestUrl = "https://raw.githubusercontent.com/kelnmaari/RWoM/main/docs/releases/workshop-updates.json";
        public const string FallbackRemoteManifestUrl = "https://raw.githubusercontent.com/kelnmaari/RWoM/feature/vfx-synergy-modernization/docs/releases/workshop-updates.json";
        private const float AutoRecheckIntervalSeconds = 1800f; // 30 minutes real time

        private static readonly (string id, string packageId, string shortName, string displayName, ulong workshopId)[] EcosystemCatalog =
        {
            ("content", "Torann.ARimworldOfMagic", "RWoM", "A RimWorld of Magic", 3823345404UL),
            ("core", "huginn.rwom.core", "Core", "RWoM Core", 3833946439UL),
            ("integrations", "huginn.rwom.integrations", "Integrations", "RWoM Integrations", 3833946677UL),
            ("kure", "Kure.AROM", "Kure", "Kure's Class Expansion (1.7)", 3823397177UL)
        };

        private static readonly object StateLock = new object();
        private static readonly HttpClient SharedHttpClient = CreateHttpClient();

        private static List<TrackedModStatus> trackedMods = CreateDefaultTrackedList();
        private static Dictionary<string, RemoteModManifestEntry> localFallbackManifest = new Dictionary<string, RemoteModManifestEntry>(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, RemoteModManifestEntry> remoteManifest = new Dictionary<string, RemoteModManifestEntry>(StringComparer.OrdinalIgnoreCase);

        private static bool localInitialized;
        private static bool checkInFlight;
        private static bool mockMode;
        private static bool mainMenuPopupShownThisSession;
        private static bool sessionSnoozed;
        private static float lastCheckRealtime = -99999f;
        private static string lastCheckError = string.Empty;
        private static string currentUpdateSignature = string.Empty;

        // Kept static so GC cannot collect an active Steamworks CallResult while waiting for callback.
        private static object activeSteamCallResult;

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(6)
            };
            try
            {
                client.DefaultRequestHeaders.UserAgent.ParseAdd("RWoM-WorkshopMonitor/1.7");
            }
            catch
            {
            }
            return client;
        }

        private static List<TrackedModStatus> CreateDefaultTrackedList()
        {
            var list = new List<TrackedModStatus>(EcosystemCatalog.Length);
            for (int i = 0; i < EcosystemCatalog.Length; i++)
            {
                var item = EcosystemCatalog[i];
                list.Add(new TrackedModStatus
                {
                    Id = item.id,
                    PackageId = item.packageId,
                    ShortName = item.shortName,
                    DisplayName = item.displayName,
                    WorkshopId = item.workshopId
                });
            }
            return list;
        }

        public static string Tr(string key, string fallback, params NamedArgument[] args)
        {
            if (LanguageDatabase.activeLanguage != null && key.CanTranslate())
            {
                return args != null && args.Length > 0
                    ? key.Translate(args).ToString()
                    : key.Translate().ToString();
            }
            if (args != null && args.Length > 0)
            {
                try
                {
                    object[] raw = new object[args.Length];
                    for (int i = 0; i < args.Length; i++) raw[i] = args[i].arg;
                    return string.Format(CultureInfo.InvariantCulture, fallback, raw);
                }
                catch
                {
                }
            }
            return fallback;
        }

        public static bool IsChecking
        {
            get { lock (StateLock) return checkInFlight; }
        }

        public static string LastCheckError
        {
            get { lock (StateLock) return lastCheckError; }
        }

        public static string CurrentUpdateSignature
        {
            get
            {
                EnsureLocalInitialized();
                lock (StateLock) return currentUpdateSignature;
            }
        }

        public static bool HasAnyUpdateAvailable
        {
            get
            {
                EnsureLocalInitialized();
                lock (StateLock) return trackedMods.Any(m => m.IsActive && m.UpdateAvailable);
            }
        }

        public static bool HasActionableUpdate
        {
            get
            {
                EnsureLocalInitialized();
                if (Settings.Instance != null && !Settings.Instance.showWorkshopUpdateNotifications)
                    return false;
                lock (StateLock)
                {
                    if (sessionSnoozed) return false;
                    if (string.IsNullOrEmpty(currentUpdateSignature)) return false;
                    string dismissed = Settings.Instance?.dismissedWorkshopUpdateSignature ?? string.Empty;
                    if (string.Equals(dismissed, currentUpdateSignature, StringComparison.Ordinal))
                        return false;
                    return trackedMods.Any(m => m.IsActive && m.UpdateAvailable);
                }
            }
        }

        public static List<TrackedModStatus> GetSnapshot()
        {
            EnsureLocalInitialized();
            lock (StateLock)
            {
                var copy = new List<TrackedModStatus>(trackedMods.Count);
                for (int i = 0; i < trackedMods.Count; i++)
                {
                    var src = trackedMods[i];
                    copy.Add(new TrackedModStatus
                    {
                        Id = src.Id,
                        PackageId = src.PackageId,
                        ShortName = src.ShortName,
                        DisplayName = src.DisplayName,
                        WorkshopId = src.WorkshopId,
                        IsActive = src.IsActive,
                        IsWorkshopInstall = src.IsWorkshopInstall,
                        InstalledVersion = src.InstalledVersion,
                        LocalUpdatedUtc = src.LocalUpdatedUtc,
                        LocalSteamRtime = src.LocalSteamRtime,
                        SteamNeedsUpdate = src.SteamNeedsUpdate,
                        RemoteSteamRtime = src.RemoteSteamRtime,
                        RemoteVersion = src.RemoteVersion,
                        RemoteUpdatedDate = src.RemoteUpdatedDate,
                        Changelog = src.Changelog != null ? new List<WorkshopChangelogItem>(src.Changelog) : new List<WorkshopChangelogItem>(),
                        UpdateAvailable = src.UpdateAvailable
                    });
                }
                return copy;
            }
        }

        public static void RemindLater()
        {
            lock (StateLock)
            {
                sessionSnoozed = true;
                mainMenuPopupShownThisSession = true;
            }
        }

        public static void SetNotificationsEnabled(bool enabled)
        {
            lock (StateLock)
            {
                if (!enabled)
                {
                    sessionSnoozed = true;
                    mainMenuPopupShownThisSession = true;
                }
                else
                {
                    sessionSnoozed = false;
                }
            }
            if (Settings.Instance != null)
            {
                Settings.Instance.showWorkshopUpdateNotifications = enabled;
                try
                {
                    Controller.Instance?.WriteSettings();
                }
                catch
                {
                }
            }
        }

        public static void DismissCurrentUpdate()
        {
            string sig = CurrentUpdateSignature;
            lock (StateLock)
            {
                sessionSnoozed = false;
                mainMenuPopupShownThisSession = true;
            }
            if (!string.IsNullOrEmpty(sig) && Settings.Instance != null)
            {
                Settings.Instance.dismissedWorkshopUpdateSignature = sig;
                try
                {
                    Controller.Instance?.WriteSettings();
                }
                catch
                {
                }
            }
        }

        public static bool TryParseModVersion(string raw, out System.Version version)
        {
            version = null;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string cleaned = raw.Trim();
            if (cleaned.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                cleaned = cleaned.Substring(1).Trim();
            int spaceIdx = cleaned.IndexOf(' ');
            if (spaceIdx > 0)
                cleaned = cleaned.Substring(0, spaceIdx);
            return System.Version.TryParse(cleaned, out version);
        }

        public static bool IsUpdateDetected(
            string installedVersion,
            string remoteVersion,
            bool isWorkshopInstall,
            bool steamNeedsUpdate,
            uint localSteamRtime,
            uint remoteSteamRtime)
        {
            if (steamNeedsUpdate)
                return true;

            if (TryParseModVersion(installedVersion, out System.Version localVer)
                && TryParseModVersion(remoteVersion, out System.Version remVer))
            {
                if (remVer > localVer)
                    return true;
            }

            if (isWorkshopInstall && localSteamRtime > 0 && remoteSteamRtime > localSteamRtime + 120U)
                return true;

            return false;
        }

        public static Dictionary<string, RemoteModManifestEntry> ParseManifestJson(string json)
        {
            var result = new Dictionary<string, RemoteModManifestEntry>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(json))
                return result;

            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return result;

            if (!root.TryGetProperty("mods", out JsonElement modsArray) || modsArray.ValueKind != JsonValueKind.Array)
                return result;

            foreach (JsonElement modEl in modsArray.EnumerateArray())
            {
                if (modEl.ValueKind != JsonValueKind.Object) continue;
                string pkgId = GetJsonString(modEl, "packageId");
                if (string.IsNullOrWhiteSpace(pkgId)) continue;

                var entry = new RemoteModManifestEntry
                {
                    Id = GetJsonString(modEl, "id"),
                    PackageId = pkgId,
                    WorkshopId = GetJsonUInt64(modEl, "workshopId"),
                    Name = GetJsonString(modEl, "name"),
                    Version = GetJsonString(modEl, "version"),
                    UpdatedDate = GetJsonString(modEl, "updatedDate")
                };

                if (modEl.TryGetProperty("changelog", out JsonElement clEl) && clEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement itemEl in clEl.EnumerateArray())
                    {
                        if (itemEl.ValueKind != JsonValueKind.Object) continue;
                        string note = GetJsonString(itemEl, "note");
                        if (string.IsNullOrWhiteSpace(note)) continue;
                        entry.Changelog.Add(new WorkshopChangelogItem
                        {
                            Version = GetJsonString(itemEl, "version"),
                            Date = GetJsonString(itemEl, "date"),
                            Note = note
                        });
                    }
                }

                result[pkgId] = entry;
            }
            return result;
        }

        private static string GetJsonString(JsonElement obj, string prop)
        {
            if (obj.TryGetProperty(prop, out JsonElement val) && val.ValueKind == JsonValueKind.String)
                return val.GetString() ?? string.Empty;
            return string.Empty;
        }

        private static ulong GetJsonUInt64(JsonElement obj, string prop)
        {
            if (obj.TryGetProperty(prop, out JsonElement val))
            {
                if (val.ValueKind == JsonValueKind.Number && val.TryGetUInt64(out ulong n))
                    return n;
                if (val.ValueKind == JsonValueKind.String && ulong.TryParse(val.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong s))
                    return s;
            }
            return 0UL;
        }

        public static void EnsureLocalInitialized()
        {
            lock (StateLock)
            {
                if (mockMode || localInitialized) return;
            }
            RefreshLocalInstalledState();
        }

        public static void RefreshLocalInstalledState()
        {
            lock (StateLock)
            {
                if (mockMode) return;
            }

            List<ModContentPack> running = null;
            try
            {
                running = LoadedModManager.RunningModsListForReading;
            }
            catch
            {
            }

            if (running == null || running.Count == 0)
            {
                lock (StateLock) localInitialized = true;
                return;
            }

            Dictionary<string, RemoteModManifestEntry> diskFallback = null;
            var localDiscoveries = new List<(string pkgId, bool active, bool workshopInstall, string version, DateTime? localUtc, uint steamRtime, bool steamNeedsUpdate)>();

            bool steamReady = false;
            try
            {
                steamReady = SteamManager.Initialized;
            }
            catch
            {
            }

            for (int i = 0; i < EcosystemCatalog.Length; i++)
            {
                var cat = EcosystemCatalog[i];
                ModContentPack pack = FindRunningMod(running, cat.packageId);
                if (pack == null)
                {
                    localDiscoveries.Add((cat.packageId, false, false, string.Empty, null, 0U, false));
                    continue;
                }

                string rootDir = pack.RootDir ?? string.Empty;
                string version = pack.ModMetaData?.ModVersion ?? string.Empty;
                if (string.IsNullOrWhiteSpace(version) && !string.IsNullOrEmpty(rootDir))
                    version = ReadModVersionFromAboutXml(rootDir);

                if (string.Equals(cat.packageId, "Torann.ARimworldOfMagic", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(rootDir))
                {
                    string localManifestFile = Path.Combine(rootDir, "docs", "releases", "workshop-updates.json");
                    if (File.Exists(localManifestFile))
                    {
                        try
                        {
                            diskFallback = ParseManifestJson(File.ReadAllText(localManifestFile, Encoding.UTF8));
                        }
                        catch
                        {
                        }
                    }
                }

                bool isWorkshop = false;
                uint localSteamRtime = 0U;
                bool steamNeedsUpdate = false;
                DateTime? localUtc = null;

                if (steamReady && cat.workshopId > 0)
                {
                    TryQueryLocalSteamInfo(cat.workshopId, rootDir, pack.ModMetaData, out isWorkshop, out localSteamRtime, out steamNeedsUpdate);
                    if (isWorkshop && localSteamRtime > 0)
                        localUtc = DateTimeOffset.FromUnixTimeSeconds(localSteamRtime).UtcDateTime;
                }

                if (!localUtc.HasValue && !string.IsNullOrEmpty(rootDir))
                    localUtc = ResolveLocalFolderWriteTimeUtc(rootDir);

                localDiscoveries.Add((cat.packageId, true, isWorkshop, version, localUtc, localSteamRtime, steamNeedsUpdate));
            }

            lock (StateLock)
            {
                if (diskFallback != null && diskFallback.Count > 0)
                    localFallbackManifest = diskFallback;

                for (int i = 0; i < localDiscoveries.Count; i++)
                {
                    var d = localDiscoveries[i];
                    var slot = trackedMods.FirstOrDefault(m => string.Equals(m.PackageId, d.pkgId, StringComparison.OrdinalIgnoreCase));
                    if (slot == null) continue;
                    slot.IsActive = d.active;
                    slot.IsWorkshopInstall = d.workshopInstall;
                    slot.InstalledVersion = d.version ?? string.Empty;
                    slot.LocalUpdatedUtc = d.localUtc;
                    slot.LocalSteamRtime = d.steamRtime;
                    slot.SteamNeedsUpdate = d.steamNeedsUpdate;
                }

                localInitialized = true;
                RecomputeStatusesLocked();
            }
        }

        private static ModContentPack FindRunningMod(List<ModContentPack> running, string targetPackageId)
        {
            string normTarget = NormalizePackageId(targetPackageId);
            for (int i = 0; i < running.Count; i++)
            {
                ModContentPack p = running[i];
                if (p == null) continue;
                string pid = NormalizePackageId(p.PackageIdPlayerFacing ?? p.PackageId);
                if (string.Equals(pid, normTarget, StringComparison.OrdinalIgnoreCase))
                    return p;
            }
            return null;
        }

        private static string NormalizePackageId(string packageId)
        {
            if (string.IsNullOrWhiteSpace(packageId)) return string.Empty;
            string s = packageId.Trim();
            if (s.EndsWith("_steam", StringComparison.OrdinalIgnoreCase))
                s = s.Substring(0, s.Length - 6);
            if (s.EndsWith("_copy", StringComparison.OrdinalIgnoreCase))
                s = s.Substring(0, s.Length - 5);
            return s;
        }

        private static string ReadModVersionFromAboutXml(string rootDir)
        {
            try
            {
                string aboutPath = Path.Combine(rootDir, "About", "About.xml");
                if (!File.Exists(aboutPath)) return string.Empty;
                var doc = XDocument.Load(aboutPath);
                return doc.Root?.Element("modVersion")?.Value?.Trim() ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static DateTime? ResolveLocalFolderWriteTimeUtc(string rootDir)
        {
            try
            {
                DateTime best = DateTime.MinValue;
                string[] candidates =
                {
                    Path.Combine(rootDir, "v1.7", "Assemblies", "TorannMagic.dll"),
                    Path.Combine(rootDir, "Assemblies", "TorannMagic.Core.dll"),
                    Path.Combine(rootDir, "Assemblies", "TorannMagic.Integrations.dll"),
                    Path.Combine(rootDir, "1.7", "Assemblies"),
                    Path.Combine(rootDir, "About", "About.xml")
                };
                for (int i = 0; i < candidates.Length; i++)
                {
                    string c = candidates[i];
                    if (File.Exists(c))
                    {
                        DateTime wt = File.GetLastWriteTimeUtc(c);
                        if (wt > best) best = wt;
                    }
                    else if (Directory.Exists(c))
                    {
                        foreach (string dll in Directory.GetFiles(c, "*.dll"))
                        {
                            DateTime wt = File.GetLastWriteTimeUtc(dll);
                            if (wt > best) best = wt;
                        }
                    }
                }
                return best > DateTime.MinValue ? best : (DateTime?)null;
            }
            catch
            {
                return null;
            }
        }

        private static void TryQueryLocalSteamInfo(
            ulong workshopId,
            string modRootDir,
            ModMetaData meta,
            out bool isWorkshopInstall,
            out uint installRtime,
            out bool needsUpdate)
        {
            isWorkshopInstall = false;
            installRtime = 0U;
            needsUpdate = false;

            try
            {
                var pfid = new PublishedFileId_t(workshopId);
                bool folderMatchesWorkshop = !string.IsNullOrEmpty(modRootDir)
                    && modRootDir.IndexOf(workshopId.ToString(CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase) >= 0;
                if ((meta != null && meta.OnSteamWorkshop) || folderMatchesWorkshop)
                    isWorkshopInstall = true;

                uint state = SteamUGC.GetItemState(pfid);
                if (isWorkshopInstall && (state & (uint)EItemState.k_EItemStateNeedsUpdate) != 0)
                    needsUpdate = true;

                if (SteamUGC.GetItemInstallInfo(pfid, out ulong _, out string steamFolder, 1024U, out uint ts) && ts > 0)
                {
                    if (isWorkshopInstall || (!string.IsNullOrEmpty(steamFolder) && PathsEqual(modRootDir, steamFolder)))
                    {
                        isWorkshopInstall = true;
                        installRtime = ts;
                    }
                }
            }
            catch
            {
            }
        }

        private static bool PathsEqual(string a, string b)
        {
            if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b)) return false;
            try
            {
                string fa = Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string fb = Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                return string.Equals(fa, fb, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public static void RequestCheck(bool force = false)
        {
            lock (StateLock)
            {
                if (mockMode) return;
            }

            if (!CanRunLiveBackgroundChecks(force))
                return;

            float now = SafeRealtimeSinceStartup();
            lock (StateLock)
            {
                if (checkInFlight) return;
                if (!force && now - lastCheckRealtime < AutoRecheckIntervalSeconds)
                    return;
                checkInFlight = true;
                lastCheckRealtime = now;
                lastCheckError = string.Empty;
            }

            RefreshLocalInstalledState();

            try
            {
                if (SteamManager.Initialized)
                    StartSteamUgcDetailsQuery();
            }
            catch
            {
            }

            _ = Task.Run(async () =>
            {
                string error = string.Empty;
                Dictionary<string, RemoteModManifestEntry> fetched = null;
                try
                {
                    string json = await SharedHttpClient.GetStringAsync(RemoteManifestUrl).ConfigureAwait(false);
                    fetched = ParseManifestJson(json);
                }
                catch (Exception ex)
                {
                    try
                    {
                        string json = await SharedHttpClient.GetStringAsync(FallbackRemoteManifestUrl).ConfigureAwait(false);
                        fetched = ParseManifestJson(json);
                    }
                    catch
                    {
                        error = ex.GetType().Name;
                    }
                }

                lock (StateLock)
                {
                    if (!mockMode)
                    {
                        if (fetched != null && fetched.Count > 0)
                        {
                            remoteManifest = fetched;
                            lastCheckError = string.Empty;
                        }
                        else if (!string.IsNullOrEmpty(error))
                        {
                            lastCheckError = error;
                        }
                        checkInFlight = false;
                        RecomputeStatusesLocked();
                    }
                }
            });
        }

        private static bool CanRunLiveBackgroundChecks(bool force)
        {
            try
            {
                var running = LoadedModManager.RunningModsListForReading;
                if (running == null || running.Count == 0)
                    return false;
                if (!force && Settings.Instance != null && !Settings.Instance.showWorkshopUpdateNotifications)
                    return false;
                if (!force && GenCommandLine.CommandLineArgPassed("batchmode"))
                    return false;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static float SafeRealtimeSinceStartup()
        {
            try
            {
                return Time.realtimeSinceStartup;
            }
            catch
            {
                return 0f;
            }
        }

        private static void StartSteamUgcDetailsQuery()
        {
            var pfids = new PublishedFileId_t[EcosystemCatalog.Length];
            for (int i = 0; i < EcosystemCatalog.Length; i++)
                pfids[i] = new PublishedFileId_t(EcosystemCatalog[i].workshopId);

            UGCQueryHandle_t handle = SteamUGC.CreateQueryUGCDetailsRequest(pfids, (uint)pfids.Length);
            if (handle == UGCQueryHandle_t.Invalid)
                return;

            SteamAPICall_t apiCall = SteamUGC.SendQueryUGCRequest(handle);
            if (apiCall == SteamAPICall_t.Invalid)
            {
                SteamUGC.ReleaseQueryUGCRequest(handle);
                return;
            }

            var callResult = CallResult<SteamUGCQueryCompleted_t>.Create(OnSteamUgcQueryCompleted);
            activeSteamCallResult = callResult;
            callResult.Set(apiCall);
        }

        private static void OnSteamUgcQueryCompleted(SteamUGCQueryCompleted_t result, bool ioFailure)
        {
            try
            {
                if (ioFailure || result.m_eResult != EResult.k_EResultOK)
                    return;

                var updates = new List<(ulong workshopId, uint rtimeUpdated)>();
                for (uint i = 0; i < result.m_unNumResultsReturned; i++)
                {
                    if (SteamUGC.GetQueryUGCResult(result.m_handle, i, out SteamUGCDetails_t details))
                    {
                        if (details.m_eResult == EResult.k_EResultOK && details.m_nPublishedFileId.m_PublishedFileId > 0)
                            updates.Add((details.m_nPublishedFileId.m_PublishedFileId, details.m_rtimeUpdated));
                    }
                }

                lock (StateLock)
                {
                    if (!mockMode)
                    {
                        for (int i = 0; i < updates.Count; i++)
                        {
                            var u = updates[i];
                            var slot = trackedMods.FirstOrDefault(m => m.WorkshopId == u.workshopId);
                            if (slot != null)
                                slot.RemoteSteamRtime = u.rtimeUpdated;
                        }
                        RecomputeStatusesLocked();
                    }
                }
            }
            finally
            {
                try
                {
                    if (result.m_handle != UGCQueryHandle_t.Invalid)
                        SteamUGC.ReleaseQueryUGCRequest(result.m_handle);
                }
                catch
                {
                }
            }
        }

        private static void RecomputeStatusesLocked()
        {
            var sigParts = new List<string>();

            for (int i = 0; i < trackedMods.Count; i++)
            {
                TrackedModStatus slot = trackedMods[i];

                RemoteModManifestEntry rem = null;
                remoteManifest.TryGetValue(slot.PackageId, out rem);

                RemoteModManifestEntry fb = null;
                localFallbackManifest.TryGetValue(slot.PackageId, out fb);

                slot.RemoteVersion = !string.IsNullOrWhiteSpace(rem?.Version) ? rem.Version : string.Empty;
                slot.RemoteUpdatedDate = !string.IsNullOrWhiteSpace(rem?.UpdatedDate)
                    ? rem.UpdatedDate
                    : (fb?.UpdatedDate ?? string.Empty);

                if (rem != null && rem.Changelog != null && rem.Changelog.Count > 0)
                    slot.Changelog = new List<WorkshopChangelogItem>(rem.Changelog);
                else if (fb != null && fb.Changelog != null && fb.Changelog.Count > 0)
                    slot.Changelog = new List<WorkshopChangelogItem>(fb.Changelog);

                if (!slot.IsActive)
                {
                    slot.UpdateAvailable = false;
                    continue;
                }

                slot.UpdateAvailable = IsUpdateDetected(
                    slot.InstalledVersion,
                    slot.RemoteVersion,
                    slot.IsWorkshopInstall,
                    slot.SteamNeedsUpdate,
                    slot.LocalSteamRtime,
                    slot.RemoteSteamRtime);

                if (slot.UpdateAvailable)
                {
                    string token = !string.IsNullOrWhiteSpace(slot.RemoteVersion)
                        ? slot.RemoteVersion
                        : (slot.RemoteSteamRtime > 0
                            ? "r" + slot.RemoteSteamRtime.ToString(CultureInfo.InvariantCulture)
                            : "needsupdate");
                    sigParts.Add(slot.PackageId + ":" + token);
                }
            }

            sigParts.Sort(StringComparer.OrdinalIgnoreCase);
            string nextSig = sigParts.Count > 0 ? string.Join("|", sigParts) : string.Empty;
            if (!string.Equals(nextSig, currentUpdateSignature, StringComparison.Ordinal))
            {
                currentUpdateSignature = nextSig;
                if (!string.IsNullOrEmpty(nextSig))
                    sessionSnoozed = false;
            }
        }

        public static void NotifyMainMenuOnGUI()
        {
            EnsureLocalInitialized();
            RequestCheck(force: false);

            if (Settings.Instance != null && !Settings.Instance.showWorkshopUpdateNotifications)
                return;

            bool shouldOpen = false;
            lock (StateLock)
            {
                if (!mainMenuPopupShownThisSession && !sessionSnoozed && !string.IsNullOrEmpty(currentUpdateSignature))
                {
                    string dismissed = Settings.Instance?.dismissedWorkshopUpdateSignature ?? string.Empty;
                    if (!string.Equals(dismissed, currentUpdateSignature, StringComparison.Ordinal)
                        && trackedMods.Any(m => m.IsActive && m.UpdateAvailable))
                    {
                        mainMenuPopupShownThisSession = true;
                        shouldOpen = true;
                    }
                }
            }

            if (shouldOpen && Find.WindowStack != null && !Find.WindowStack.IsOpen<Window_TMWorkshopUpdates>())
            {
                Find.WindowStack.Add(new Window_TMWorkshopUpdates());
            }
        }

        public static void NotifyPlayingCheck()
        {
            EnsureLocalInitialized();
            RequestCheck(force: false);
        }

        public static void OpenWorkshopItem(ulong workshopId)
        {
            if (workshopId == 0) return;
            try
            {
                if (SteamManager.Initialized)
                {
                    SteamUtility.OpenWorkshopPage(new PublishedFileId_t(workshopId));
                    return;
                }
            }
            catch
            {
            }
            SteamUtility.OpenUrl("https://steamcommunity.com/sharedfiles/filedetails/?id=" + workshopId.ToString(CultureInfo.InvariantCulture));
        }

        public static void DrawSettingsBanner(Rect rect)
        {
            EnsureLocalInitialized();
            RequestCheck(force: false);

            var snapshot = GetSnapshot();
            bool hasUpdate = snapshot.Any(m => m.IsActive && m.UpdateAvailable);
            bool checking = IsChecking;

            Color bg = hasUpdate
                ? new Color(0.24f, 0.19f, 0.08f, 0.90f)
                : new Color(0.11f, 0.14f, 0.19f, 0.90f);
            Color border = hasUpdate
                ? new Color(0.92f, 0.72f, 0.26f, 0.95f)
                : new Color(0.28f, 0.42f, 0.58f, 0.75f);

            Widgets.DrawBoxSolid(rect, bg);
            GUI.color = border;
            Widgets.DrawBox(rect, 1);
            GUI.color = Color.white;

            float btnCheckW = 126f;
            float btnLogW = 132f;
            float rightPad = 6f;

            Rect checkRect = new Rect(rect.xMax - rightPad - btnCheckW, rect.y + 4f, btnCheckW, rect.height - 8f);
            Rect logRect = new Rect(checkRect.x - 6f - btnLogW, rect.y + 4f, btnLogW, rect.height - 8f);

            string checkLabel = checking
                ? Tr("TM_WorkshopUpdate_CheckingShort", "Checking...")
                : Tr("TM_WorkshopUpdate_CheckBtn", "Check Updates");
            if (Widgets.ButtonText(checkRect, checkLabel) && !checking)
                RequestCheck(force: true);

            if (Widgets.ButtonText(logRect, Tr("TM_WorkshopUpdate_ChangelogBtn", "What's New")))
                Window_TMWorkshopUpdates.Open();

            Rect infoRect = new Rect(rect.x + 8f, rect.y + 2f, Mathf.Max(120f, logRect.x - rect.x - 14f), rect.height - 4f);
            var sb = new StringBuilder();
            var tipSb = new StringBuilder();
            tipSb.AppendLine(Tr("TM_WorkshopUpdate_BannerTooltipHeader", "Installed RWoM Ecosystem Modules:"));

            int shown = 0;
            for (int i = 0; i < snapshot.Count; i++)
            {
                var m = snapshot[i];
                if (!m.IsActive)
                {
                    tipSb.AppendLine($"• {m.DisplayName}: {Tr("TM_WorkshopUpdate_NotActive", "not active")}");
                    continue;
                }
                if (shown > 0) sb.Append("   •   ");
                string verPart = !string.IsNullOrWhiteSpace(m.InstalledVersion) ? $"v{m.InstalledVersion}" : "1.7";
                string datePart = m.LocalUpdatedUtc.HasValue ? $" ({m.LocalDateLabel})" : string.Empty;
                if (m.UpdateAvailable)
                    sb.Append($"<color=#ffd464>{m.ShortName} {verPart} → {m.EffectiveAvailableLabel}</color>");
                else
                    sb.Append($"{m.ShortName} <color=#9fd8ff>{verPart}</color><color=#9aa4b2>{datePart}</color>");

                string statusTxt = m.UpdateAvailable
                    ? Tr("TM_WorkshopUpdate_UpdateTo", "Workshop update available ({0})", m.EffectiveAvailableLabel)
                    : Tr("TM_WorkshopUpdate_UpToDate", "Up to date");
                tipSb.AppendLine($"• {m.DisplayName}: {verPart} — {Tr("TM_WorkshopUpdate_UpdatedOn", "Updated: {0}", m.LocalDateLabel)} [{statusTxt}]");
                shown++;
            }

            string badge = hasUpdate
                ? $"  <color=#ffd464>[{Tr("TM_WorkshopUpdate_BadgeAvailable", "Update Available!")}]</color>"
                : $"  <color=#7be08a>[{Tr("TM_WorkshopUpdate_BadgeUpToDate", "Up to date")}]</color>";
            sb.Append(badge);

            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(infoRect, sb.ToString());
            Text.Font = prevFont;
            Text.Anchor = prevAnchor;

            TooltipHandler.TipRegion(infoRect, tipSb.ToString().TrimEnd());
        }

        public static void ApplyMockStatesForTesting(IEnumerable<TrackedModStatus> mockStates, bool checking = false)
        {
            lock (StateLock)
            {
                mockMode = true;
                localInitialized = true;
                checkInFlight = checking;
                sessionSnoozed = false;
                mainMenuPopupShownThisSession = false;
                trackedMods = new List<TrackedModStatus>();
                if (mockStates != null)
                {
                    foreach (var s in mockStates)
                        trackedMods.Add(s);
                }
                var sigParts = new List<string>();
                for (int i = 0; i < trackedMods.Count; i++)
                {
                    var slot = trackedMods[i];
                    if (!slot.IsActive || !slot.UpdateAvailable) continue;
                    string token = !string.IsNullOrWhiteSpace(slot.RemoteVersion)
                        ? slot.RemoteVersion
                        : (slot.RemoteSteamRtime > 0
                            ? "r" + slot.RemoteSteamRtime.ToString(CultureInfo.InvariantCulture)
                            : "needsupdate");
                    sigParts.Add(slot.PackageId + ":" + token);
                }
                sigParts.Sort(StringComparer.OrdinalIgnoreCase);
                currentUpdateSignature = sigParts.Count > 0 ? string.Join("|", sigParts) : string.Empty;
            }
        }

        public static void ResetForTesting()
        {
            lock (StateLock)
            {
                mockMode = false;
                localInitialized = false;
                checkInFlight = false;
                sessionSnoozed = false;
                mainMenuPopupShownThisSession = false;
                lastCheckRealtime = -99999f;
                lastCheckError = string.Empty;
                currentUpdateSignature = string.Empty;
                trackedMods = CreateDefaultTrackedList();
                remoteManifest.Clear();
                localFallbackManifest.Clear();
            }
        }
    }

    public sealed class Window_TMWorkshopUpdates : Window
    {
        private Vector2 scrollPos = Vector2.zero;

        public override Vector2 InitialSize => new Vector2(780f, 560f);

        public Window_TMWorkshopUpdates()
        {
            doCloseX = true;
            doCloseButton = false;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;
            forcePause = false;
        }

        public static void Open()
        {
            TM_WorkshopUpdateMonitor.EnsureLocalInitialized();
            TM_WorkshopUpdateMonitor.RequestCheck(force: false);
            if (Find.WindowStack == null) return;
            var existing = Find.WindowStack.WindowOfType<Window_TMWorkshopUpdates>();
            if (existing != null)
            {
                Find.WindowStack.Notify_ClickedInsideWindow(existing);
                return;
            }
            Find.WindowStack.Add(new Window_TMWorkshopUpdates());
        }

        public override void DoWindowContents(Rect inRect)
        {
            var snapshot = TM_WorkshopUpdateMonitor.GetSnapshot();
            bool anyUpdate = snapshot.Any(m => m.IsActive && m.UpdateAvailable);

            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Color prevColor = GUI.color;
            try
            {
                float y = inRect.y;

                Text.Font = GameFont.Medium;
                GUI.color = anyUpdate ? new Color(1f, 0.84f, 0.40f) : new Color(0.75f, 0.88f, 1f);
                string title = anyUpdate
                    ? TM_WorkshopUpdateMonitor.Tr("TM_WorkshopUpdate_WindowTitleAvailable", "A RimWorld of Magic — Steam Workshop Update Available")
                    : TM_WorkshopUpdateMonitor.Tr("TM_WorkshopUpdate_WindowTitleStatus", "A RimWorld of Magic — Installed Versions & What's New");
                Widgets.Label(new Rect(inRect.x, y, inRect.width - 36f, 32f), title);
                GUI.color = Color.white;
                y += 34f;

                Text.Font = GameFont.Tiny;
                GUI.color = new Color(0.75f, 0.80f, 0.88f);
                string subtitle = anyUpdate
                    ? TM_WorkshopUpdateMonitor.Tr("TM_WorkshopUpdate_WindowSubtitleAvailable", "One or more active RWoM modules have a newer build in Steam Workshop. Restart Steam / RimWorld if Steam has not downloaded the update yet.")
                    : TM_WorkshopUpdateMonitor.Tr("TM_WorkshopUpdate_WindowSubtitleUpToDate", "All active RWoM ecosystem modules match the latest known Workshop build.");
                Widgets.Label(new Rect(inRect.x, y, inRect.width, 22f), subtitle);
                GUI.color = Color.white;
                y += 26f;

                // Module cards table
                Text.Font = GameFont.Small;
                for (int i = 0; i < snapshot.Count; i++)
                {
                    var m = snapshot[i];
                    Rect row = new Rect(inRect.x, y, inRect.width, 32f);
                    Color rowBg = m.IsActive && m.UpdateAvailable
                        ? new Color(0.26f, 0.20f, 0.08f, 0.85f)
                        : new Color(0.11f, 0.13f, 0.17f, 0.80f);
                    Widgets.DrawBoxSolid(row, rowBg);

                    Text.Anchor = TextAnchor.MiddleLeft;
                    Widgets.Label(new Rect(row.x + 8f, row.y, 250f, row.height), m.DisplayName);

                    string localVer = !m.IsActive
                        ? $"<color=#7c8490>{TM_WorkshopUpdateMonitor.Tr("TM_WorkshopUpdate_NotActive", "not active")}</color>"
                        : (!string.IsNullOrWhiteSpace(m.InstalledVersion)
                            ? $"v{m.InstalledVersion} <color=#94a0b0>({m.LocalDateLabel})</color>"
                            : $"1.7 <color=#94a0b0>({m.LocalDateLabel})</color>");
                    Widgets.Label(new Rect(row.x + 264f, row.y, 190f, row.height), localVer);

                    string statusText;
                    if (!m.IsActive)
                        statusText = $"<color=#7c8490>—</color>";
                    else if (m.UpdateAvailable)
                        statusText = $"<color=#ffd464>{TM_WorkshopUpdateMonitor.Tr("TM_WorkshopUpdate_UpdateTo", "Update: {0}", m.EffectiveAvailableLabel)}</color>";
                    else
                        statusText = $"<color=#7be08a>{TM_WorkshopUpdateMonitor.Tr("TM_WorkshopUpdate_UpToDate", "Up to date")}</color>";
                    Widgets.Label(new Rect(row.x + 460f, row.y, 175f, row.height), statusText);
                    Text.Anchor = TextAnchor.UpperLeft;

                    Rect wsBtn = new Rect(row.xMax - 126f, row.y + 3f, 120f, row.height - 6f);
                    if (Widgets.ButtonText(wsBtn, TM_WorkshopUpdateMonitor.Tr("TM_WorkshopUpdate_OpenWorkshopBtn", "Steam Workshop")))
                        TM_WorkshopUpdateMonitor.OpenWorkshopItem(m.WorkshopId);

                    y += 35f;
                }

                y += 6f;
                Text.Font = GameFont.Small;
                GUI.color = new Color(0.88f, 0.74f, 0.38f);
                Widgets.Label(new Rect(inRect.x, y, inRect.width, 24f), TM_WorkshopUpdateMonitor.Tr("TM_WorkshopUpdate_RecentChangesHeader", "Recent Updates & Release Notes"));
                GUI.color = Color.white;
                y += 26f;

                float footerH = 64f;
                Rect logOuter = new Rect(inRect.x, y, inRect.width, Mathf.Max(80f, inRect.yMax - y - footerH - 8f));
                Widgets.DrawBoxSolid(logOuter, new Color(0.08f, 0.09f, 0.12f, 0.90f));
                Rect logInner = logOuter.ContractedBy(8f);

                string changelogText = BuildCombinedChangelogText(snapshot);
                float viewW = logInner.width - 18f;
                Text.Font = GameFont.Small;
                float textH = Mathf.Max(logInner.height, Text.CalcHeight(changelogText, viewW) + 12f);
                Rect viewRect = new Rect(0f, 0f, viewW, textH);

                Widgets.BeginScrollView(logInner, ref scrollPos, viewRect);
                Widgets.Label(new Rect(0f, 0f, viewW, textH), changelogText);
                Widgets.EndScrollView();

                // Bottom checkbox & buttons
                float btnY = inRect.yMax - 32f;
                bool disableFuture = !(Settings.Instance?.showWorkshopUpdateNotifications ?? true);
                bool prevDisableFuture = disableFuture;
                Rect cbRect = new Rect(inRect.x, btnY - 27f, inRect.width, 24f);
                Text.Font = GameFont.Tiny;
                GUI.color = disableFuture ? new Color(1f, 0.78f, 0.48f) : new Color(0.84f, 0.88f, 0.94f);
                Widgets.CheckboxLabeled(
                    cbRect,
                    TM_WorkshopUpdateMonitor.Tr("TM_WorkshopUpdate_DisableFutureCheckbox", "Do not show future update notifications (re-enable anytime in Mod Settings)"),
                    ref disableFuture,
                    placeCheckboxNearText: true);
                GUI.color = Color.white;
                Text.Font = GameFont.Small;
                if (disableFuture != prevDisableFuture)
                {
                    TM_WorkshopUpdateMonitor.SetNotificationsEnabled(!disableFuture);
                }

                float btnW = 148f;
                if (Widgets.ButtonText(new Rect(inRect.x, btnY, btnW, 30f),
                    TM_WorkshopUpdateMonitor.IsChecking
                        ? TM_WorkshopUpdateMonitor.Tr("TM_WorkshopUpdate_CheckingShort", "Checking...")
                        : TM_WorkshopUpdateMonitor.Tr("TM_WorkshopUpdate_CheckBtn", "Check Updates")))
                {
                    TM_WorkshopUpdateMonitor.RequestCheck(force: true);
                }

                float rx = inRect.xMax - 110f;
                if (Widgets.ButtonText(new Rect(rx, btnY, 110f, 30f), TM_WorkshopUpdateMonitor.Tr("TM_WorkshopUpdate_CloseBtn", "Close")))
                {
                    Close();
                }

                if (anyUpdate)
                {
                    rx -= 154f;
                    if (Widgets.ButtonText(new Rect(rx, btnY, 148f, 30f), TM_WorkshopUpdateMonitor.Tr("TM_WorkshopUpdate_SkipVersionBtn", "Skip This Update")))
                    {
                        TM_WorkshopUpdateMonitor.DismissCurrentUpdate();
                        Close();
                    }

                    rx -= 154f;
                    if (Widgets.ButtonText(new Rect(rx, btnY, 148f, 30f), TM_WorkshopUpdateMonitor.Tr("TM_WorkshopUpdate_RemindLaterBtn", "Remind Later")))
                    {
                        TM_WorkshopUpdateMonitor.RemindLater();
                        Close();
                    }
                }
            }
            finally
            {
                Text.Font = prevFont;
                Text.Anchor = prevAnchor;
                GUI.color = prevColor;
            }
        }

        private static string BuildCombinedChangelogText(List<TrackedModStatus> snapshot)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < snapshot.Count; i++)
            {
                var m = snapshot[i];
                if (!m.IsActive && (m.Changelog == null || m.Changelog.Count == 0))
                    continue;
                if (m.Changelog == null || m.Changelog.Count == 0)
                    continue;

                if (sb.Length > 0) sb.AppendLine();
                sb.AppendLine($"<color=#ffd464><b>{m.DisplayName}</b></color>");
                for (int c = 0; c < m.Changelog.Count; c++)
                {
                    var item = m.Changelog[c];
                    string ver = !string.IsNullOrWhiteSpace(item.Version) ? $"v{item.Version}" : "Update";
                    string dt = !string.IsNullOrWhiteSpace(item.Date) ? $" ({item.Date})" : string.Empty;
                    sb.AppendLine($"• <color=#9fd8ff>{ver}{dt}</color>: {item.Note}");
                }
            }

            if (sb.Length == 0)
                return TM_WorkshopUpdateMonitor.Tr("TM_WorkshopUpdate_NoChangelogLoaded", "No release notes cached yet. Click 'Check Updates' or 'Steam Workshop' to view the latest Workshop Change Notes.");
            return sb.ToString().TrimEnd();
        }
    }

    [HarmonyPatch(typeof(MainMenuDrawer), nameof(MainMenuDrawer.MainMenuOnGUI))]
    internal static class Patch_MainMenuDrawer_WorkshopUpdateCheck
    {
        internal static void Postfix()
        {
            try
            {
                TM_WorkshopUpdateMonitor.NotifyMainMenuOnGUI();
            }
            catch
            {
            }
        }
    }
}
