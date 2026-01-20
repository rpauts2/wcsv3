namespace WcsEngine.Skills;

using WcsEngine.Data;
using WcsEngine.Gameplay;
using WcsEngine.Balance;
using WcsEngine.Core;

public class PhaseShiftSkill : ISkill
{
    private BalanceProvider _balance = null!;
    private WcsEngine.Core.WcsEngine _engine = null!;
    private readonly Dictionary<ulong, DateTime> _cooldowns = new();
    private readonly Dictionary<ulong, int> _energy = new();

    public string Id => "phase_shift";
    public string Name => _balance?.GetSkillName(Id) ?? "Phase Shift";
    public string Description => _balance?.GetSkillDescription(Id) ?? "Dash forward through enemies";
    public int MaxLevel => _balance?.GetSkillMaxLevel(Id) ?? 5;
    public bool IsActiveSkill => true;

    public void OnRegister(WcsEngine.Core.WcsEngine engine)
    {
        _engine = engine;
        _balance = engine.Balance;
        Console.WriteLine($"[WCS] {Name} skill registered");
    }

    public void OnSpawn(WcsEngine.Data.WcsPlayer player, int skillLevel)
    {
        if (skillLevel > 0)
        {
            // Reset energy on spawn
            _energy[player.SteamId] = 100;
            Console.WriteLine($"[WCS] {player.SteamId} spawned with {Name} Level {skillLevel}");
        }
    }

    public void OnKill(WcsEngine.Data.WcsPlayer killer, WcsEngine.Data.WcsPlayer victim, int skillLevel)
    {
        if (skillLevel > 0)
        {
            // Restore some energy on kill
            var currentEnergy = _energy.GetValueOrDefault(killer.SteamId, 100);
            _energy[killer.SteamId] = Math.Min(100, currentEnergy + 20);
        }
    }

    public void OnDeath(WcsEngine.Data.WcsPlayer player, int skillLevel)
    {
        // Reset cooldown on death (optional balance decision)
        if (_cooldowns.ContainsKey(player.SteamId))
        {
            _cooldowns.Remove(player.SteamId);
        }
    }

    public void OnLevelUp(WcsEngine.Data.WcsPlayer player, int newLevel)
    {
        Console.WriteLine($"[WCS] {player.SteamId} upgraded {Name} to level {newLevel}!");

        // Show new stats
        var cooldown = _balance.GetSkillValue(Id, "cooldown", newLevel - 1, 20);
        var distance = _balance.GetSkillValue(Id, "distance", newLevel - 1, 300);
        var damage = _balance.GetSkillValue(Id, "damage", newLevel - 1, 0);

        Console.WriteLine($"[WCS] New stats: {cooldown}s cooldown, {distance} units distance, {damage} damage");
    }

    public bool CanLevelUp(WcsEngine.Data.WcsPlayer player, int currentLevel)
    {
        return player.HasSkillPoints() &&
               currentLevel < MaxLevel &&
               _balance.IsSkillUnlocked(Id, player.Level);
    }

    public int GetLevelRequirement(int level)
    {
        return _balance.GetSkillValue(Id, "levelRequirement", level - 1, level * 5);
    }

    public void ApplyPassiveEffect(WcsEngine.Data.WcsPlayer player, int skillLevel)
    {
        // Phase Shift has no passive effects
    }

    public void RemovePassiveEffect(WcsEngine.Data.WcsPlayer player, int skillLevel)
    {
        // Phase Shift has no passive effects
    }

    public bool CanActivate(WcsEngine.Data.WcsPlayer player)
    {
        var skillLevel = player.GetSkillLevel(Id);
        if (skillLevel <= 0) return false;

        // Check cooldown
        if (_cooldowns.TryGetValue(player.SteamId, out var lastUse))
        {
            var cooldown = _balance.GetSkillValue(Id, "cooldown", skillLevel - 1, 20);
            if ((DateTime.UtcNow - lastUse).TotalSeconds < cooldown)
                return false;
        }

        // Check energy
        var energyCost = _balance.GetSkillValue(Id, "energyCost", skillLevel - 1, 100);
        var currentEnergy = _energy.GetValueOrDefault(player.SteamId, 100);

        return currentEnergy >= energyCost;
    }

    public void Activate(WcsEngine.Data.WcsPlayer player)
    {
        if (!CanActivate(player))
        {
            Console.WriteLine($"[WCS] {player.SteamId} cannot activate {Name} - cooldown or insufficient energy");
            return;
        }

        var skillLevel = player.GetSkillLevel(Id);
        var distance = _balance.GetSkillValue(Id, "distance", skillLevel - 1, 300);
        var damage = _balance.GetSkillValue(Id, "damage", skillLevel - 1, 0);
        var energyCost = _balance.GetSkillValue(Id, "energyCost", skillLevel - 1, 100);

        // Consume energy
        var currentEnergy = _energy.GetValueOrDefault(player.SteamId, 100);
        _energy[player.SteamId] = currentEnergy - energyCost;

        // Set cooldown
        _cooldowns[player.SteamId] = DateTime.UtcNow;

        // Publish event to CS2 adapter for physics implementation
        _engine.Events.Publish(new PhaseShiftEvent
        {
            Player = player,
            Distance = distance,
            Damage = damage,
            SkillLevel = skillLevel
        });

        Console.WriteLine($"[WCS] {player.SteamId} used {Name} Level {skillLevel} - Distance: {distance}, Damage: {damage}");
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

        var cooldown = _balance.GetSkillValue(Id, "cooldown", level - 1, 20);
        var distance = _balance.GetSkillValue(Id, "distance", level - 1, 300);
        var damage = _balance.GetSkillValue(Id, "damage", level - 1, 0);
        var energyCost = _balance.GetSkillValue(Id, "energyCost", level - 1, 100);

        return $"Level {level}: {distance} units dash, {damage} damage, {cooldown}s cooldown, {energyCost} energy";
    }

    public object GetSkillStats(WcsEngine.Data.WcsPlayer player, int skillLevel)
    {
        var cooldown = skillLevel > 0 ? _balance.GetSkillValue(Id, "cooldown", skillLevel - 1, 20) : 0;
        var distance = skillLevel > 0 ? _balance.GetSkillValue(Id, "distance", skillLevel - 1, 300) : 0;
        var damage = skillLevel > 0 ? _balance.GetSkillValue(Id, "damage", skillLevel - 1, 0) : 0;
        var energyCost = skillLevel > 0 ? _balance.GetSkillValue(Id, "energyCost", skillLevel - 1, 100) : 0;
        var currentEnergy = _energy.GetValueOrDefault(player.SteamId, 100);
        var cooldownRemaining = GetCooldownRemaining(player);

        return new
        {
            Level = skillLevel,
            MaxLevel = MaxLevel,
            Distance = distance,
            Damage = damage,
            Cooldown = cooldown,
            EnergyCost = energyCost,
            CurrentEnergy = currentEnergy,
            CooldownRemaining = cooldownRemaining,
            CanActivate = CanActivate(player),
            IsActive = true
        };
    }
}

// Event for Phase Shift activation
public class PhaseShiftEvent
{
    public WcsPlayer Player { get; set; } = null!;
    public int Distance { get; set; }
    public int Damage { get; set; }
    public int SkillLevel { get; set; }
}
