using Dalamud.Game.Command;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Dalamud.Utility.Signatures;
using PvpStats.Managers;
using PvpStats.Managers.Game;
using PvpStats.Managers.Stats;
using PvpStats.Services;
using PvpStats.Services.DataCache;
using PvpStats.Services.Website;
using PvpStats.Settings;
using PvpStats.Types.Match;
using PvpStats.Utility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace PvpStats;

public sealed class Plugin : IDalamudPlugin {
    public string Name => "PvpStatsPlus";

    internal const string DatabaseName = "data.db";

    private const string SplashCommandName = "/pvpplus";
    private const string CCStatsCommandName = "/ccplus";
    private const string FLStatsCommandName = "/flplus";
    private const string RWStatsCommandName = "/rwplus";
    private const string DebugCommandName = "/pvpplusdebug";
    private const string ConfigCommandName = "/pvpplusconfig";
    private const string LastMatchCommandName = "/lastmatchplus";

    internal static IPluginLog Log2;

    //Dalamud services
    internal IDalamudPluginInterface PluginInterface { get; init; }
    private ICommandManager CommandManager { get; init; }
    internal IDataManager DataManager { get; init; }
    internal IClientState ClientState { get; init; }
    internal ICondition Condition { get; init; }
    internal IDutyState DutyState { get; init; }
    //internal IPartyList PartyList { get; init; }
    internal IChatGui ChatGui { get; init; }
    internal IGameGui GameGui { get; init; }
    internal IFramework Framework { get; init; }
    internal IPluginLog Log { get; init; }
    internal IAddonEventManager AddonEventManager { get; init; }
    internal IAddonLifecycle AddonLifecycle { get; init; }
    internal IObjectTable ObjectTable { get; init; }
    internal ITextureProvider TextureProvider { get; init; }
    internal IGameInteropProvider InteropProvider { get; init; }
    internal ISigScanner SigScanner { get; init; }

    internal CrystallineConflictMatchManager? CCMatchManager { get; init; }
    internal FrontlineMatchManager? FLMatchManager { get; init; }
    internal RivalWingsMatchManager? RWMatchManager { get; init; }
    internal WindowManager WindowManager { get; init; }
    internal ValidationManager Validation { get; init; }
    internal CrystallineConflictStatsManager CCStatsEngine { get; init; }
    internal FrontlineStatsManager FLStatsEngine { get; init; }
    internal RivalWingsStatsManager RWStatsEngine { get; init; }

    internal DataQueue DataQueue { get; init; }
    internal LocalizationService Localization { get; init; }
    internal IpcService Ipc { get; init; }
    internal StorageService Storage { get; init; }
    internal CCMatchCacheService CCCache { get; init; }
    internal FLMatchCacheService FLCache { get; init; }
    internal RWMatchCacheService RWCache { get; init; }
    internal GameStateService GameState { get; init; }
    internal AtkNodeService AtkNodeService { get; init; }
    internal PlayerLinkService PlayerLinksService { get; init; }
    internal WebsiteService Website { get; init; }

    public Configuration Configuration { get; init; }
    internal MemoryService Functions { get; init; }

    internal bool DebugMode { get; set; }

    public Plugin(
        IDalamudPluginInterface pluginInterface,
        ICommandManager commandManager,
        IDataManager dataManager,
        IClientState clientState,
        ICondition condition,
        IDutyState dutyState,
        IPartyList partyList,
        IChatGui chatGui,
        IGameGui gameGui,
        IFramework framework,
        IPluginLog log,
        IAddonEventManager addonEventManager,
        IAddonLifecycle addonLifecycle,
        IObjectTable objectTable,
        ITextureProvider textureProvider,
        IGameInteropProvider interopProvider,
        ISigScanner sigScanner) {
        try {
            PluginInterface = pluginInterface;
            CommandManager = commandManager;
            DataManager = dataManager;
            ClientState = clientState;
            Condition = condition;
            DutyState = dutyState;
            //PartyList = partyList;
            ChatGui = chatGui;
            GameGui = gameGui;
            Framework = framework;
            Log = log;
            Log2 = log;
            AddonEventManager = addonEventManager;
            AddonLifecycle = addonLifecycle;
            ObjectTable = objectTable;
            TextureProvider = textureProvider;
            InteropProvider = interopProvider;
            SigScanner = sigScanner;

            try {
                ImportFromOfficialPlugin();
            } catch(Exception e) {
                Log.Error(e, "Could not copy data from the official PvP Tracker.");
            }

            try {
                Configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
            } catch(Exception e) {
                Configuration = new();
                Log.Error(e, "Error in configuration setup.");
            }
            Configuration.Initialize(this);

            DataQueue = new();
            Ipc = new(this);
            Storage = new(this, $"{PluginInterface.GetPluginConfigDirectory()}\\{DatabaseName}");
            CCCache = new(this);
            FLCache = new(this);
            RWCache = new(this);
            Functions = new(this);
            GameState = new(this);
            AtkNodeService = new(this);
            PlayerLinksService = new(this);
            Localization = new(this);
            CCStatsEngine = new(this);
            FLStatsEngine = new(this);
            RWStatsEngine = new(this);
            Website = new(this);
            WindowManager = new(this);
            Validation = new(this);
            try {
                CCMatchManager = new(this);
            } catch(SignatureException e) {
                Log.Error(e, $"failed to initialize cc match manager");
            }
            try {
                FLMatchManager = new(this);
            } catch(SignatureException e) {
                Log.Error(e, $"failed to initialize fl match manager");
            }
            try {
                RWMatchManager = new(this);
            } catch(SignatureException e) {
                Log.Error(e, $"failed to initialize rw match manager");
            }

            CommandManager.AddHandler(SplashCommandName, new CommandInfo(OnSplashCommand) {
                HelpMessage = "Opens launcher window."
            });
            CommandManager.AddHandler(CCStatsCommandName, new CommandInfo(OnCCCommand) {
                HelpMessage = "Opens Crystalline Conflict tracker."
            });
            CommandManager.AddHandler(FLStatsCommandName, new CommandInfo(OnFLCommand) {
                HelpMessage = "Opens Frontline tracker."
            });
            CommandManager.AddHandler(RWStatsCommandName, new CommandInfo(OnRWCommand) {
                HelpMessage = "Opens Rival Wings tracker."
            });
            CommandManager.AddHandler(ConfigCommandName, new CommandInfo(OnConfigCommand) {
                HelpMessage = "Opens config window."
            });
            CommandManager.AddHandler(LastMatchCommandName, new CommandInfo(OnLastMatchCommand) {
                HelpMessage = "Opens match details window of last played match."
            });

#if DEBUG
            CommandManager.AddHandler(DebugCommandName, new CommandInfo(OnDebugCommand) {
                HelpMessage = "Opens debug window."
            });
#endif
            DataQueue.QueueDataOperation(Initialize);
        } catch(Exception e) {
            //remove handlers and release database if we fail to start
            Log!.Error(e, "Failed to initialize plugin constructor");
            Dispose();
            //re-throw to prevent constructor from initializing
            throw;
        }

    }

    public void Dispose() {
#if DEBUG
        Log.Debug("disposing plugin");
#endif

        CommandManager.RemoveHandler(CCStatsCommandName);
        CommandManager.RemoveHandler(FLStatsCommandName);
        CommandManager.RemoveHandler(ConfigCommandName);

        Functions?.Dispose();
        CCMatchManager?.Dispose();
        FLMatchManager?.Dispose();
        RWMatchManager?.Dispose();
        WindowManager?.Dispose();
        Website?.Dispose();
        Ipc?.Dispose();
        Storage?.Dispose();
        DataQueue?.Dispose();
        GameState?.Dispose();

        Configuration?.Save();
    }

    /// <summary>
    /// This fork keeps its own settings and match database so it can never
    /// damage the official plugin's. The first time it runs it starts from a
    /// copy of them, so existing match history is all there.
    /// </summary>
    private void ImportFromOfficialPlugin() {
        const string officialName = "PvpStats";
        var ownDirectory = PluginInterface.GetPluginConfigDirectory();
        var configRoot = System.IO.Directory.GetParent(ownDirectory)?.FullName;
        if(configRoot == null) return;
        var officialDirectory = System.IO.Path.Combine(configRoot, officialName);

        var ownDatabase = System.IO.Path.Combine(ownDirectory, DatabaseName);
        var officialDatabase = System.IO.Path.Combine(officialDirectory, DatabaseName);
        if(!System.IO.File.Exists(ownDatabase) && System.IO.File.Exists(officialDatabase)) {
            //the official plugin may have its database open right now
            static void Copy(string from, string to) {
                using var source = new System.IO.FileStream(from, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete);
                using var target = new System.IO.FileStream(to + ".importing", System.IO.FileMode.Create, System.IO.FileAccess.Write);
                source.CopyTo(target);
            }
            var officialLog = System.IO.Path.Combine(officialDirectory, "data-log.db");
            var ownLog = System.IO.Path.Combine(ownDirectory, "data-log.db");
            Copy(officialDatabase, ownDatabase);
            if(System.IO.File.Exists(officialLog)) Copy(officialLog, ownLog);
            System.IO.File.Move(ownDatabase + ".importing", ownDatabase);
            if(System.IO.File.Exists(ownLog + ".importing")) System.IO.File.Move(ownLog + ".importing", ownLog, true);
            Log.Information("Copied the match database from the official PvP Tracker.");
        }

        var ownConfig = PluginInterface.ConfigFile.FullName;
        var officialConfig = System.IO.Path.Combine(configRoot, $"{officialName}.json");
        if(!System.IO.File.Exists(ownConfig) && System.IO.File.Exists(officialConfig)) {
            //settings are saved with the assembly's name in them
            var text = System.IO.File.ReadAllText(officialConfig);
            text = System.Text.RegularExpressions.Regex.Replace(text, $@", {officialName}(?=[""\]])", $", {PluginInterface.InternalName}");
            System.IO.File.WriteAllText(ownConfig, text);
            Log.Information("Copied settings from the official PvP Tracker.");
        }
    }

    private void OnSplashCommand(string command, string args) {
        WindowManager.OpenSplashWindow();
    }

    private void OnLastMatchCommand(string command, string args) {
        Task.Run(() => {
            var lastMatchCC = CCCache.Matches.OrderByDescending(x => x.DutyStartTime).FirstOrDefault(x => x.IsCompleted && !x.IsQuarantined && !x.IsDeleted);
            var lastMatchFL = FLCache.Matches.OrderByDescending(x => x.DutyStartTime).FirstOrDefault(x => x.IsCompleted && !x.IsQuarantined && !x.IsDeleted);
            var lastMatchRW = RWCache.Matches.OrderByDescending(x => x.DutyStartTime).FirstOrDefault(x => x.IsCompleted && !x.IsQuarantined && !x.IsDeleted);
            List<PvpMatch> matches = [];
            if(lastMatchCC != null) {
                matches.Add(lastMatchCC);
            }
            if(lastMatchFL != null) {
                matches.Add(lastMatchFL);
            }
            if(lastMatchRW != null) {
                matches.Add(lastMatchRW);
            }
            var lastMatch = matches.OrderByDescending(x => x.DutyStartTime).FirstOrDefault();
            if(lastMatch != null) {
                WindowManager.OpenMatchDetailsWindow(lastMatch);
            }
        });
    }

    private void OnCCCommand(string command, string args) {
        WindowManager.OpenCCWindow();
    }

    private void OnFLCommand(string command, string args) {
        WindowManager.OpenFLWindow();
    }

    private void OnRWCommand(string command, string args) {
        WindowManager.OpenRWWindow();
    }

    private void OnConfigCommand(string command, string args) {
        WindowManager.OpenConfigWindow();
    }

#if DEBUG
    private void OnDebugCommand(string command, string args) {
        WindowManager.OpenDebugWindow();
    }
#endif

    /// <summary>
    /// Only when the plugin starts, so changing the number of days in the settings deletes nothing while it is being typed.
    /// </summary>
    private async Task DeleteOldReplays() {
        if(!(Configuration.DeleteOldReplaysCC ?? false) || Configuration.DeleteReplaysAfterDaysCC < 1) return;
        try {
            var cutoff = DateTime.UtcNow.AddDays(-Configuration.DeleteReplaysAfterDaysCC);
            var old = CCCache.Matches
                .Where(x => x.TimelineId != null && x.DutyStartTime < cutoff && !(Configuration.KeepFavoriteReplaysCC && x.IsBookmarked))
                .Select(x => x.TimelineId!)
                .ToList();
            int deleted = await Storage.DeleteCCReplays(old);
            if(deleted > 0) Log.Information($"Deleted {deleted} replays older than {Configuration.DeleteReplaysAfterDaysCC} days.");
        } catch(Exception e) {
            Log.Error(e, "Could not delete old replays");
        }
    }

    private async Task Initialize() {
        if(Configuration.EnableDBCachingCC ?? true) {
            CCCache.EnableCaching();
        }
        if(Configuration.EnableDBCachingFL ?? true) {
            FLCache.EnableCaching();
        }
        if(Configuration.EnableDBCachingRW ?? true) {
            RWCache.EnableCaching();
        }

        var lastVersion = new Version(Configuration.LastPluginVersion);
        var currentVersion = Assembly.GetExecutingAssembly().GetName().Version;

        //version update validations
        var ccValidationTask = Task.Run(async () => {
            await Validation.BulkCCUpdateValidatePlayerCount();
            if(currentVersion != lastVersion) {
                await Validation.BulkCCCheckValidatedGameVersion();
            }
            if(lastVersion < new Version(2, 4, 0, 0)) {
                await Validation.BulkUpdateCCMatchTypes();
            }
            if(lastVersion < new Version(2, 5, 3, 0)) {
                await Validation.SetCrystallineConflictMatchFlags();
            }
        });

        var flValidationTask = Task.Run(async () => {
            if(lastVersion < new Version(2, 5, 2, 0)) {
                await Validation.ClearFrontlinePreProcessedData();
            }
            if(lastVersion < new Version(2, 5, 3, 0)) {
                await Validation.SetFrontlineMatchFlags();
            }
        });

        var rwValidationTask = Task.Run(async () => {
            if(lastVersion < new Version(2, 5, 3, 0)) {
                await Validation.SetRivalWingsMatchFlags();
            }
        });

        await Task.WhenAll(ccValidationTask, flValidationTask, rwValidationTask);

        await DeleteOldReplays();

        await WindowManager.RefreshAll();
        Configuration.LastPluginVersion = currentVersion?.ToString() ?? "0.0.0.0";
        Configuration.Save();
        Website.SendNew();
        if(Website.HasQuestion) {
            WindowManager.OpenShareWindow();
        }
        Log2.Information("PvP Tracker initialized.");
    }
}
