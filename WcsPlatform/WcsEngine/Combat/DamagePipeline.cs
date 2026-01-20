using WcsEngine.Balance;
using WcsEngine.Data;
using System.Collections.Generic;

namespace WcsEngine.Combat;

public interface IDamageModifier
{
    void Apply(DamageContext context);
}

public class DamagePipeline
{
    private readonly BalanceProvider _balance;
    private readonly List<IDamageModifier> _modifiers = new();

    public DamagePipeline(BalanceProvider balance)
    {
        _balance = balance;
    }

    public DamageContext ProcessDamage(float damage, WcsPlayer attacker, WcsPlayer victim, DamageType type, string weapon)
    {
        var context = new DamageContext
        {
            OriginalDamage = damage,
            ModifiedDamage = damage,
            Type = type,
            Attacker = attacker,
            Victim = victim,
            WeaponName = weapon
        };

        // Apply modifiers logic here
        foreach (var modifier in _modifiers)
        {
            modifier.Apply(context);
        }

        return context;
    }

    public Dictionary<string, object> GetStatistics()
    {
        return new Dictionary<string, object>
        {
            ["modifiers_count"] = _modifiers.Count
        };
    }
    
    public void AddModifier(IDamageModifier modifier)
    {
        _modifiers.Add(modifier);
    }
}
