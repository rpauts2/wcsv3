using WcsEngine.Gameplay;
using WcsEngine.Balance;
using WcsEngine.Core;
using WcsEngine.Data;
using WcsEngine.Skills;

public class VoidRunner : IRace
{
    private readonly BalanceProvider _balance;
    private readonly WcsEngine.Core.WcsEngine _engine;
    private readonly ISkill[] _skills;

    public VoidRunner(BalanceProvider balance, WcsEngine.Core.WcsEngine engine)
    {
        _balance = balance;
        _engine = engine;

        // Create skills and register them with the engine
        var phaseShift = new PhaseShiftSkill();
        var basicXp = new BasicXpSkill();

        phaseShift.OnRegister(engine);
        basicXp.OnRegister(engine);

        _skills = new ISkill[] { phaseShift, basicXp };
    }

    public string Id => "void_runner";
    public string Name => _balance.GetString("races.void_runner.name", "Void Runner");
    public string Description => _balance.GetString("races.void_runner.description", "Agile warrior with phase abilities");
    public IEnumerable<ISkill> Skills => _skills;

    public int GetUnlockLevel()
    {
        return _balance.GetInt("races.void_runner.unlockLevel", 5);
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
