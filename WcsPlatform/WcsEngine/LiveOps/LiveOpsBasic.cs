using System.Collections.Concurrent;
using System.Text.Json;
using WcsEngine.Balance;
using WcsEngine.Core;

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
    private readonly Timer _eventUpdateTimer;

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

        // Update events every minute
        _eventUpdateTimer = new Timer(UpdateEvents, null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));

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
                ["energyRegenMultiplier"] = 1.0f
            }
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
    }

    public bool ExecuteLiveCommand(string command, string[] args, string adminId = "console")
    {
        switch (command.ToLower())
        {
            case "reload":
                LoadConfiguration();
                Console.WriteLine($"[LiveOps] Configuration reloaded by {adminId}");
                return true;

            case "xp":
                return HandleXpCommand(args, adminId);

            case "damage":
                return HandleDamageCommand(args, adminId);

            case "maintenance":
                return HandleMaintenanceCommand(args, adminId);

            default:
                Console.WriteLine($"[LiveOps] Unknown command: {command}");
                return false;
        }
    }

    private bool HandleXpCommand(string[] args, string adminId)
    {
        if (args.Length >= 1 && float.TryParse(args[0], out var multiplier))
        {
            SetGlobalModifier("xpMultiplier", multiplier, $"admin_{adminId}");
            Console.WriteLine($"[LiveOps] XP multiplier set to {multiplier} by {adminId}");
            return true;
        }
        return false;
    }

    private bool HandleDamageCommand(string[] args, string adminId)
    {
        if (args.Length >= 1 && float.TryParse(args[0], out var multiplier))
        {
            SetGlobalModifier("damageMultiplier", multiplier, $"admin_{adminId}");
            Console.WriteLine($"[LiveOps] Damage multiplier set to {multiplier} by {adminId}");
            return true;
        }
        return false;
    }

    private bool HandleMaintenanceCommand(string[] args, string adminId)
    {
        if (args.Length >= 1)
        {
            var action = args[0].ToLower();
            if (action == "on" || action == "enable")
            {
                var message = args.Length > 1 ? string.Join(" ", args.Skip(1)) : "Server maintenance";
                EnableMaintenanceMode(message);
                Console.WriteLine($"[LiveOps] Maintenance mode enabled by {adminId}");
                return true;
            }
            else if (action == "off" || action == "disable")
            {
                DisableMaintenanceMode();
                Console.WriteLine($"[LiveOps] Maintenance mode disabled by {adminId}");
                return true;
            }
        }
        return false;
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
        // Placeholder for event updates
    }

    public LiveOpsStatus GetStatus()
    {
        return new LiveOpsStatus
        {
            ServerId = _serverId,
            MaintenanceMode = _config.MaintenanceMode,
            ActiveEvents = new List<LiveEvent>(),
            GlobalModifiers = _activeModifiers.Values.ToList(),
            EmergencyFixes = new List<EmergencyFix>(),
            FeatureFlags = new Dictionary<string, bool>(_config.FeatureFlags),
            LastConfigReload = DateTime.UtcNow
        };
    }

    public void Dispose()
    {
        _configWatcher?.Dispose();
        _eventUpdateTimer?.Dispose();
    }
}

// Supporting classes
public class LiveOpsConfig
{
    public Dictionary<string, float> GlobalModifiers { get; set; } = new();
    public bool MaintenanceMode { get; set; }
    public string MaintenanceMessage { get; set; } = "";
    public Dictionary<string, bool> FeatureFlags { get; set; } = new();
}

public class GlobalModifier
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public float Value { get; set; } = 1.0f;
    public string Source { get; set; } = "";
    public DateTime AppliedAt { get; set; }
}

public class LiveEvent
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public bool IsActive { get; set; }
}

public class EmergencyFix
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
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
public class GlobalModifierChangedEvent
{
    public string ModifierName { get; set; } = "";
    public float OldValue { get; set; }
    public float NewValue { get; set; }
    public string Source { get; set; } = "";
}

public class MaintenanceModeChangedEvent
{
    public bool Enabled { get; set; }
    public string Message { get; set; } = "";
}

public class LiveEventActivatedEvent
{
    public string EventId { get; set; } = "";
    public string EventName { get; set; } = "";
    public bool IsCurrentlyActive { get; set; }
}
