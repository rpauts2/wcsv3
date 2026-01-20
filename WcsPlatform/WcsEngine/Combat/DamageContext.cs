namespace WcsEngine.Combat;

using System.Collections.Generic;
using WcsEngine.Data;

public class DamageContext
{
    public float OriginalDamage { get; set; }
    public float ModifiedDamage { get; set; }
    public DamageType Type { get; set; } = DamageType.Bullet;
    public WcsPlayer? Attacker { get; set; }
    public WcsPlayer? Victim { get; set; }
    public string WeaponName { get; set; } = "";
    public bool IsHeadshot { get; set; }
    public bool IsCritical { get; set; }
    public List<DamageModifier> AppliedModifiers { get; set; } = new();

    public float FinalDamage => ModifiedDamage;

    public void AddModifier(string source, float multiplier, float flatAmount = 0)
    {
        AppliedModifiers.Add(new DamageModifier
        {
            Source = source,
            Multiplier = multiplier,
            FlatAmount = flatAmount
        });
    }

    public bool IsValid() => Attacker != null && Victim != null && OriginalDamage > 0;

    public string GetSummary() => $"Damage: {OriginalDamage:F1} → {FinalDamage:F1}";
}

public class DamageModifier
{
    public string Source { get; set; } = "";
    public float Multiplier { get; set; } = 1.0f;
    public float FlatAmount { get; set; } = 0f;
}

public enum DamageType { Bullet, Explosive, Skill }

public enum HitLocation { Head, Chest, Body }
