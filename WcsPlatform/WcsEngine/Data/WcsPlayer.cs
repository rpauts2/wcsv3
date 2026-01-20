namespace WcsEngine.Data;

public class WcsPlayer
{
    public ulong SteamId { get; set; }
    public int Level { get; set; } = 1;
    public int XP { get; set; } = 0;
    public string RaceId { get; set; } = "none";

    // Skill system
    public Dictionary<string, int> SkillLevels { get; } = new();
    public int AvailableSkillPoints { get; set; } = 0;

    // Player statistics
    public int Kills { get; set; } = 0;
    public int Deaths { get; set; } = 0;
    public int Assists { get; set; } = 0;
    public int RoundsWon { get; set; } = 0;
    public int RoundsPlayed { get; set; } = 0;

    // Time tracking
    public DateTime FirstSeen { get; set; } = DateTime.UtcNow;
    public DateTime LastSeen { get; set; } = DateTime.UtcNow;
    public TimeSpan TotalPlaytime { get; set; } = TimeSpan.Zero;
    public DateTime SessionStart { get; set; } = DateTime.UtcNow;

    // Economy
    public int Credits { get; set; } = 0;
    public int PrestileLevel { get; set; } = 0;

    // Preferences
    public Dictionary<string, object> Preferences { get; set; } = new();

    // Helper methods
    public int GetSkillLevel(string skillId)
    {
        return SkillLevels.GetValueOrDefault(skillId, 0);
    }

    public bool HasSkillPoints()
    {
        return AvailableSkillPoints > 0;
    }

    public void UpgradeSkill(string skillId)
    {
        if (AvailableSkillPoints > 0)
        {
            if (!SkillLevels.ContainsKey(skillId))
                SkillLevels[skillId] = 0;

            SkillLevels[skillId]++;
            AvailableSkillPoints--;
        }
    }

    // Calculate K/D ratio
    public float GetKDRatio()
    {
        return Deaths > 0 ? (float)Kills / Deaths : Kills;
    }

    // Check if player is active (played recently)
    public bool IsActivePlayer(TimeSpan threshold)
    {
        return DateTime.UtcNow - LastSeen < threshold;
    }

    // Calculate XP per hour
    public float GetXpPerHour()
    {
        var totalHours = TotalPlaytime.TotalHours;
        return totalHours > 0 ? (float)(XP / totalHours) : 0;
    }
}
