

namespace WcsCs2Adapter;

public class Plugin : BasePlugin
{
    public override string ModuleName => "War3ft Complete RPG System";
    public override string ModuleVersion => "2.0.0";

    private WcsEngine.Core.WcsEngine? _engine;
    private ILogger<Plugin>? _logger;
    private bool _initialized = false;

    public override void Load(bool hotReload)
    {
        _logger = Logger;
        _logger.LogInformation("[WCS] War3ft RPG System v2.0.0 loading...");

        try
        {
            // Initialize the complete WCS engine
            InitializeWCSEngine();

            // Register event handlers
            RegisterEventHandlers();

            // Register commands
            RegisterCommands();

            _initialized = true;
            _logger.LogInformation("[WCS] ✅ Complete WCS Platform initialized successfully!");
            _logger.LogInformation("[WCS] 🎮 Ready for RPG FPS gaming with live operations!");
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "[WCS] ❌ Failed to initialize WCS Platform");
            throw;
        }
    }

    public override void Unload(bool hotReload)
    {
        _logger?.LogInformation("[WCS] War3ft RPG System unloading...");

        // Auto-save all players on shutdown
        _ = Task.Run(async () =>
        {
            try
            {
                if (_engine != null)
                {
                    await _engine.SaveAllPlayersAsync();
                    _logger?.LogInformation("[WCS] All player progress saved on shutdown");
                }
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "[WCS] Failed to save players on shutdown");
            }
        });
    }

    private void InitializeWCSEngine()
    {
        var contentPath = Path.Combine(ModuleDirectory, "content");
        var configPath = Path.Combine(ModuleDirectory, "server_config.json");

        // Determine mode from environment or config
        var mode = Environment.GetEnvironmentVariable("WCS_MODE") == "development"
            ? EnvironmentMode.Development
            : EnvironmentMode.Production;

        _engine = new WcsEngine.Core.WcsEngine();

        // Initialize complete platform asynchronously
        Task.Run(async () =>
        {
            await _engine.InitializeCompleteAsync(contentPath, configPath, mode);
        }).Wait();
    }

    private void RegisterEventHandlers()
    {
        RegisterListener<Listeners.OnClientConnect>(OnClientConnect);
        RegisterListener<Listeners.OnClientDisconnect>(OnClientDisconnect);
        RegisterListener<Listeners.OnClientPutInServer>(OnClientPutInServer);
        RegisterListener<Listeners.OnMapStart>(OnMapStart);
    }

    private void RegisterCommands()
    {
        // Core WCS commands
        AddCommand("css_wcs", "Show WCS main menu", OnWcsCommand);
        AddCommand("css_race", "Change race", OnRaceCommand);
        AddCommand("css_skills", "Show skills menu", OnSkillsCommand);
        AddCommand("css_skillup", "Level up a skill", OnSkillUpCommand);
        AddCommand("css_ult", "Activate ultimate ability", OnUltimateCommand);
        AddCommand("css_stats", "Show detailed stats", OnStatsCommand);
        AddCommand("css_save", "Manually save progress", OnSaveCommand);

        // Community commands
        AddCommand("css_guild", "Guild management", OnGuildCommand);
        AddCommand("css_party", "Party management", OnPartyCommand);

        // Economy commands
        AddCommand("css_store", "Open store", OnStoreCommand);
        AddCommand("css_buy", "Buy item", OnBuyCommand);
        AddCommand("css_vip", "VIP status", OnVipCommand);
        AddCommand("css_daily", "Claim daily bonus", OnDailyCommand);

        // Leaderboard commands
        AddCommand("css_top", "Show leaderboards", OnTopCommand);
        AddCommand("css_global", "Global leaderboards", OnGlobalCommand);

        // LiveOps commands (admin)
        AddCommand("css_live", "Live operations (admin)", OnLiveCommand);
        AddCommand("css_admin", "Admin commands", OnAdminCommand);

        // Dev commands (development mode only)
        if (_engine?.Development?.IsDevelopmentMode == true)
        {
            AddCommand("css_dev", "Development commands", OnDevCommand);
        }

        _logger?.LogInformation("[WCS] All commands registered successfully");
    }

    // Event Handlers
    private void OnClientConnect(int slot, string name, string ip)
    {
        var player = Utilities.GetPlayerFromSlot(slot);
        if (player == null || !player.IsValid) return;

        _ = Task.Run(async () =>
        {
            try
            {
                if (_engine != null)
                {
                    var wcsPlayer = await _engine.ConnectPlayerAsync(player.SteamID);
                    player.PrintToChat($"[WCS] Welcome {name}! Level {wcsPlayer.Level}, XP {wcsPlayer.XP}");

                    // Show initial guide in dev mode
                    if (_engine.Development?.IsDevelopmentMode == true)
                    {
                        player.PrintToChat("[WCS] Dev mode: Use !dev give_xp <amount> for testing");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, $"[WCS] Error connecting player {name}");
                player.PrintToChat("[WCS] Error loading your progress. Please reconnect.");
            }
        });
    }

    private void OnClientDisconnect(int slot)
    {
        var player = Utilities.GetPlayerFromSlot(slot);
        if (player == null || !player.IsValid) return;

        _ = Task.Run(async () =>
        {
            try
            {
                if (_engine != null)
                {
                    await _engine.DisconnectPlayerAsync(player.SteamID);
                }
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, $"[WCS] Error disconnecting player {player.PlayerName}");
            }
        });
    }

    private void OnClientPutInServer(int slot)
    {
        var player = Utilities.GetPlayerFromSlot(slot);
        if (player == null || !player.IsValid) return;

        if (_engine != null)
        {
            _engine.PlayerSpawn(player.SteamID);
        }
    }

    private void OnMapStart(string mapName)
    {
        _logger?.LogInformation($"[WCS] Map started: {mapName}");

        // Any map-specific initialization can go here
        if (_engine?.LiveOps != null)
        {
            // Check for maintenance mode
            if (_engine.LiveOps.IsMaintenanceMode)
            {
                Server.PrintToChatAll($"[WCS] ⚠️ {_engine.LiveOps.MaintenanceMessage}");
            }
        }
    }

    // Command Handlers
    private void OnWcsCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (player == null || !player.IsValid || _engine == null) return;

        var wcsPlayer = _engine.GetPlayer(player.SteamID);
        if (wcsPlayer == null) return;

        player.PrintToChat($"[WCS] ===== WAR3FT RPG SYSTEM =====");
        player.PrintToChat($"[WCS] Level: {wcsPlayer.Level} | XP: {wcsPlayer.XP}");
        player.PrintToChat($"[WCS] Race: {wcsPlayer.RaceId} | Skill Points: {wcsPlayer.AvailableSkillPoints}");
        player.PrintToChat($"[WCS] K/D: {wcsPlayer.GetKDRatio():F2} | Playtime: {wcsPlayer.TotalPlaytime.TotalHours:F1}h");

        if (_engine.Economy != null)
        {
            var credits = _engine.Economy.GetPlayerCredits(wcsPlayer.SteamId);
            player.PrintToChat($"[WCS] Credits: {credits}");

            var vipStatus = _engine.Economy.GetPlayerVipStatus(wcsPlayer.SteamId);
            if (vipStatus != null)
            {
                player.PrintToChat($"[WCS] VIP: {vipStatus.Tier} (XP +{(vipStatus.XpMultiplier - 1) * 100:F0}%)");
            }
        }

        if (_engine.Community != null)
        {
            var guild = _engine.Community.GetPlayerGuild(wcsPlayer.SteamId);
            if (guild != null)
            {
                player.PrintToChat($"[WCS] Guild: {guild.Name} (Level {guild.Level})");
            }
        }

        player.PrintToChat($"[WCS] Use !race, !skills, !store, !guild for management");
    }

    private void OnRaceCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (player == null || !player.IsValid || _engine == null) return;

        var wcsPlayer = _engine.GetPlayer(player.SteamID);
        if (wcsPlayer == null) return;

        var args = command.ArgString.Trim();
        if (string.IsNullOrEmpty(args))
        {
            // Show available races
            player.PrintToChat("[WCS] ===== AVAILABLE RACES =====");
            var availableRaces = _engine.GetAvailableRaces(wcsPlayer.Level);

            foreach (var race in availableRaces)
            {
                var raceDef = _engine.Content?.GetAllRaces().FirstOrDefault(r => r.Id == race.Id);
                var status = wcsPlayer.RaceId == race.Id ? "[CURRENT]" : "[AVAILABLE]";
                player.PrintToChat($"[WCS] {status} {race.Name} - Level {raceDef?.UnlockLevel ?? 1}+");
            }

            player.PrintToChat("[WCS] Use !race <race_id> to change race");
            return;
        }

        // Change race
        if (_engine.ValidateCommand(wcsPlayer.SteamId, "race"))
        {
            _engine.SetPlayerRace(wcsPlayer.SteamId, args);
            var newRace = _engine.GetPlayer(wcsPlayer.SteamID);
            player.PrintToChat($"[WCS] ✅ Race changed to {newRace?.RaceId}!");
        }
        else
        {
            player.PrintToChat("[WCS] ❌ Cannot change race right now (cooldown or other restriction)");
        }
    }

    private void OnSkillsCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (player == null || !player.IsValid || _engine == null) return;

        var wcsPlayer = _engine.GetPlayer(player.SteamID);
        if (wcsPlayer == null) return;

        player.PrintToChat("[WCS] ===== YOUR SKILLS =====");

        var race = _engine.GetAvailableRaces(wcsPlayer.Level).FirstOrDefault(r => r.Id == wcsPlayer.RaceId);
        if (race != null)
        {
            foreach (var skill in race.Skills)
            {
                var level = wcsPlayer.GetSkillLevel(skill.Id);
                var canLevel = skill.CanLevelUp(wcsPlayer, level);
                var status = canLevel ? "[UPGRADEABLE]" : "[MAXED]";
                player.PrintToChat($"[WCS] {skill.Name}: Level {level}/{skill.MaxLevel} {status}");
            }
        }

        player.PrintToChat($"[WCS] Skill Points: {wcsPlayer.AvailableSkillPoints}");
        if (wcsPlayer.HasSkillPoints())
        {
            player.PrintToChat("[WCS] Use !skillup <skill_id> to upgrade");
        }
    }

    private void OnSkillUpCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (player == null || !player.IsValid || _engine == null) return;

        var args = command.ArgString.Trim();
        if (string.IsNullOrEmpty(args))
        {
            player.PrintToChat("[WCS] Usage: !skillup <skill_id>");
            return;
        }

        if (_engine.LevelUpSkill(player.SteamID, args))
        {
            var skillName = _engine.Balance.GetSkillName(args);
            player.PrintToChat($"[WCS] ✅ {skillName} upgraded successfully!");
        }
        else
        {
            player.PrintToChat("[WCS] ❌ Cannot upgrade skill (insufficient points, requirements not met, or invalid skill)");
        }
    }

    private void OnUltimateCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (player == null || !player.IsValid || _engine == null) return;

        if (_engine.ActivateUltimate(player.SteamID))
        {
            player.PrintToChat("[WCS] ⚡ ULTIMATE ACTIVATED!");
        }
        else
        {
            player.PrintToChat("[WCS] ❌ Cannot activate ultimate (cooldown, no energy, or no ultimate available)");
        }
    }

    private void OnStatsCommand(CCSPlayerController? player, CommandInfo command)
    {
        OnWcsCommand(player, command); // Same as main menu for now
    }

    private void OnSaveCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (player == null || !player.IsValid || _engine == null) return;

        _ = Task.Run(async () =>
        {
            try
            {
                await _engine.SavePlayerAsync(player.SteamID);
                player.PrintToChat("[WCS] ✅ Progress saved successfully!");
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "[WCS] Failed to save player progress");
                player.PrintToChat("[WCS] ❌ Failed to save progress");
            }
        });
    }

    private void OnGuildCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (player == null || !player.IsValid || _engine?.Community == null) return;

        var args = command.ArgString.Trim().Split(' ', 2);
        var action = args[0].ToLower();

        switch (action)
        {
            case "create":
                if (args.Length > 1)
                {
                    var result = _engine.Community.CreateGuildAsync(player.SteamID, args[1]).Result;
                    player.PrintToChat($"[WCS] {result.Message}");
                }
                else
                {
                    player.PrintToChat("[WCS] Usage: !guild create <name>");
                }
                break;

            case "info":
                var guild = _engine.Community.GetPlayerGuild(player.SteamID);
                if (guild != null)
                {
                    player.PrintToChat($"[WCS] Guild: {guild.Name} (Level {guild.Level})");
                    player.PrintToChat($"[WCS] Members: {guild.Members.Count}, XP: {guild.TotalXp}");
                }
                else
                {
                    player.PrintToChat("[WCS] You are not in a guild. Use !guild create <name>");
                }
                break;

            default:
                player.PrintToChat("[WCS] Guild commands: create <name>, info");
                break;
        }
    }

    private void OnPartyCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (player == null || !player.IsValid) return;
        player.PrintToChat("[WCS] Party system coming in Phase 10!");
    }

    private void OnStoreCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (player == null || !player.IsValid || _engine?.Economy == null) return;

        player.PrintToChat("[WCS] ===== STORE =====");
        var items = _engine.Economy.GetStoreItems();

        foreach (var item in items.Take(5)) // Show first 5 items
        {
            player.PrintToChat($"[WCS] {item.Name} - {item.Price} {item.Currency}");
        }

        player.PrintToChat("[WCS] Use !buy <item_id> to purchase");
    }

    private void OnBuyCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (player == null || !player.IsValid || _engine?.Economy == null) return;

        var args = command.ArgString.Trim();
        if (string.IsNullOrEmpty(args))
        {
            player.PrintToChat("[WCS] Usage: !buy <item_id>");
            return;
        }

        _ = Task.Run(async () =>
        {
            var result = await _engine.Economy.PurchaseItemAsync(player.SteamID, args);
            player.PrintToChat($"[WCS] {result.Message}");
        });
    }

    private void OnVipCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (player == null || !player.IsValid || _engine?.Economy == null) return;

        var vip = _engine.Economy.GetPlayerVipStatus(player.SteamID);
        if (vip != null)
        {
            player.PrintToChat($"[WCS] VIP Status: {vip.Tier} (until {vip.EndDate:yyyy-MM-dd})");
            player.PrintToChat($"[WCS] XP Multiplier: {vip.XpMultiplier:F1}x");
        }
        else
        {
            player.PrintToChat("[WCS] No active VIP. Use !store to purchase VIP packages!");
        }
    }

    private void OnDailyCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (player == null || !player.IsValid || _engine?.Economy == null) return;

        _ = Task.Run(async () =>
        {
            var result = await _engine.Economy.ClaimDailyBonusAsync(player.SteamID);
            player.PrintToChat($"[WCS] {result.Message}");
        });
    }

    private void OnTopCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (player == null || !player.IsValid || _engine == null) return;

        _ = Task.Run(async () =>
        {
            var category = command.ArgString.Trim().ToLower() switch
            {
                "level" => LeaderboardType.Level,
                "kills" => LeaderboardType.Kills,
                _ => LeaderboardType.XP
            };

            var topPlayers = await _engine.GetTopPlayersAsync(category.ToString().ToLower(), 5);
            var topList = topPlayers.ToList();

            player.PrintToChat($"[WCS] ===== TOP 5 BY {category} =====");
            for (int i = 0; i < topList.Count; i++)
            {
                var p = topList[i];
                var value = category switch
                {
                    LeaderboardType.Level => p.Level.ToString(),
                    LeaderboardType.Kills => p.Kills.ToString(),
                    _ => p.XP.ToString()
                };
                player.PrintToChat($"[WCS] #{i + 1}: {p.SteamId} - {value}");
            }
        });
    }

    private void OnGlobalCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (player == null || !player.IsValid || _engine == null) return;

        _ = Task.Run(async () =>
        {
            var category = command.ArgString.Trim().ToLower() switch
            {
                "level" => LeaderboardType.Level,
                "kills" => LeaderboardType.Kills,
                _ => LeaderboardType.XP
            };

            var leaderboard = await _engine.GetGlobalLeaderboardAsync(category);

            player.PrintToChat($"[WCS] ===== GLOBAL {category} LEADERBOARD =====");
            foreach (var entry in leaderboard.Entries.Take(5))
            {
                player.PrintToChat($"[WCS] #{entry.Rank}: {entry.SteamId} - {entry.Value} ({entry.ServerName})");
            }

            if (leaderboard.IsLocal)
            {
                player.PrintToChat("[WCS] Showing local leaderboard (global unavailable)");
            }
        });
    }

    private void OnLiveCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (player == null || !player.IsValid || _engine?.LiveOps == null) return;

        // Simple admin check (in production, implement proper admin system)
        if (player.SteamID.ToString() != "76561198000000000") // Replace with actual admin IDs
        {
            player.PrintToChat("[WCS] ❌ Admin access required");
            return;
        }

        var args = command.ArgString.Trim().Split(' ', 2);
        var liveCommand = args[0];
        var parameters = args.Length > 1 ? args[1].Split(' ') : Array.Empty<string>();

        if (_engine.LiveOps.ExecuteLiveCommand(liveCommand, parameters, player.SteamID.ToString()))
        {
            player.PrintToChat($"[WCS] ✅ LiveOps command executed: {liveCommand}");
        }
        else
        {
            player.PrintToChat($"[WCS] ❌ Invalid LiveOps command: {liveCommand}");
        }
    }

    private void OnAdminCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (player == null || !player.IsValid) return;

        // Admin check
        if (player.SteamID.ToString() != "76561198000000000") // Replace with actual admin IDs
        {
            player.PrintToChat("[WCS] ❌ Admin access required");
            return;
        }

        var args = command.ArgString.Trim().Split(' ', 3);
        var action = args[0].ToLower();

        switch (action)
        {
            case "reload":
                _engine?.ReloadAllContent();
                player.PrintToChat("[WCS] ✅ Content reloaded");
                break;

            case "stats":
                _ = Task.Run(async () =>
                {
                    if (_engine != null)
                    {
                        var stats = await _engine.GetCompleteStatsAsync();
                        player.PrintToChat("[WCS] Server stats printed to console");
                        _logger?.LogInformation("Server Stats: {@Stats}", stats);
                    }
                });
                break;

            default:
                player.PrintToChat("[WCS] Admin commands: reload, stats");
                break;
        }
    }

    private void OnDevCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (player == null || !player.IsValid || _engine?.Development == null) return;
        if (!_engine.Development.IsDevelopmentMode) return;

        var args = command.ArgString.Trim().Split(' ', 2);
        var devCommand = args[0];
        var parameters = args.Length > 1 ? args[1].Split(' ') : Array.Empty<string>();

        if (_engine.Development.ExecuteDevCommand(player.SteamID, devCommand, parameters))
        {
            player.PrintToChat($"[WCS] ✅ Dev command executed: {devCommand}");
        }
        else
        {
            player.PrintToChat($"[WCS] ❌ Invalid dev command: {devCommand}");
        }
    }

    // Utility methods
    public enum LeaderboardType
    {
        XP,
        Level,
        Kills,
        Credits
    }

    public enum EnvironmentMode
    {
        Development,
        Testing,
        Staging,
        Production
    }
}
