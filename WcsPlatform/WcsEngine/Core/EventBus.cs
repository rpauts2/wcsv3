using System.Collections.Generic;

namespace WcsEngine.Core;

public class EventBus
{
    private readonly Dictionary<Type, List<Delegate>> _subs = new();

    public void Subscribe<T>(Action<T> handler)
    {
        var t = typeof(T);
        if (!_subs.ContainsKey(t))
            _subs[t] = new List<Delegate>();

        _subs[t].Add(handler);
    }

    public void Publish<T>(T ev)
    {
        var t = typeof(T);
        if (!_subs.TryGetValue(t, out var list))
            return;

        foreach (var cb in list)
            ((Action<T>)cb)(ev);
    }
}
