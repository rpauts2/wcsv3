using System.Text.Json;

namespace WcsEngine.Balance;

public class BalanceProvider
{
    private JsonDocument? _data;
    private readonly Dictionary<string, object> _cache = new();
    private bool _isLoaded = false;

    public void Load(string path)
    {
        try
        {
            var jsonString = File.ReadAllText(path);
            _data = JsonDocument.Parse(jsonString);
            _isLoaded = true;
            _cache.Clear();
            Console.WriteLine($"[WCS] Balance loaded from: {path}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[WCS] Failed to load balance: {ex.Message}");
            LoadDefaults();
        }
    }

    public void LoadFromString(string jsonContent)
    {
        try
        {
            _data = JsonDocument.Parse(jsonContent);
            _isLoaded = true;
            _cache.Clear();
            Console.WriteLine("[WCS] Balance loaded from string");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[WCS] Failed to parse balance JSON: {ex.Message}");
            LoadDefaults();
        }
    }

    private void LoadDefaults()
    {
        var defaultBalance = @"{
            ""xp"": {
                ""kill"": 10,
                ""assist"": 5,
                ""round_win"": 15,
                ""levelCurve"": [100, 250, 450, 700, 1000, 1350, 1750, 2200, 2700, 3250]
            },
            ""skills"": {
                ""basic_xp"": {
                    ""name"": ""Experience Mastery"",
                    ""description"": ""Gain additional XP from kills"",
                    ""maxLevel"": 5,
                    ""xpBonus"": [10, 15, 20, 30, 50],
                    ""levelRequirement"": [1, 5, 10, 15, 20]
                }
            }
        }";

        LoadFromString(defaultBalance);
        Console.WriteLine("[WCS] Using default balance values");
    }

    public int GetInt(string path, int fallback = 0)
    {
        if (!_isLoaded) return fallback;

        var cacheKey = $"int_{path}";
        if (_cache.TryGetValue(cacheKey, out var cached))
            return (int)cached;

        try
        {
            var parts = path.Split('.');
            JsonElement element = _data!.RootElement;

            foreach (var part in parts)
            {
                if (!element.TryGetProperty(part, out element))
                    return fallback;
            }

            var value = element.GetInt32();
            _cache[cacheKey] = value;
            return value;
        }
        catch
        {
            return fallback;
        }
    }

    public float GetFloat(string path, float fallback = 0f)
    {
        if (!_isLoaded) return fallback;

        var cacheKey = $"float_{path}";
        if (_cache.TryGetValue(cacheKey, out var cached))
            return (float)cached;

        try
        {
            var parts = path.Split('.');
            JsonElement element = _data!.RootElement;

            foreach (var part in parts)
            {
                if (!element.TryGetProperty(part, out element))
                    return fallback;
            }

            var value = element.GetSingle();
            _cache[cacheKey] = value;
            return value;
        }
        catch
        {
            return fallback;
        }
    }

    public string GetString(string path, string fallback = "")
    {
        if (!_isLoaded) return fallback;

        var cacheKey = $"string_{path}";
        if (_cache.TryGetValue(cacheKey, out var cached))
            return (string)cached;

        try
        {
            var parts = path.Split('.');
            JsonElement element = _data!.RootElement;

            foreach (var part in parts)
            {
                if (!element.TryGetProperty(part, out element))
                    return fallback;
            }

            var value = element.GetString() ?? fallback;
            _cache[cacheKey] = value;
            return value;
        }
        catch
        {
            return fallback;
        }
    }

    public int GetSkillValue(string skillId, string property, int level, int fallback = 0)
    {
        if (!_isLoaded || level < 0) return fallback;

        var cacheKey = $"skill_{skillId}_{property}_{level}";
        if (_cache.TryGetValue(cacheKey, out var cached))
            return (int)cached;

        try
        {
            if (!_data!.RootElement.TryGetProperty("skills", out var skillsElement))
                return fallback;

            if (!skillsElement.TryGetProperty(skillId, out var skillElement))
                return fallback;

            if (!skillElement.TryGetProperty(property, out var propertyElement))
                return fallback;

            if (propertyElement.ValueKind != JsonValueKind.Array)
                return fallback;

            var array = propertyElement.EnumerateArray().ToArray();
            if (level >= array.Length)
                return fallback;

            var value = array[level].GetInt32();
            _cache[cacheKey] = value;
            return value;
        }
        catch
        {
            return fallback;
        }
    }

    public int GetXpForLevel(int level, int fallback = 100)
    {
        if (!_isLoaded || level <= 1) return 0;

        var cacheKey = $"xp_level_{level}";
        if (_cache.TryGetValue(cacheKey, out var cached))
            return (int)cached;

        try
        {
            if (!_data!.RootElement.TryGetProperty("xp", out var xpElement))
                return fallback * level;

            if (!xpElement.TryGetProperty("levelCurve", out var curveElement))
                return fallback * level;

            var array = curveElement.EnumerateArray().ToArray();
            var index = level - 2; // Level 1 = 0 XP, Level 2 = curve[0], etc.

            if (index >= array.Length)
            {
                // Extrapolate beyond defined curve
                var lastValue = array[^1].GetInt32();
                var growth = lastValue / array.Length;
                var value = lastValue + (growth * (index - array.Length + 1));
                _cache[cacheKey] = value;
                return value;
            }

            var curveValue = array[index].GetInt32();
            _cache[cacheKey] = curveValue;
            return curveValue;
        }
        catch
        {
            return fallback * level;
        }
    }

    public int GetLevelFromXp(int xp)
    {
        if (!_isLoaded || xp <= 0) return 1;

        var cacheKey = $"level_from_xp_{xp}";
        if (_cache.TryGetValue(cacheKey, out var cached))
            return (int)cached;

        var level = 1;
        var totalXpRequired = 0;

        while (totalXpRequired <= xp)
        {
            level++;
            totalXpRequired += GetXpForLevel(level);
        }

        level--; // We went one too far
        _cache[cacheKey] = level;
        return level;
    }

    public bool IsSkillUnlocked(string skillId, int playerLevel)
    {
        var requirement = GetSkillValue(skillId, "levelRequirement", 0, 1);
        return playerLevel >= requirement;
    }

    public int GetSkillMaxLevel(string skillId)
    {
        return GetInt($"skills.{skillId}.maxLevel", 1);
    }

    public string GetSkillName(string skillId)
    {
        return GetString($"skills.{skillId}.name", skillId);
    }

    public string GetSkillDescription(string skillId)
    {
        return GetString($"skills.{skillId}.description", "No description available");
    }

    public void ClearCache()
    {
        _cache.Clear();
        Console.WriteLine("[WCS] Balance cache cleared");
    }

    public bool IsLoaded => _isLoaded;
}
