using WcsEngine.Core;

namespace WcsEngine.Development;

public class DevelopmentManager
{
    private readonly WcsEngine.Core.WcsEngine _engine;
    public bool IsDevelopmentMode { get; }

    public DevelopmentManager(WcsEngine.Core.WcsEngine engine, EnvironmentMode mode)
    {
        _engine = engine;
        IsDevelopmentMode = mode == EnvironmentMode.Development;
    }
}
