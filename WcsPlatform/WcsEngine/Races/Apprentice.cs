namespace WcsEngine.Races;

using WcsEngine.Gameplay;
using WcsEngine.Balance;
using WcsEngine.Core;
using WcsEngine.Data;

public class Apprentice : IRace
{
    private readonly BalanceProvider _balance;
    private readonly WcsEngine.Core.WcsEngine _engine;
    private readonly ISkill[] _skills;

    public Apprentice(BalanceProvider balance, WcsEngine.Core.WcsEngine engine)
    {
        _balance = balance;
        _engine = engine;

        // Create skills and register them with the engine
        var basicXp = new BasicXpSkill();
        basicXp.OnRegister(engine);

        _skills = new ISkill[] { basicXp };
    }

    public string Id => "apprentice";
    public string Name => _balance.GetString("races.apprentice.name", "Apprentice");
    public string Description => _balance.GetString("races.apprentice.description", "A balanced starter race focused on learning");
    public IEnumerable<ISkill> Skills => _skills;

    public int GetUnlockLevel()
    {
        return _balance.GetInt("races.apprentice.unlockLevel", 1);
    }

    public bool IsUnlockedForPlayer(int playerLevel)
    {
        return playerLevel >= GetUnlockLevel();
    }

    public string GetRaceInfo()
    {
        var unlockLevel = GetUnlockLevel();
        var skillNames = string.Join(", ", _skills.Select(s => s.Name));

        return $"{Name} (Level {unlockLevel}+): {Description}\nSkills: {skillNames}";
    }
}
