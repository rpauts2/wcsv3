namespace WcsEngine.Skills;

using WcsEngine.Data;
using WcsEngine.Gameplay;
using WcsEngine.Balance;
using WcsEngine.Core;

public class BasicXpSkill : ISkill
{
    private BalanceProvider _balance = null!;
    private WcsEngine.Core.WcsEngine _engine = null!;

    public string Id => "basic_xp";
    public string Name => _balance?.GetSkillName(Id) ?? "Experience Mastery";
    public string Description => _balance?.GetSkillDescription(Id) ?? "Gain additional XP from kills";
    public int MaxLevel => _balance?.GetSkillMaxLevel(Id) ?? 5;
    public bool IsActiveSkill => false;

    public void OnRegister(WcsEngine.Core.WcsEngine engine)
    {
        _engine = engine;
        _balance = engine.Balance;
    }

    public void OnSpawn(WcsEngine.Data.WcsPlayer player, int skillLevel)
    {
        if (skillLevel > 0)
        {
            ApplyPassiveEffect(player, skillLevel);
        }
    }

    public void OnKill(WcsEngine.Data.WcsPlayer killer, WcsEngine.Data.WcsPlayer victim, int skillLevel)
    {
        if (skillLevel <= 0) return;

        var baseXp = _balance.GetInt("xp.kill", 10);
        var bonusXp = skillLevel > 0 ? _balance.GetSkillValue(Id, "xpBonus", skillLevel - 1, 0) : 0;
        var totalXp = baseXp + bonusXp;

        killer.XP += totalXp;
        killer.Kills++;

        Console.WriteLine($"[WCS] {killer.SteamId} gained {totalXp} XP (base: {baseXp}, bonus: {bonusXp}). Total: {killer.XP}");

        // Check for level up
        var newLevel = _balance.GetLevelFromXp(killer.XP);
        if (newLevel > killer.Level)
        {
            var oldLevel = killer.Level;
            killer.Level = newLevel;
            var skillPointsGained = newLevel - oldLevel;
            killer.AvailableSkillPoints += skillPointsGained;

            Console.WriteLine($"[WCS] {killer.SteamId} leveled up! Level {oldLevel} -> {newLevel} (+{skillPointsGained} skill points)");
        }
    }

    public void OnLevelUp(WcsEngine.Data.WcsPlayer player, int newLevel)
    {
        Console.WriteLine($"[WCS] {player.SteamId} upgraded {Name} to level {newLevel}!");
        ApplyPassiveEffect(player, newLevel);
    }

    public void OnDeath(WcsEngine.Data.WcsPlayer player, int skillLevel)
    {
        // No special death behavior for XP skill
    }

    public bool CanLevelUp(WcsEngine.Data.WcsPlayer player, int currentLevel)
    {
        return player.HasSkillPoints() &&
               currentLevel < MaxLevel &&
               _balance.IsSkillUnlocked(Id, player.Level);
    }

    public int GetLevelRequirement(int level)
    {
        return _balance.GetSkillValue(Id, "levelRequirement", level - 1, level);
    }

    public void ApplyPassiveEffect(WcsEngine.Data.WcsPlayer player, int skillLevel)
    {
        // BasicXpSkill is passive - effects are applied during OnKill
    }

    public void RemovePassiveEffect(WcsEngine.Data.WcsPlayer player, int skillLevel)
    {
        // No active effects to remove for basic XP skill
    }

    public bool CanActivate(WcsEngine.Data.WcsPlayer player)
    {
        return false; // Cannot activate passive skill
    }

    public void Activate(WcsEngine.Data.WcsPlayer player)
    {
        // Cannot activate passive skill
    }

    public float GetCooldownRemaining(WcsEngine.Data.WcsPlayer player)
    {
        return 0f; // No cooldown for passive skill
    }

    public string GetLevelDescription(int level)
    {
        if (level <= 0 || level > MaxLevel) return "Invalid level";

        var xpBonus = _balance.GetSkillValue(Id, "xpBonus", level - 1, 0);
        return $"Level {level}: +{xpBonus} bonus XP per kill";
    }

    public object GetSkillStats(WcsEngine.Data.WcsPlayer player, int skillLevel)
    {
        var xpBonus = skillLevel > 0 ? _balance.GetSkillValue(Id, "xpBonus", skillLevel - 1, 0) : 0;
        return new
        {
            Level = skillLevel,
            MaxLevel = MaxLevel,
            XpBonus = xpBonus,
            TotalKills = player.Kills,
            IsPassive = true
        };
    }
}
