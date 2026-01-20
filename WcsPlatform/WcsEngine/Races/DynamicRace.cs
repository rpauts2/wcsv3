using WcsEngine.Gameplay;
using WcsEngine.Skills;
using WcsEngine.Balance;
using WcsEngine.Core;
using WcsEngine.Content;
using WcsEngine.Data;

namespace WcsEngine.Races;

public class DynamicRace : IRace
{
    private readonly RaceDefinition _definition;
    private readonly BalanceProvider _balance;
    private readonly WcsEngine.Core.WcsEngine _engine;
    private readonly ISkill[] _skills;

    public DynamicRace(RaceDefinition definition, BalanceProvider balance, WcsEngine.Core.WcsEngine engine)
    {
        _definition = definition;
        _balance = balance;
        _engine = engine;

        // Create skills from definition
        var skillList = new List<ISkill>();
        foreach (var skillId in definition.Skills)
        {
            var skill = CreateSkillFromId(skillId);
            if (skill != null)
            {
                skill.OnRegister(engine);
                skillList.Add(skill);
            }
        }

        _skills = skillList.ToArray();
    }

    public string Id => _definition.Id;
    public string Name => _definition.Name;
    public string Description => _definition.Description;
    public IEnumerable<ISkill> Skills => _skills;

    private ISkill? CreateSkillFromId(string skillId)
    {
        // Try to get skill from content manager first
        if (_engine.Content != null)
        {
            var skillDefinition = _engine.Content.GetContent<SkillDefinition>(skillId);
            if (skillDefinition != null)
            {
                return new DynamicSkill(skillDefinition, _balance, _engine);
            }
        }

        // Fallback to hardcoded skills
        return skillId switch
        {
            "basic_xp" => new BasicXpSkill(),
            "phase_shift" => new PhaseShiftSkill(),
            _ => null
        };
    }

    public int GetUnlockLevel()
    {
        return _definition.UnlockLevel;
    }

    public bool IsUnlockedForPlayer(int playerLevel)
    {
        return playerLevel >= GetUnlockLevel();
    }

    public string GetRaceInfo()
    {
        var unlockLevel = GetUnlockLevel();
        var skillNames = string.Join(", ", _skills.Select(s => s.Name));

        var info = $"{Name} (Level {unlockLevel}+): {Description}";
        if (_skills.Any())
            info += $"\nSkills: {skillNames}";

        return info;
    }

    public Dictionary<string, float> GetBonuses()
    {
        return _definition.Bonuses ?? new Dictionary<string, float>();
    }

    public Dictionary<string, float> GetResistances()
    {
        return _definition.Resistances ?? new Dictionary<string, float>();
    }

    public PlayerStats GetStartingStats()
    {
        return _definition.StartingStats ?? new PlayerStats();
    }

    public RaceRarity GetRarity()
    {
        return _definition.Rarity;
    }

    public string GetLore()
    {
        return _definition.Lore;
    }

    public string[] GetTags()
    {
        return _definition.Tags;
    }

    public bool IsEnabled()
    {
        return _definition.Enabled;
    }
}

// Dynamic skill implementation for JSON-loaded skills
public class DynamicSkill : ISkill
{
    private readonly SkillDefinition _definition;
    private readonly BalanceProvider _balance;
    private readonly WcsEngine.Core.WcsEngine _engine;
    private readonly Dictionary<ulong, DateTime> _cooldowns = new();
    private readonly Dictionary<ulong, int> _energy = new();

    public DynamicSkill(SkillDefinition definition, BalanceProvider balance, WcsEngine.Core.WcsEngine engine)
    {
        _definition = definition;
        _balance = balance;
        _engine = engine;
    }

    public string Id => _definition.Id;
    public string Name => _definition.Name;
    public string Description => _definition.Description;
    public int MaxLevel => _definition.MaxLevel;
    public bool IsActiveSkill => _definition.Type == SkillType.Active || _definition.Type == SkillType.Ultimate;

    public void OnRegister(WcsEngine.Core.WcsEngine engine)
    {
        Console.WriteLine($"[WCS] Dynamic skill registered: {Name} ({Id})");
    }

    public void OnSpawn(WcsEngine.Data.WcsPlayer player, int skillLevel)
    {
        if (skillLevel > 0)
        {
            ApplyPassiveEffect(player, skillLevel);

            // Reset energy for active skills
            if (IsActiveSkill)
            {
                _energy[player.SteamId] = 100;
            }
        }
    }

    public void OnKill(WcsEngine.Data.WcsPlayer killer, WcsEngine.Data.WcsPlayer victim, int skillLevel)
    {
        if (skillLevel <= 0) return;

        // Apply kill effects based on skill definition
        // Restore energy on kill for active skills
        if (IsActiveSkill)
        {
            var currentEnergy = _energy.GetValueOrDefault(killer.SteamId, 100);
            _energy[killer.SteamId] = Math.Min(100, currentEnergy + 20);
        }
    }

    public void OnLevelUp(WcsEngine.Data.WcsPlayer player, int newLevel)
    {
        Console.WriteLine($"[WCS] {player.SteamId} upgraded {Name} to level {newLevel}!");
        ApplyPassiveEffect(player, newLevel);
    }

    public void OnDeath(WcsEngine.Data.WcsPlayer player, int skillLevel)
    {
        // Remove passive effects on death
        RemovePassiveEffect(player, skillLevel);

        // Reset cooldowns on death (optional)
        if (_cooldowns.ContainsKey(player.SteamId))
        {
            _cooldowns.Remove(player.SteamId);
        }
    }

    public bool CanLevelUp(WcsEngine.Data.WcsPlayer player, int currentLevel)
    {
        return player.HasSkillPoints() &&
               currentLevel < MaxLevel &&
               _definition.Requirements.MinPlayerLevel <= player.Level;
    }

    public int GetLevelRequirement(int level)
    {
        return _definition.Requirements.MinPlayerLevel + (level - 1) * 2;
    }

    public void ApplyPassiveEffect(WcsEngine.Data.WcsPlayer player, int skillLevel)
    {
        if (_definition.Type == SkillType.Passive)
        {
            // Apply passive effects based on definition
        }
    }

    public void RemovePassiveEffect(WcsEngine.Data.WcsPlayer player, int skillLevel)
    {
        // Remove passive effects (implementation depends on effect type)
    }

    public bool CanActivate(WcsEngine.Data.WcsPlayer player)
    {
        if (!IsActiveSkill) return false;

        var skillLevel = player.GetSkillLevel(Id);
        if (skillLevel <= 0) return false;

        // Check cooldown
        if (_cooldowns.TryGetValue(player.SteamId, out var lastUse))
        {
            var cooldown = _balance.GetSkillValue(Id, "cooldown", skillLevel - 1, 20);
            if ((DateTime.UtcNow - lastUse).TotalSeconds < cooldown)
                return false;
        }

        // Check energy/mana cost
        var manaCost = _balance.GetSkillValue(Id, "energyCost", skillLevel - 1, 100);
        var currentEnergy = _energy.GetValueOrDefault(player.SteamId, 100);
        return currentEnergy >= manaCost;
    }

    public void Activate(WcsEngine.Data.WcsPlayer player)
    {
        if (!CanActivate(player)) return;

        var skillLevel = player.GetSkillLevel(Id);
        var levelData = GetLevelData(skillLevel);

        // Consume energy/mana
        var currentEnergy = _energy.GetValueOrDefault(player.SteamId, 100);
        _energy[player.SteamId] = currentEnergy - levelData.ManaCost;

        // Set cooldown
        _cooldowns[player.SteamId] = DateTime.UtcNow;

        Console.WriteLine($"[WCS] {player.SteamId} activated {Name} Level {skillLevel}");
    }

    public float GetCooldownRemaining(WcsEngine.Data.WcsPlayer player)
    {
        if (!_cooldowns.TryGetValue(player.SteamId, out var lastUse))
            return 0f;

        var skillLevel = player.GetSkillLevel(Id);
        var cooldown = _balance.GetSkillValue(Id, "cooldown", skillLevel - 1, 20);
        var elapsed = (float)(DateTime.UtcNow - lastUse).TotalSeconds;

        return Math.Max(0f, cooldown - elapsed);
    }

    public string GetLevelDescription(int level)
    {
        if (level <= 0 || level > MaxLevel) return "Invalid level";

        var levelData = GetLevelData(level);
        var parts = new List<string>();

        if (levelData.Damage > 0) parts.Add($"{levelData.Damage} damage");
        if (levelData.Cooldown > 0) parts.Add($"{levelData.Cooldown}s cooldown");

        return $"Level {level}: " + string.Join(", ", parts);
    }

    public object GetSkillStats(WcsEngine.Data.WcsPlayer player, int skillLevel)
    {
        var levelData = skillLevel > 0 ? GetLevelData(skillLevel) : new SkillLevel();
        var currentEnergy = _energy.GetValueOrDefault(player.SteamId, 100);
        var cooldownRemaining = GetCooldownRemaining(player);

        return new
        {
            Level = skillLevel,
            MaxLevel = MaxLevel,
            Type = _definition.Type.ToString(),
            Damage = levelData.Damage,
            Cooldown = levelData.Cooldown,
            ManaCost = levelData.ManaCost,
            CurrentEnergy = currentEnergy,
            CooldownRemaining = cooldownRemaining,
            CanActivate = CanActivate(player),
            IsActive = IsActiveSkill
        };
    }

    private SkillLevel GetLevelData(int level)
    {
        if (level <= 0 || _definition.Levels == null || level > _definition.Levels.Length)
            return new SkillLevel();

        return _definition.Levels[level - 1];
    }
}

public class PlayerStats
{
    public int Health { get; set; } = 100;
}

public enum RaceRarity
{
    Common,
    Uncommon,
    Rare,
    Epic,
    Legendary
}

public class SkillLevel
{
    public int Level { get; set; } = 1;
    public float Damage { get; set; } = 0.0f;
    public float Cooldown { get; set; } = 10.0f;
    public int ManaCost { get; set; } = 50;
}
