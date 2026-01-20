using WcsEngine.Data;

namespace WcsEngine.Gameplay;

public interface ISkill
{
    string Id { get; }
    string Name { get; }
    string Description { get; }
    int MaxLevel { get; }
    bool IsActiveSkill { get; }

    // Engine integration
    void OnRegister(WcsEngine.Core.WcsEngine engine);

    // Player lifecycle events
    void OnSpawn(WcsEngine.Data.WcsPlayer player, int skillLevel);
    void OnKill(WcsEngine.Data.WcsPlayer killer, WcsEngine.Data.WcsPlayer victim, int skillLevel);
    void OnLevelUp(WcsEngine.Data.WcsPlayer player, int newLevel);
    void OnDeath(WcsEngine.Data.WcsPlayer player, int skillLevel);

    // Skill validation
    bool CanLevelUp(WcsEngine.Data.WcsPlayer player, int currentLevel);
    int GetLevelRequirement(int level);

    // Passive effects
    void ApplyPassiveEffect(WcsEngine.Data.WcsPlayer player, int skillLevel);
    void RemovePassiveEffect(WcsEngine.Data.WcsPlayer player, int skillLevel);

    // Active skill system
    bool CanActivate(WcsEngine.Data.WcsPlayer player);
    void Activate(WcsEngine.Data.WcsPlayer player);
    float GetCooldownRemaining(WcsEngine.Data.WcsPlayer player);

    // Skill information
    string GetLevelDescription(int level);
    object GetSkillStats(WcsEngine.Data.WcsPlayer player, int skillLevel);
}
