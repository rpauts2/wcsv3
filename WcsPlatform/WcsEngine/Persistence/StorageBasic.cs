using System.Collections.Generic;
using WcsEngine.Data;

namespace WcsEngine.Persistence;

public interface IWcsStorage
{
    Task<WcsPlayer?> LoadPlayerAsync(string steamId);
    Task<WcsPlayer> LoadPlayerOrCreateAsync(string steamId);
    Task SavePlayerAsync(WcsPlayer playerData);
    Task<IEnumerable<WcsPlayer>> GetTopPlayersByXpAsync(int count = 10);
}

public class SqliteStorage : IWcsStorage
{
    private readonly Dictionary<string, WcsPlayer> _players = new();

    public Task<WcsPlayer?> LoadPlayerAsync(string steamId)
    {
        _players.TryGetValue(steamId, out var player);
        return Task.FromResult(player);
    }

    public async Task<WcsPlayer> LoadPlayerOrCreateAsync(string steamId)
    {
        var existing = await LoadPlayerAsync(steamId);
        if (existing != null) return existing;

        ulong sid = 0;
        ulong.TryParse(steamId, out sid);
        var newPlayer = new WcsPlayer { SteamId = sid };
        _players[steamId] = newPlayer;
        return newPlayer;
    }

    public Task SavePlayerAsync(WcsPlayer playerData)
    {
        _players[playerData.SteamId.ToString()] = playerData;
        return Task.CompletedTask;
    }

    public Task<IEnumerable<WcsPlayer>> GetTopPlayersByXpAsync(int count = 10)
    {
        var result = _players.Values
            .OrderByDescending(p => p.XP)
            .Take(count)
            .ToList();
        return Task.FromResult(result.AsEnumerable());
    }
}
