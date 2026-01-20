namespace WcsEngine.Community;

using System.Collections.Concurrent;
using WcsEngine.Data;
using WcsEngine.Balance;
using WcsEngine.Core;

public class CommunityManager
{
    private readonly BalanceProvider _balance;
    private readonly ConcurrentDictionary<string, Guild> _guilds = new();
    private readonly ConcurrentDictionary<ulong, string> _playerGuilds = new();

    public CommunityManager(BalanceProvider balance, IWcsStorage? storage, EventBus eventBus, string serverId)
    {
        _balance = balance;
    }

    public async Task<GuildResult> CreateGuildAsync(ulong leaderId, string guildName, string description = "")
    {
        var guild = new Guild
        {
            Id = Guid.NewGuid().ToString(),
            Name = guildName,
            Description = description,
            LeaderId = leaderId,
            CreatedAt = DateTime.UtcNow
        };

        guild.Members[leaderId] = new GuildMember
        {
            PlayerId = leaderId,
            Role = GuildRole.Leader,
            JoinedAt = DateTime.UtcNow
        };

        _guilds[guild.Id] = guild;
        _playerGuilds[leaderId] = guild.Id;

        Console.WriteLine($"[Community] Guild '{guildName}' created by player {leaderId}");

        return new GuildResult
        {
            Success = true,
            Message = $"Guild '{guildName}' created successfully!",
            Guild = guild
        };
    }

    public void ContributeGuildXp(ulong playerId, int xpAmount)
    {
        if (_playerGuilds.TryGetValue(playerId, out var guildId) &&
            _guilds.TryGetValue(guildId, out var guild))
        {
            if (guild.Members.TryGetValue(playerId, out var member))
            {
                member.ContributedXp += xpAmount;
                guild.TotalXp += xpAmount;
            }
        }
    }

    public Guild? GetPlayerGuild(ulong playerId)
    {
        if (_playerGuilds.TryGetValue(playerId, out var guildId) &&
            _guilds.TryGetValue(guildId, out var guild))
        {
            return guild;
        }
        return null;
    }

    public IEnumerable<Guild> GetTopGuilds(int count = 10)
    {
        return _guilds.Values.OrderByDescending(g => g.TotalXp).Take(count);
    }

    public CommunityStats GetCommunityStats()
    {
        return new CommunityStats
        {
            TotalGuilds = _guilds.Count,
            PlayersInGuilds = _playerGuilds.Count,
            AverageGuildSize = _guilds.Values.Select(g => g.Members.Count).DefaultIfEmpty(0).Average()
        };
    }
}

public class Guild
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public ulong LeaderId { get; set; }
    public int Level { get; set; } = 1;
    public int TotalXp { get; set; } = 0;
    public DateTime CreatedAt { get; set; }
    public Dictionary<ulong, GuildMember> Members { get; set; } = new();
}

public class GuildMember
{
    public ulong PlayerId { get; set; }
    public GuildRole Role { get; set; } = GuildRole.Member;
    public DateTime JoinedAt { get; set; }
    public int ContributedXp { get; set; } = 0;
}

public class GuildResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public Guild? Guild { get; set; }
}

public class CommunityStats
{
    public int TotalGuilds { get; set; }
    public int PlayersInGuilds { get; set; }
    public double AverageGuildSize { get; set; }
}

public enum GuildRole { Member, Officer, Leader }
