using System.Collections.Concurrent;
using WcsEngine.Data;
using WcsEngine.Balance;
using WcsEngine.Core;

namespace WcsEngine.Analytics;

public class AnalyticsManager
{
    private readonly BalanceProvider _balance;
    private readonly EventBus _eventBus;
    private readonly ConcurrentDictionary<string, int> _eventCounters = new();

    public AnalyticsManager(BalanceProvider balance, IWcsStorage? storage, EventBus eventBus, string serverId)
    {
        _balance = balance;
        _eventBus = eventBus;
    }

    public void TrackPlayerConnection(ulong playerId, string playerName)
    {
        IncrementCounter("player_connections");
        Console.WriteLine($"[Analytics] Player {playerId} connected");
    }

    public void TrackPlayerDisconnection(ulong playerId)
    {
        IncrementCounter("player_disconnections");
    }

    public void TrackSkillUsage(ulong playerId, string skillId, int skillLevel)
    {
        IncrementCounter($"skill_usage_{skillId}");
    }

    public void TrackRaceChange(ulong playerId, string oldRace, string newRace)
    {
        IncrementCounter("race_changes");
    }

    public void TrackXpGain(ulong playerId, int xpAmount, string source)
    {
        IncrementCounter("xp_gained");
    }

    public void TrackDamageDealt(ulong playerId, float damage, string weapon, bool isHeadshot, bool isCritical)
    {
        IncrementCounter("damage_dealt");
    }

    public void TrackPlayerKill(ulong killerId, ulong victimId, string weapon, float distance)
    {
        IncrementCounter("player_kills");
    }

    public void TrackLevelUp(ulong playerId, int oldLevel, int newLevel)
    {
        IncrementCounter("level_ups");
    }

    private void IncrementCounter(string eventName)
    {
        _eventCounters.AddOrUpdate(eventName, 1, (k, v) => v + 1);
    }

    public AnalyticsSummary GetAnalyticsSummary()
    {
        return new AnalyticsSummary
        {
            ActivePlayers = 0, // Would be calculated from active sessions
            TotalEvents = _eventCounters.Values.Sum(),
            PopularRaces = new Dictionary<string, int>(),
            PopularSkills = new Dictionary<string, int>(),
            AverageSessionDuration = 0,
            MetricCounts = _eventCounters.ToDictionary(kvp => kvp.Key, kvp => (long)kvp.Value)
        };
    }
}

public class AnalyticsSummary
{
    public int ActivePlayers { get; set; }
    public int TotalEvents { get; set; }
    public Dictionary<string, int> PopularRaces { get; set; } = new();
    public Dictionary<string, int> PopularSkills { get; set; } = new();
    public double AverageSessionDuration { get; set; }
    public Dictionary<string, long> MetricCounts { get; set; } = new();
}
