using WcsEngine.Gameplay;

namespace WcsEngine.Gameplay;

public interface IRace
{
    string Id { get; }
    string Name { get; }
    string Description { get; }
    IEnumerable<ISkill> Skills { get; }
}
