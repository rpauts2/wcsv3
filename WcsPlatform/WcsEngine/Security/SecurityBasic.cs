using System.Collections.Concurrent;
using WcsEngine.Data;
using WcsEngine.Balance;
using WcsEngine.Core;

namespace WcsEngine.Security;

public class SecurityManager
{
    private readonly BalanceProvider _balance;
    private readonly ConcurrentDictionary<ulong, int> _commandCounts = new();
    private readonly ConcurrentDictionary<string, DateTime> _rateLimitCache = new();

    public SecurityManager(BalanceProvider balance, IWcsStorage? storage, string serverId)
    {
        _balance = balance;
    }

    public bool ValidateCommand(ulong playerId, string command)
    {
        // Basic rate limiting - max 10 commands per minute per player
        var key = $"{playerId}_{command}";
        if (_rateLimitCache.TryGetValue(key, out var lastUse))
        {
            if ((DateTime.UtcNow - lastUse).TotalSeconds < 6) // 10 per minute = 1 every 6 seconds
            {
                return false;
            }
        }
        _rateLimitCache[key] = DateTime.UtcNow;
        return true;
    }

    public ValidationResult ValidateXpGain(ulong playerId, int xpGain, string source)
    {
        var maxXpPerKill = _balance.GetInt("security.max_xp_per_kill", 100);
        if (xpGain > maxXpPerKill)
        {
            return new ValidationResult { IsValid = false, Reason = "XP gain too high" };
        }
        return new ValidationResult { IsValid = true };
    }

    public ValidationResult ValidateSkillUpgrade(ulong playerId, string skillId, int currentLevel, int targetLevel)
    {
        if (targetLevel != currentLevel + 1)
        {
            return new ValidationResult { IsValid = false, Reason = "Invalid level progression" };
        }
        return new ValidationResult { IsValid = true };
    }

    public ValidationResult ValidateDamage(float damage, string source, ulong attackerId)
    {
        var maxDamage = _balance.GetFloat("security.max_damage_per_hit", 1000f);
        if (damage > maxDamage)
        {
            return new ValidationResult { IsValid = false, Reason = "Damage too high" };
        }
        return new ValidationResult { IsValid = true };
    }

    public string SignServerPacket(object data) => "signature_placeholder";
    public bool ValidateServerPacket(object data, string signature) => true;
    public bool IsPlayerSuspicious(ulong playerId) => false;
    public SecuritySummary GetPlayerSecuritySummary(ulong playerId) => new SecuritySummary { PlayerId = playerId };

    public void Dispose() { }
}

public class ValidationResult
{
    public bool IsValid { get; set; }
    public string Reason { get; set; } = "";
}

public class SecuritySummary
{
    public ulong PlayerId { get; set; }
}
