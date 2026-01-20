namespace WcsEngine.Core;

using System.Collections.Generic;
using WcsEngine.Data;
using WcsEngine.Gameplay;
using WcsEngine.Balance;
using WcsEngine.Persistence;
using WcsEngine.Combat;
using WcsEngine.UI;
using WcsEngine.Content;
using WcsEngine.Network;
using WcsEngine.Security;
using WcsEngine.Development;
using WcsEngine.Analytics;
using WcsEngine.Community;
using WcsEngine.Economy;
using WcsEngine.LiveOps;

public class WcsEngine
{
    private readonly Dictionary<ulong, WcsPlayer> _players = new();
    private readonly Dictionary<string, IRace> _races = new();
    private IWcsStorage? _storage;
    private DamagePipeline _damagePipeline;
    private HudManager _hudManager;
    private ContentManager? _contentManager;
    private ServerManager? _serverManager;
    private SecurityManager? _securityManager;
    private DevelopmentManager? _developmentManager;
    private AnalyticsManager? _analyticsManager;
    private CommunityManager? _communityManager;
    private MonetizationManager? _monetizationManager;
    private LiveOpsManager? _liveOpsManager;

    public EventBus Events { get; } = new();
    public BalanceProvider Balance { get; } = new();
    public DamagePipeline Combat => _damagePipeline;
    public HudManager UI => _hudManager;
    public ContentManager? Content => _contentManager;
    public ServerManager? Network => _serverManager;
    public SecurityManager? Security => _securityManager;
    public DevelopmentManager? Development => _developmentManager;
    public AnalyticsManager? Analytics => _analyticsManager;
    public CommunityManager? Community => _communityManager;
    public MonetizationManager? Economy => _monetizationManager;
    public LiveOpsManager? LiveOps => _liveOpsManager;

    public WcsEngine()
    {
        _damagePipeline = new DamagePipeline(Balance);
        _hudManager = new HudManager(Balance, Events);
    }

    public void SetStorage(IWcsStorage storage)
    {
        _storage = storage;
    }

    public void SetContentManager(ContentManager contentManager)
    {
        _contentManager = contentManager;
        _contentManager.OnContentChanged += OnContentChanged;
    }

    public void SetServerManager(ServerManager serverManager)
    {
        _serverManager = serverManager;
    }

    public void SetSecurityManager(SecurityManager securityManager)
    {
        _securityManager = securityManager;
    }

    public void SetDevelopmentManager(DevelopmentManager developmentManager)
    {
        _developmentManager = developmentManager;
    }

    public void SetAnalyticsManager(AnalyticsManager analyticsManager)
    {
        _analyticsManager = analyticsManager;
    }

    public void SetCommunityManager(CommunityManager communityManager)
    {
        _communityManager = communityManager;
    }

    public void SetMonetizationManager(MonetizationManager monetizationManager)
    {
        _monetizationManager = monetizationManager;
    }

    public void SetLiveOpsManager(LiveOpsManager liveOpsManager)
    {
        _liveOpsManager = liveOpsManager;
    }

    public void RegisterRace(IRace race)
    {
        _races[race.Id] = race;
        Console.WriteLine($"[WCS] Registered race: {race.Name} ({race.Id})");
    }

    public async Task<WcsPlayer> ConnectPlayerAsync(ulong steamId)
    {
        WcsPlayer player;

        if (_storage != null)
        {
            var playerData = await _storage.LoadPlayerOrCreateAsync(steamId.ToString());
            player = SqliteStorage.ToWcsPlayer(playerData);

            await _storage.LogPlayerEventAsync(steamId.ToString(), "player_connect", $"Player connected to server");
        }
        else
        {
            player = new WcsPlayer { SteamId = steamId };
        }

        _players[steamId] = player;
        _hudManager.RegisterPlayer(player);
        _analyticsManager?.TrackPlayerConnection(steamId, "Unknown");

        Console.WriteLine($"[WCS] Player connected: {steamId} (Level {player.Level}, XP {player.XP})");
        return player;
    }

    public WcsPlayer ConnectPlayer(ulong steamId)
    {
        return ConnectPlayerAsync(steamId).Result;
    }

    public WcsPlayer? GetPlayer(ulong steamId)
    {
        return _players.GetValueOrDefault(steamId);
    }

    public bool LevelUpSkill(ulong steamId, string skillId)
    {
        if (!_players.TryGetValue(steamId, out var player))
            return false;

        if (!_races.TryGetValue(player.RaceId, out var race))
            return false;

        var skill = race.Skills.FirstOrDefault(s => s.Id == skillId);
        if (skill == null)
            return false;

        var currentLevel = player.GetSkillLevel(skillId);
        if (!skill.CanLevelUp(player, currentLevel))
            return false;

        player.UpgradeSkill(skillId);
        skill.OnLevelUp(player, currentLevel + 1);

        Events.Publish(new SkillLevelUpEvent
        {
            PlayerId = steamId,
            SkillId = skillId,
            SkillName = skill.Name,
            OldLevel = currentLevel,
            NewLevel = currentLevel + 1
        });

        _analyticsManager?.TrackSkillUsage(steamId, skillId, currentLevel + 1);

        return true;
    }

    public bool ActivateUltimate(ulong steamId)
    {
        if (_securityManager != null && !_securityManager.ValidateCommand(steamId, "ultimate"))
            return false;

        if (!_players.TryGetValue(steamId, out var player))
            return false;

        if (!_races.TryGetValue(player.RaceId, out var race))
            return false;

        var activeSkill = race.Skills.FirstOrDefault(s => s.IsActiveSkill && s.CanActivate(player));
        if (activeSkill == null)
            return false;

        activeSkill.Activate(player);
        _analyticsManager?.TrackSkillUsage(steamId, activeSkill.Id, player.GetSkillLevel(activeSkill.Id));

        return true;
    }

    public async Task SavePlayerAsync(ulong steamId)
    {
        if (_storage == null || !_players.TryGetValue(steamId, out var player))
            return;

        var playerData = SqliteStorage.FromWcsPlayer(player);
        await _storage.SavePlayerAsync(playerData);
    }

    public async Task SaveAllPlayersAsync()
    {
        if (_storage == null) return;

        var playerDataList = _players.Values.Select(SqliteStorage.FromWcsPlayer);
        await _storage.SavePlayersAsync(playerDataList);
    }

    public async Task DisconnectPlayerAsync(ulong steamId)
    {
        if (_players.TryGetValue(steamId, out var player))
        {
            if (_storage != null)
            {
                var playerData = SqliteStorage.FromWcsPlayer(player);
                await _storage.SavePlayerAsync(playerData);
                await _storage.LogPlayerEventAsync(steamId.ToString(), "player_disconnect", "Player disconnected from server");
            }

            _players.Remove(steamId);
            _hudManager.UnregisterPlayer(steamId);
            _analyticsManager?.TrackPlayerDisconnection(steamId);

            Console.WriteLine($"[WCS] Player disconnected and saved: {steamId}");
        }
    }

    public void PlayerSpawn(ulong steamId)
    {
        if (!_players.TryGetValue(steamId, out var p)) return;

        if (_races.TryGetValue(p.RaceId, out var race))
        {
            foreach (var skill in race.Skills)
            {
                var skillLevel = p.GetSkillLevel(skill.Id);
                skill.OnSpawn(p, skillLevel);
            }
        }
    }

    public void PlayerKill(ulong killerId, ulong victimId)
    {
        if (!_players.TryGetValue(killerId, out var killer)) return;
        if (!_players.TryGetValue(victimId, out var victim)) return;

        var damageContext = _damagePipeline.ProcessDamage(100f, killer, victim, DamageType.Bullet, "weapon");
        Console.WriteLine($"[WCS] Kill processed through combat system: {damageContext.GetSummary()}");

        if (_races.TryGetValue(killer.RaceId, out var killerRace))
        {
            foreach (var skill in killerRace.Skills)
            {
                var skillLevel = killer.GetSkillLevel(skill.Id);
                skill.OnKill(killer, victim, skillLevel);
            }
        }

        if (_races.TryGetValue(victim.RaceId, out var victimRace))
        {
            foreach (var skill in victimRace.Skills)
            {
                var skillLevel = victim.GetSkillLevel(skill.Id);
                skill.OnDeath(victim, skillLevel);
            }
        }
    }

    public void SetPlayerRace(ulong steamId, string raceId)
    {
        if (!_players.TryGetValue(steamId, out var player))
            return;

        if (!_races.ContainsKey(raceId))
            return;

        var oldRaceId = player.RaceId;
        player.RaceId = raceId;

        Events.Publish(new RaceChangedEvent
        {
            PlayerId = steamId,
            OldRaceId = oldRaceId,
            NewRaceId = raceId,
            OldRaceName = Balance.GetString($"races.{oldRaceId}.name", oldRaceId),
            NewRaceName = Balance.GetString($"races.{raceId}.name", raceId)
        });

        _analyticsManager?.TrackRaceChange(steamId, oldRaceId, raceId);

        _ = Task.Run(async () =>
        {
            if (_storage != null)
            {
                var playerData = SqliteStorage.FromWcsPlayer(player);
                await _storage.SavePlayerAsync(playerData);
                await _storage.LogPlayerEventAsync(steamId.ToString(), "race_change", raceId);
            }
        });

        Console.WriteLine($"[WCS] Player {steamId} changed race to {raceId}");
    }

    public DamageContext ProcessDamage(float damage, ulong attackerId, ulong victimId, DamageType type = DamageType.Bullet, string weapon = "")
    {
        if (!_players.TryGetValue(attackerId, out var attacker) ||
            !_players.TryGetValue(victimId, out var victim))
        {
            return new DamageContext();
        }

        return _damagePipeline.ProcessDamage(damage, attacker, victim, type, weapon);
    }

    public IEnumerable<IRace> GetAvailableRaces(int playerLevel)
    {
        return _races.Values.Where(race =>
        {
            if (race is Races.Apprentice apprentice)
                return apprentice.IsUnlockedForPlayer(playerLevel);
            if (race is Races.VoidRunner voidRunner)
                return voidRunner.IsUnlockedForPlayer(playerLevel);
            if (race is Races.DynamicRace dynamicRace)
                return dynamicRace.GetUnlockLevel() <= playerLevel;
            return true;
        });
    }

    public async Task<IEnumerable<WcsPlayerData>> GetTopPlayersAsync(string category = "xp", int count = 10)
    {
        if (_storage == null) return Enumerable.Empty<WcsPlayerData>();

        return category.ToLower() switch
        {
            "level" => await _storage.GetTopPlayersByLevelAsync(count),
            "kills" => await _storage.GetTopPlayersByKillsAsync(count),
            "credits" => await _storage.GetRichestPlayersAsync(count),
            _ => await _storage.GetTopPlayersByXpAsync(count)
        };
    }

    public async Task<Dictionary<string, object>> GetServerStatsAsync()
    {
        var stats = new Dictionary<string, object>
        {
            ["online_players"] = _players.Count,
            ["registered_races"] = _races.Count,
            ["storage_type"] = _storage != null ? "persistent" : "memory_only",
            ["combat_modifiers"] = _damagePipeline.GetStatistics(),
            ["ui_components"] = _hudManager.GetHudStatistics()
        };

        if (_analyticsManager != null)
            stats["analytics"] = _analyticsManager.GetAnalyticsSummary();
        if (_communityManager != null)
            stats["community"] = _communityManager.GetCommunityStats();
        if (_monetizationManager != null)
            stats["monetization"] = _monetizationManager.GetMonetizationStats();
        if (_securityManager != null)
            stats["security_enabled"] = true;
        if (_developmentManager != null)
            stats["development_mode"] = _developmentManager.IsDevelopmentMode;
        if (_liveOpsManager != null)
            stats["live_ops_enabled"] = true;

        return stats;
    }

    public async Task InitializeCompleteAsync(string contentPath, string configPath = "server_config.json", EnvironmentMode mode = EnvironmentMode.Production)
    {
        try
        {
            Console.WriteLine("[WCS] Initializing complete platform...");

            _developmentManager = new DevelopmentManager(this, mode);
            SetDevelopmentManager(_developmentManager);

            var dbPath = Path.Combine(contentPath, "../wcs.db");
            var connectionString = $"Data Source={dbPath}";

            _storage = new SqliteStorage(connectionString);
            await _storage.InitializeAsync();
            SetStorage(_storage);

            _balance.Load(Path.Combine(contentPath, "../balance.json"));

            _damagePipeline = new DamagePipeline(_balance);

            if (Directory.Exists(contentPath))
            {
                _contentManager = new ContentManager(_balance, contentPath);
                SetContentManager(_contentManager);
            }

            _securityManager = new SecurityManager(_balance, _storage, "wcs-server");
            SetSecurityManager(_securityManager);

            _analyticsManager = new AnalyticsManager(_balance, _storage, Events, "wcs-server");
            SetAnalyticsManager(_analyticsManager);

            _communityManager = new CommunityManager(_balance, _storage, Events, "wcs-server");
            SetCommunityManager(_communityManager);

            _monetizationManager = new MonetizationManager(_balance, _storage, Events, "wcs-server");
            SetMonetizationManager(_monetizationManager);

            _liveOpsManager = new LiveOpsManager(_balance, _storage, Events, "wcs-server");
            SetLiveOpsManager(_liveOpsManager);

            if (File.Exists(configPath))
            {
                _serverManager = new ServerManager(_balance, _storage, configPath);
                SetServerManager(_serverManager);
                await _serverManager.RegisterWithMasterServerAsync();
            }

            _hudManager = new HudManager(_balance, Events);
            RegisterDefaultRaces();

            if (mode == EnvironmentMode.Development)
            {
                RunCombatTests();
                _ = Task.Run(() => _developmentManager.RunAutomatedTests());
            }

            Console.WriteLine("[WCS] ✅ Complete WCS Platform initialized successfully!");
            Console.WriteLine("[WCS] 🎮 Ready for RPG FPS gaming!");
            Console.WriteLine($"[WCS] 🏗️ Running in {mode} mode");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[WCS] ❌ Platform initialization error: {ex.Message}");
        }
    }

    private void RegisterDefaultRaces()
    {
        RegisterRace(new Apprentice(_balance, this));
        RegisterRace(new VoidRunner(_balance, this));
    }

    public void RunCombatTests()
    {
        _damagePipeline.RunDamageTests();
    }

    private void OnContentChanged(string contentId, ContentChangeType changeType)
    {
        Console.WriteLine($"[WCS] Content changed: {contentId} ({changeType})");

        if (changeType != ContentChangeType.Removed && _contentManager != null)
        {
            var raceDefinition = _contentManager.GetContent<RaceDefinition>(contentId);
            if (raceDefinition != null)
            {
                var dynamicRace = new DynamicRace(raceDefinition, _balance, this);
                RegisterRace(dynamicRace);
                Console.WriteLine($"[WCS] Hot-reloaded race: {raceDefinition.Name}");
            }
        }
    }

    public bool ExecuteDevCommand(ulong playerId, string command, string[] args)
    {
        return _developmentManager?.ExecuteDevCommand(playerId, command, args) ?? false;
    }

    public bool ValidateCommand(ulong playerId, string command)
    {
        return _securityManager?.ValidateCommand(playerId, command) ?? true;
    }

    public async Task<GuildResult> CreateGuildAsync(ulong leaderId, string guildName, string description = "")
    {
        if (_communityManager != null)
        {
            return await _communityManager.CreateGuildAsync(leaderId, guildName, description);
        }
        return new GuildResult { Success = false, Message = "Community system not available" };
    }

    public Guild? GetPlayerGuild(ulong playerId)
    {
        return _communityManager?.GetPlayerGuild(playerId);
    }

    public async Task<PurchaseResult> PurchaseItemAsync(ulong playerId, string itemId)
    {
        if (_monetizationManager != null)
        {
            return await _monetizationManager.PurchaseItemAsync(playerId, itemId);
        }
        return new PurchaseResult { Success = false, Message = "Economy system not available" };
    }

    public void GrantCredits(ulong playerId, int amount, string reason = "")
    {
        _monetizationManager?.GrantCredits(playerId, amount, reason);
    }

    public float GetVipXpMultiplier(ulong playerId)
    {
        return _monetizationManager?.GetVipXpMultiplier(playerId) ?? 1.0f;
    }

    public IEnumerable<RaceDefinition> GetAvailableRaceDefinitions()
    {
        return _contentManager?.GetAllRaces() ?? Enumerable.Empty<RaceDefinition>();
    }

    public void ReloadAllContent()
    {
        _contentManager?.LoadAllContent();
    }

    public async Task<bool> TransferPlayerToServerAsync(ulong steamId, string targetServerId)
    {
        if (_serverManager != null)
        {
            return await _serverManager.TransferPlayerAsync(steamId.ToString(), targetServerId);
        }
        return false;
    }

    public async Task<GlobalLeaderboard> GetGlobalLeaderboardAsync(LeaderboardType type = LeaderboardType.XP)
    {
        if (_serverManager != null)
        {
            return await _serverManager.GetGlobalLeaderboardAsync(type);
        }

        var entries = new List<LeaderboardEntry>();
        if (_storage != null)
        {
            var players = type switch
            {
                LeaderboardType.Level => await _storage.GetTopPlayersByLevelAsync(10),
                LeaderboardType.Kills => await _storage.GetTopPlayersByKillsAsync(10),
                _ => await _storage.GetTopPlayersByXpAsync(10)
            };

            entries = players.Select((p, i) => new LeaderboardEntry
            {
                Rank = i + 1,
                SteamId = p.SteamId,
                ServerName = "Local",
                Value = type switch
                {
                    LeaderboardType.Level => p.Level,
                    LeaderboardType.Kills => p.Kills,
                    _ => p.XP
                },
                RaceId = p.RaceId,
                LastSeen = p.LastSeen
            }).ToList();
        }

        return new GlobalLeaderboard
        {
            Type = type,
            GeneratedAt = DateTime.UtcNow,
            Entries = entries,
            IsLocal = true
        };
    }

    public async Task StartSeasonAsync(int seasonNumber, TimeSpan duration)
    {
        if (_serverManager != null)
        {
            await _serverManager.StartSeasonAsync(seasonNumber, duration);
        }
    }

    public void UpdatePlayerHud(ulong steamId)
    {
        if (_players.TryGetValue(steamId, out var player))
        {
            _hudManager.UpdateHud(player);
        }
    }

    public void ShowNotification(ulong steamId, string title, string message, NotificationType type = NotificationType.Info, float duration = 3.0f)
    {
        _hudManager.ShowNotification(steamId, title, message, type, duration);
    }

    public void ShowCombatText(ulong steamId, string text, CombatTextType type, float value = 0, string color = "#FFFFFF")
    {
        _hudManager.ShowCombatText(steamId, text, type, value, color);
    }

    public void SetHudVisibility(ulong steamId, bool visible)
    {
        _hudManager.SetHudVisibility(steamId, visible);
    }

    public async Task<Dictionary<string, object>> GetCompleteStatsAsync()
    {
        var stats = await GetServerStatsAsync();
        stats["platform_version"] = "1.0.0";
        stats["build_timestamp"] = DateTime.UtcNow;
        return stats;
    }

    // LiveOps methods
    public bool ExecuteLiveOpsCommand(string command, string[] args, string adminId = "console")
    {
        return _liveOpsManager?.ExecuteLiveCommand(command, args, adminId) ?? false;
    }

    public float GetGlobalModifier(string name, float defaultValue = 1.0f)
    {
        return _liveOpsManager?.GetGlobalModifier(name, defaultValue) ?? defaultValue;
    }

    public bool GetLiveOpsFeatureFlag(string feature, bool defaultValue = true)
    {
        return _liveOpsManager?.GetFeatureFlag(feature, defaultValue) ?? defaultValue;
    }

    public LiveOpsStatus GetLiveOpsStatus()
    {
        return _liveOpsManager?.GetStatus() ?? new LiveOpsStatus();
    }
}
