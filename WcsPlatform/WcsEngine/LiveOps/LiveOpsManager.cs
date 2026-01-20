using System.Collections.Concurrent;
using System.Text.Json;
using WcsEngine.Data;
using WcsEngine.Balance;
using WcsEngine.Core;
using WcsEngine.Persistence;

namespace WcsEngine.LiveOps;

public class LiveOpsManager
{
    private readonly BalanceProvider _balance;
    private readonly IWcsStorage? _storage;
    private readonly EventBus _eventBus;
    private readonly string _serverId;

    // Live configuration
    private LiveOpsConfig _config;
    private readonly string _configPath;
    private readonly FileSystemWatcher _configWatcher;

    // Active modifiers and events
    private readonly ConcurrentDictionary<string, GlobalModifier> _activeModifiers = new();
    private readonly ConcurrentDictionary<string, LiveEvent> _activeEvents = new();
    private readonly ConcurrentDictionary<string, EmergencyFix> _emergencyFixes = new();

    // Timers and scheduling
    private readonly Timer _eventUpdateTimer;
    private readonly Timer _schedulerTimer;

    // Remote control
    private readonly ConcurrentQueue<LiveOpsCommand> _commandQueue = new();

    public LiveOpsManager(BalanceProvider balance, IWcsStorage? storage, EventBus eventBus, string serverId, string configPath = "live_ops.json")
    {
        _balance = balance;
        _storage = storage;
        _eventBus = eventBus;
        _serverId = serverId;
        _configPath = configPath;

        // Load initial configuration
        LoadConfiguration();

        // Set up file watcher for hot-reload
        var directory = Path.GetDirectoryName(_configPath) ?? ".";
        _configWatcher = new FileSystemWatcher(directory, Path.GetFileName(_configPath))
        {
            EnableRaisingEvents = true
        };
        _configWatcher.Changed += OnConfigurationChanged;
        _configWatcher.Created += OnConfigurationChanged;

        // Update events every 30 seconds
        _eventUpdateTimer = new Timer(UpdateEvents, null, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));

        // Process scheduler every minute
        _schedulerTimer = new Timer(ProcessScheduler, null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));

        Console.WriteLine($"[LiveOps] Live Operations Manager initialized for server {serverId}");
    }

    private void LoadConfiguration()
    {
        try
        {
            if (File.Exists(_configPath))
            {
                var json = File.ReadAllText(_configPath);
                _config = JsonSerializer.Deserialize<LiveOpsConfig>(json) ?? CreateDefaultConfig();
            }
            else
            {
                _config = CreateDefaultConfig();
                SaveConfiguration();
            }

            ApplyConfiguration();
            Console.WriteLine("[LiveOps] Configuration loaded successfully");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[LiveOps] Failed to load configuration: {ex.Message}");
            _config = CreateDefaultConfig();
        }
    }

    private LiveOpsConfig CreateDefaultConfig()
    {
        return new LiveOpsConfig
        {
            GlobalModifiers = new Dictionary<string, float>
            {
                ["xpMultiplier"] = 1.0f,
                ["damageMultiplier"] = 1.0f,
                ["cooldownMultiplier"] = 1.0f,
                ["energyRegenMultiplier"] = 1.0f,
                ["skillPointMultiplier"] = 1.0f
            },
            Events = new Dictionary<string, LiveEventConfig>
            {
                ["double_xp_weekend"] = new LiveEventConfig
                {
                    Name = "Double XP Weekend",
                    Description = "All players gain double XP!",
                    Enabled = false,
                    StartTime = "18:00",
                    EndTime = "23:59",
                    DaysOfWeek = new[] { 5, 6, 0 }, // Friday, Saturday, Sunday
                    Modifiers = new Dictionary<string, float>
                    {
                        ["xpMultiplier"] = 2.0f
                    }
                },
                ["blood_night"] = new LiveEventConfig
                {
                    Name = "Blood Night",
                    Description = "Increased damage and chaos!",
                    Enabled = false,
                    StartTime = "20:00",
                    EndTime = "23:00",
                    DaysOfWeek = new[] { 5 }, // Friday
                    Modifiers = new Dictionary<string, float>
                    {
                        ["damageMultiplier"] = 1.5f,
                        ["cooldownMultiplier"] = 0.7f
                    }
                },
                ["skill_rush"] = new LiveEventConfig
                {
                    Name = "Skill Rush Hour",
                    Description = "Reduced cooldowns and faster energy regen!",
                    Enabled = false,
                    StartTime = "19:00",
                    EndTime = "21:00",
                    DaysOfWeek = new[] { 1, 2, 3, 4 }, // Weekdays
                    Modifiers = new Dictionary<string, float>
                    {
                        ["cooldownMultiplier"] = 0.5f,
                        ["energyRegenMultiplier"] = 2.0f
                    }
                }
            },
            EmergencyFixes = new Dictionary<string, EmergencyFixConfig>(),
            FeatureFlags = new Dictionary<string, bool>
            {
                ["enableNewRaces"] = true,
                ["enablePvP"] = true,
                ["enableGuilds"] = true,
                ["enableMonetization"] = true,
                ["enableSeasonalEvents"] = true
            },
            MaintenanceMode = false,
            MaintenanceMessage = "Server is under maintenance. Please try again later."
        };
    }

    private void SaveConfiguration()
    {
        try
        {
            var json = JsonSerializer.Serialize(_config, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_configPath, json);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[LiveOps] Failed to save configuration: {ex.Message}");
        }
    }

    private void OnConfigurationChanged(object sender, FileSystemEventArgs e)
    {
        // Debounce file changes
        Task.Delay(1000).ContinueWith(_ =>
        {
            try
            {
                LoadConfiguration();
                Console.WriteLine("[LiveOps] Configuration hot-reloaded");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[LiveOps] Error hot-reloading configuration: {ex.Message}");
            }
        });
    }

    private void ApplyConfiguration()
    {
        // Apply global modifiers
        foreach (var modifier in _config.GlobalModifiers)
        {
            _activeModifiers[modifier.Key] = new GlobalModifier
            {
                Id = modifier.Key,
                Name = modifier.Key,
                Value = modifier.Value,
                Source = "global_config",
                AppliedAt = DateTime.UtcNow
            };
        }

        // Activate enabled events
        foreach (var eventConfig in _config.Events.Where(e => e.Value.Enabled))
        {
            ActivateEvent(eventConfig.Key, eventConfig.Value);
        }

        // Apply emergency fixes
        foreach (var fix in _config.EmergencyFixes.Where(f => f.Value.Enabled))
        {
            ApplyEmergencyFix(fix.Key, fix.Value);
        }
    }

    public void ActivateEvent(string eventId, LiveEventConfig eventConfig)
    {
        var liveEvent = new LiveEvent
        {
            Id = eventId,
            Name = eventConfig.Name,
            Description = eventConfig.Description,
            StartTime = ParseTime(eventConfig.StartTime),
            EndTime = ParseTime(eventConfig.EndTime),
            DaysOfWeek = eventConfig.DaysOfWeek?.ToList() ?? new List<int>(),
            Modifiers = eventConfig.Modifiers,
            ActivatedAt = DateTime.UtcNow,
            IsActive = IsEventCurrentlyActive(eventConfig)
        };

        _activeEvents[eventId] = liveEvent;

        if (liveEvent.IsActive)
        {
            ApplyEventModifiers(liveEvent);
        }

        _eventBus.Publish(new LiveEventActivatedEvent
        {
            EventId = eventId,
            EventName = eventConfig.Name,
            IsCurrentlyActive = liveEvent.IsActive
        });

        Console.WriteLine($"[LiveOps] Activated event: {eventConfig.Name} (Currently active: {liveEvent.IsActive})");
    }

    public void DeactivateEvent(string eventId)
    {
        if (_activeEvents.TryRemove(eventId, out var liveEvent))
        {
            RemoveEventModifiers(liveEvent);

            _eventBus.Publish(new LiveEventDeactivatedEvent
            {
                EventId = eventId,
                EventName = liveEvent.Name
            });

            Console.WriteLine($"[LiveOps] Deactivated event: {liveEvent.Name}");
        }
    }

    public void ApplyEmergencyFix(string fixId, EmergencyFixConfig fixConfig)
    {
        var fix = new EmergencyFix
        {
            Id = fixId,
            Name = fixConfig.Name,
            Description = fixConfig.Description,
            FixType = fixConfig.FixType,
            Parameters = fixConfig.Parameters,
            AppliedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.Add(fixConfig.Duration)
        };

        _emergencyFixes[fixId] = fix;

        // Execute the fix based on type
        ExecuteEmergencyFix(fix);

        _eventBus.Publish(new EmergencyFixAppliedEvent
        {
            FixId = fixId,
            FixName = fixConfig.Name,
            ExpiresAt = fix.ExpiresAt
        });

        Console.WriteLine($"[LiveOps] Applied emergency fix: {fixConfig.Name}");
    }

    private void ExecuteEmergencyFix(EmergencyFix fix)
    {
        switch (fix.FixType.ToLower())
        {
            case "disable_skill":
                if (fix.Parameters.TryGetValue("skill_id", out var skillId))
                {
                    DisableSkill(skillId.ToString() ?? "");
                }
                break;

            case "modify_balance":
                if (fix.Parameters.TryGetValue("property", out var property) &&
                    fix.Parameters.TryGetValue("multiplier", out var multiplier))
                {
                    ApplyBalanceModifier(property.ToString() ?? "", Convert.ToSingle(multiplier));
                }
                break;

            case "force_disconnect":
                if (fix.Parameters.TryGetValue("player_id", out var playerId))
                {
                    ForceDisconnectPlayer(Convert.ToUInt64(playerId));
                }
                break;

            case "emergency_maintenance":
                EnableMaintenanceMode(fix.Parameters.GetValueOrDefault("message", "Emergency maintenance in progress").ToString() ?? "");
                break;
        }
    }

    public bool ExecuteLiveCommand(string command, string[] args, string adminId = "console")
    {
        var liveCommand = new LiveOpsCommand
        {
            Id = Guid.NewGuid().ToString(),
            Command = command,
            Arguments = args,
            AdminId = adminId,
            Timestamp = DateTime.UtcNow
        };

        _commandQueue.Enqueue(liveCommand);

        // Process command immediately
        return ProcessLiveCommand(liveCommand);
    }

    private bool ProcessLiveCommand(LiveOpsCommand command)
    {
        try
        {
            switch (command.Command.ToLower())
            {
                case "reload":
                    LoadConfiguration();
                    Console.WriteLine($"[LiveOps] Configuration reloaded by {command.AdminId}");
                    return true;

                case "event":
                    return HandleEventCommand(command.Arguments, command.AdminId);

                case "modifier":
                    return HandleModifierCommand(command.Arguments, command.AdminId);

                case "maintenance":
                    return HandleMaintenanceCommand(command.Arguments, command.AdminId);

                case "fix":
                    return HandleEmergencyFixCommand(command.Arguments, command.AdminId);

                case "feature":
                    return HandleFeatureFlagCommand(command.Arguments, command.AdminId);

                default:
                    Console.WriteLine($"[LiveOps] Unknown command: {command.Command}");
                    return false;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[LiveOps] Error executing command {command.Command}: {ex.Message}");
            return false;
        }
    }

    private bool HandleEventCommand(string[] args, string adminId)
    {
        if (args.Length < 2) return false;

        var eventId = args[0];
        var action = args[1].ToLower();

        switch (action)
        {
            case "on":
            case "enable":
                if (_config.Events.TryGetValue(eventId, out var eventConfig))
                {
                    eventConfig.Enabled = true;
                    ActivateEvent(eventId, eventConfig);
                    SaveConfiguration();
                    Console.WriteLine($"[LiveOps] Event {eventId} enabled by {adminId}");
                    return true;
                }
                break;

            case "off":
            case "disable":
                DeactivateEvent(eventId);
                if (_config.Events.ContainsKey(eventId))
                {
                    _config.Events[eventId].Enabled = false;
                    SaveConfiguration();
                }
                Console.WriteLine($"[LiveOps] Event {eventId} disabled by {adminId}");
                return true;

            case "force":
                if (_config.Events.TryGetValue(eventId, out var forceConfig))
                {
                    var forcedEvent = new LiveEvent
                    {
                        Id = eventId,
                        Name = forceConfig.Name,
                        Description = forceConfig.Description + " [FORCED]",
                        Modifiers = forceConfig.Modifiers,
                        ActivatedAt = DateTime.UtcNow,
                        IsActive = true,
                        IsForced = true
                    };

                    _activeEvents[eventId] = forcedEvent;
                    ApplyEventModifiers(forcedEvent);
                    Console.WriteLine($"[LiveOps] Event {eventId} force-activated by {adminId}");
                    return true;
                }
                break;
        }

        return false;
    }

    private bool HandleModifierCommand(string[] args, string adminId)
    {
        if (args.Length < 2) return false;

        var modifierName = args[0];

        if (float.TryParse(args[1], out var value))
        {
            SetGlobalModifier(modifierName, value, $"admin_{adminId}");
            Console.WriteLine($"[LiveOps] Modifier {modifierName} set to {value} by {adminId}");
            return true;
        }

        return false;
    }

    private bool HandleMaintenanceCommand(string[] args, string adminId)
    {
        if (args.Length == 0) return false;

        var action = args[0].ToLower();

        switch (action)
        {
            case "on":
            case "enable":
                var message = args.Length > 1 ? string.Join(" ", args.Skip(1)) : "Server maintenance in progress";
                EnableMaintenanceMode(message);
                Console.WriteLine($"[LiveOps] Maintenance mode enabled by {adminId}");
                return true;

            case "off":
            case "disable":
                DisableMaintenanceMode();
                Console.WriteLine($"[LiveOps] Maintenance mode disabled by {adminId}");
                return true;
        }

        return false;
    }

    private bool HandleEmergencyFixCommand(string[] args, string adminId)
    {
        if (args.Length < 2) return false;

        var fixId = args[0];
        var action = args[1].ToLower();

        switch (action)
        {
            case "apply":
                if (args.Length >= 4)
                {
                    var fixType = args[2];
                    var parameters = new Dictionary<string, object>();

                    // Parse remaining args as key=value pairs
                    for (int i = 3; i < args.Length; i++)
                    {
                        var parts = args[i].Split('=');
                        if (parts.Length == 2)
                        {
                            parameters[parts[0]] = parts[1];
                        }
                    }

                    var fixConfig = new EmergencyFixConfig
                    {
                        Name = $"Emergency Fix {fixId}",
                        Description = $"Applied by {adminId}",
                        Enabled = true,
                        FixType = fixType,
                        Duration = TimeSpan.FromHours(1),
                        Parameters = parameters
                    };

                    ApplyEmergencyFix(fixId, fixConfig);
                    return true;
                }
                break;

            case "remove":
                if (_emergencyFixes.TryRemove(fixId, out _))
                {
                    Console.WriteLine($"[LiveOps] Emergency fix {fixId} removed by {adminId}");
                    return true;
                }
                break;
        }

        return false;
    }

    private bool HandleFeatureFlagCommand(string[] args, string adminId)
    {
        if (args.Length < 2) return false;

        var featureName = args[0];
        var enabled = args[1].ToLower() == "on" || args[1].ToLower() == "true" || args[1].ToLower() == "enable";

        SetFeatureFlag(featureName, enabled);
        Console.WriteLine($"[LiveOps] Feature {featureName} set to {enabled} by {adminId}");
        return true;
    }

    public void SetGlobalModifier(string name, float value, string source = "manual")
    {
        _activeModifiers[name] = new GlobalModifier
        {
            Id = name,
            Name = name,
            Value = value,
            Source = source,
            AppliedAt = DateTime.UtcNow
        };

        _config.GlobalModifiers[name] = value;
        SaveConfiguration();

        _eventBus.Publish(new GlobalModifierChangedEvent
        {
            ModifierName = name,
            OldValue = _config.GlobalModifiers.GetValueOrDefault(name, 1.0f),
            NewValue = value,
            Source = source
        });
    }

    public float GetGlobalModifier(string name, float defaultValue = 1.0f)
    {
        return _activeModifiers.TryGetValue(name, out var modifier) ? modifier.Value : defaultValue;
    }

    public void SetFeatureFlag(string feature, bool enabled)
    {
        _config.FeatureFlags[feature] = enabled;
        SaveConfiguration();

        _eventBus.Publish(new FeatureFlagChangedEvent
        {
            FeatureName = feature,
            Enabled = enabled
        });
    }

    public bool GetFeatureFlag(string feature, bool defaultValue = true)
    {
        return _config.FeatureFlags.GetValueOrDefault(feature, defaultValue);
    }

    public void EnableMaintenanceMode(string message = "Server is under maintenance")
    {
        _config.MaintenanceMode = true;
        _config.MaintenanceMessage = message;
        SaveConfiguration();

        _eventBus.Publish(new MaintenanceModeChangedEvent
        {
            Enabled = true,
            Message = message
        });
    }

    public void DisableMaintenanceMode()
    {
        _config.MaintenanceMode = false;
        SaveConfiguration();

        _eventBus.Publish(new MaintenanceModeChangedEvent
        {
            Enabled = false,
            Message = ""
        });
    }

    public bool IsMaintenanceMode => _config.MaintenanceMode;
    public string MaintenanceMessage => _config.MaintenanceMessage;

    private void UpdateEvents(object? state)
    {
        var currentTime = DateTime.Now;

        foreach (var activeEvent in _activeEvents.Values.ToList())
        {
            if (activeEvent.IsForced) continue; // Skip forced events

            var shouldBeActive = IsEventCurrentlyActive(activeEvent, currentTime);

            if (activeEvent.IsActive != shouldBeActive)
            {
                activeEvent.IsActive = shouldBeActive;

                if (shouldBeActive)
                {
                    ApplyEventModifiers(activeEvent);
                    _eventBus.Publish(new LiveEventStartedEvent
                    {
                        EventId = activeEvent.Id,
                        EventName = activeEvent.Name
                    });
                    Console.WriteLine($"[LiveOps] Event started: {activeEvent.Name}");
                }
                else
                {
                    RemoveEventModifiers(activeEvent);
                    _eventBus.Publish(new LiveEventEndedEvent
                    {
                        EventId = activeEvent.Id,
                        EventName = activeEvent.Name
                    });
                    Console.WriteLine($"[LiveOps] Event ended: {activeEvent.Name}");
                }
            }
        }
    }

    private void ProcessScheduler(object? state)
    {
        // Process scheduled commands
        while (_commandQueue.TryDequeue(out var command))
        {
            ProcessLiveCommand(command);
        }

        // Remove expired emergency fixes
        var expiredFixes = _emergencyFixes.Values
            .Where(f => DateTime.UtcNow > f.ExpiresAt)
            .ToList();

        foreach (var fix in expiredFixes)
        {
            _emergencyFixes.TryRemove(fix.Id, out _);
            Console.WriteLine($"[LiveOps] Emergency fix expired: {fix.Name}");
        }
    }

    private bool IsEventCurrentlyActive(LiveEventConfig eventConfig)
    {
        return IsEventCurrentlyActive(new LiveEvent
        {
            StartTime = ParseTime(eventConfig.StartTime),
            EndTime = ParseTime(eventConfig.EndTime),
            DaysOfWeek = eventConfig.DaysOfWeek?.ToList() ?? new List<int>()
        });
    }

    private bool IsEventCurrentlyActive(LiveEvent liveEvent, DateTime? currentTime = null)
    {
        var now = currentTime ?? DateTime.Now;

        // Check day of week
        if (liveEvent.DaysOfWeek.Any() && !liveEvent.DaysOfWeek.Contains((int)now.DayOfWeek))
        {
            return false;
        }

        // Check time range
        var currentTimeOnly = now.TimeOfDay;

        if (liveEvent.EndTime > liveEvent.StartTime)
        {
            // Same day event
            return currentTimeOnly >= liveEvent.StartTime && currentTimeOnly <= liveEvent.EndTime;
        }
        else
        {
            // Overnight event
            return currentTimeOnly >= liveEvent.StartTime || currentTimeOnly <= liveEvent.EndTime;
        }
    }

    private TimeSpan ParseTime(string timeString)
    {
        if (TimeSpan.TryParse(timeString, out var time))
        {
            return time;
        }
        return TimeSpan.Zero;
    }

    private void ApplyEventModifiers(LiveEvent liveEvent)
    {
        foreach (var modifier in liveEvent.Modifiers)
        {
            _activeModifiers[$"event_{liveEvent.Id}_{modifier.Key}"] = new GlobalModifier
            {
                Id = $"event_{liveEvent.Id}_{modifier.Key}",
                Name = modifier.Key,
                Value = modifier.Value,
                Source = $"event_{liveEvent.Id}",
                AppliedAt = DateTime.UtcNow
            };
        }
    }

    private void RemoveEventModifiers(LiveEvent liveEvent)
    {
        var keysToRemove = _activeModifiers.Keys
            .Where(k => k.StartsWith($"event_{liveEvent.Id}_"))
            .ToList();

        foreach (var key in keysToRemove)
        {
            _activeModifiers.TryRemove(key, out _);
        }
    }

    // Emergency fix implementations
    private void DisableSkill(string skillId)
    {
        Console.WriteLine($"[LiveOps] Emergency: Skill {skillId} disabled");
        // Implementation would disable the skill system-wide
    }

    private void ApplyBalanceModifier(string property, float multiplier)
    {
        SetGlobalModifier($"emergency_{property}", multiplier, "emergency_fix");
    }

    private void ForceDisconnectPlayer(ulong playerId)
    {
        Console.WriteLine($"[LiveOps] Emergency: Force disconnecting player {playerId}");
        // Implementation would disconnect the specific player
    }

    public LiveOpsStatus GetStatus()
    {
        return new LiveOpsStatus
        {
            ServerId = _serverId,
            MaintenanceMode = _config.MaintenanceMode,
            ActiveEvents = _activeEvents.Values.Where(e => e.IsActive).ToList(),
            GlobalModifiers = _activeModifiers.Values.ToList(),
            EmergencyFixes = _emergencyFixes.Values.ToList(),
            FeatureFlags = new Dictionary<string, bool>(_config.FeatureFlags),
            LastConfigReload = DateTime.UtcNow // Would track actual reload time
        };
    }

    public void Dispose()
    {
        _configWatcher?.Dispose();
        _eventUpdateTimer?.Dispose();
        _schedulerTimer?.Dispose();
    }
}

// Supporting classes
public class LiveOpsConfig
{
    public Dictionary<string, float> GlobalModifiers { get; set; } = new();
    public Dictionary<string, LiveEventConfig> Events { get; set; } = new();
    public Dictionary<string, EmergencyFixConfig> EmergencyFixes { get; set; } = new();
    public Dictionary<string, bool> FeatureFlags { get; set; } = new();
    public bool MaintenanceMode { get; set; }
    public string MaintenanceMessage { get; set; } = "";
}

public class LiveEventConfig
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public bool Enabled { get; set; }
    public string StartTime { get; set; } = "00:00";
    public string EndTime { get; set; } = "23:59";
    public int[]? DaysOfWeek { get; set; } // 0=Sunday, 1=Monday, etc.
    public Dictionary<string, float> Modifiers { get; set; } = new();
}

public class EmergencyFixConfig
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public bool Enabled { get; set; }
    public string FixType { get; set; } = "";
    public TimeSpan Duration { get; set; } = TimeSpan.FromHours(1);
    public Dictionary<string, object> Parameters { get; set; } = new();
}

public class LiveEvent
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public List<int> DaysOfWeek { get; set; } = new();
    public Dictionary<string, float> Modifiers { get; set; } = new();
    public DateTime ActivatedAt { get; set; }
    public bool IsActive { get; set; }
    public bool IsForced { get; set; }
}

public class GlobalModifier
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public float Value { get; set; } = 1.0f;
    public string Source { get; set; } = "";
    public DateTime AppliedAt { get; set; }
}

public class EmergencyFix
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string FixType { get; set; } = "";
    public Dictionary<string, object> Parameters { get; set; } = new();
    public DateTime AppliedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
}

public class LiveOpsCommand
{
    public string Id { get; set; } = "";
    public string Command { get; set; } = "";
    public string[] Arguments { get; set; } = Array.Empty<string>();
    public string AdminId { get; set; } = "";
    public DateTime Timestamp { get; set; }
}

public class LiveOpsStatus
{
    public string ServerId { get; set; } = "";
    public bool MaintenanceMode { get; set; }
    public List<LiveEvent> ActiveEvents { get; set; } = new();
    public List<GlobalModifier> GlobalModifiers { get; set; } = new();
    public List<EmergencyFix> EmergencyFixes { get; set; } = new();
    public Dictionary<string, bool> FeatureFlags { get; set; } = new();
    public DateTime LastConfigReload { get; set; }
}

// Events
public class LiveEventActivatedEvent
{
    public string EventId { get; set; } = "";
    public string EventName { get; set; } = "";
    public bool IsCurrentlyActive { get; set; }
}

public class LiveEventDeactivatedEvent
{
    public string EventId { get; set; } = "";
    public string EventName { get; set; } = "";
}

public class LiveEventStartedEvent
{
    public string EventId { get; set; } = "";
    public string EventName { get; set; } = "";
}

public class LiveEventEndedEvent
{
    public string EventId { get; set; } = "";
    public string EventName { get; set; } = "";
}

public class EmergencyFixAppliedEvent
{
    public string FixId { get; set; } = "";
    public string FixName { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
}

public class GlobalModifierChangedEvent
{
    public string ModifierName { get; set; } = "";
    public float OldValue { get; set; }
    public float NewValue { get; set; }
    public string Source { get; set; } = "";
}

public class FeatureFlagChangedEvent
{
    public string FeatureName { get; set; } = "";
    public bool Enabled { get; set; }
}

public class MaintenanceModeChangedEvent
{
    public bool Enabled { get; set; }
    public string Message { get; set; } = "";
}
