using System.Collections.Concurrent;
using System.Text.Json;
using WcsEngine.Balance;

namespace WcsEngine.Content;

public interface IContentManager
{
    IEnumerable<RaceDefinition> GetAllRaces();
    IEnumerable<SkillDefinition> GetAllSkills();
    IEnumerable<EffectDefinition> GetAllEffects();
    void ReloadAllContent();
}

public class ContentManager : IContentManager
{
    private readonly BalanceProvider _balance;
    private readonly ConcurrentDictionary<string, RaceDefinition> _races = new();
    private readonly ConcurrentDictionary<string, SkillDefinition> _skills = new();
    private readonly ConcurrentDictionary<string, EffectDefinition> _effects = new();
    private readonly string _contentPath;

    public ContentManager(BalanceProvider balance, string contentPath)
    {
        _balance = balance;
        _contentPath = contentPath;
        LoadAllContent();
    }

    public void LoadAllContent()
    {
        // Load races
        _races["apprentice"] = new RaceDefinition
        {
            Id = "apprentice",
            Name = "Apprentice",
            Description = "A balanced starter race focused on learning",
            UnlockLevel = 1,
            Skills = new[] { "basic_xp" }
        };

        _races["void_runner"] = new RaceDefinition
        {
            Id = "void_runner",
            Name = "Void Runner",
            Description = "Agile warrior with phase abilities",
            UnlockLevel = 5,
            Skills = new[] { "phase_shift", "basic_xp" }
        };

        // Load skills
        _skills["basic_xp"] = new SkillDefinition
        {
            Id = "basic_xp",
            Name = "Experience Mastery",
            Description = "Gain additional XP from kills",
            MaxLevel = 5,
            Type = SkillType.Passive
        };

        _skills["phase_shift"] = new SkillDefinition
        {
            Id = "phase_shift",
            Name = "Phase Shift",
            Description = "Dash forward through enemies",
            MaxLevel = 5,
            Type = SkillType.Active
        };

        // Load effects (placeholder)
        _effects["shadow_form"] = new EffectDefinition
        {
            Id = "shadow_form",
            Name = "Shadow Form",
            Description = "Become partially invisible",
            Type = EffectType.Buff,
            Duration = 10.0f
        };

        Console.WriteLine($"[Content] Loaded {_races.Count} races, {_skills.Count} skills, {_effects.Count} effects");
    }

    public IEnumerable<RaceDefinition> GetAllRaces()
    {
        return _races.Values;
    }

    public IEnumerable<SkillDefinition> GetAllSkills()
    {
        return _skills.Values;
    }

    public IEnumerable<EffectDefinition> GetAllEffects()
    {
        return _effects.Values;
    }

    public void ReloadAllContent()
    {
        LoadAllContent();
        Console.WriteLine("[Content] Content reloaded");
    }

    public event Action<string, ContentChangeType>? OnContentChanged;
}

// Supporting classes
public class RaceDefinition : BaseContentDefinition
{
    public int UnlockLevel { get; set; } = 1;
    public string[] Skills { get; set; } = Array.Empty<string>();
}

public class SkillDefinition : BaseContentDefinition
{
    public SkillType Type { get; set; } = SkillType.Passive;
    public int MaxLevel { get; set; } = 5;
    public SkillRequirements Requirements { get; set; } = new();
}

public class EffectDefinition : BaseContentDefinition
{
    public EffectType Type { get; set; } = EffectType.Buff;
    public float Duration { get; set; } = 10.0f;
}

public abstract class BaseContentDefinition
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
}

public class SkillRequirements
{
    public int MinPlayerLevel { get; set; } = 1;
    public string[] RequiredRaces { get; set; } = Array.Empty<string>();
}

public enum SkillType
{
    Passive,
    Active,
    Ultimate
}

public enum EffectType
{
    Buff,
    Debuff,
    Neutral
}

public enum ContentChangeType
{
    Added,
    Modified,
    Removed
}

public enum ContentType
{
    Race,
    Skill,
    Effect,
    Item
}
