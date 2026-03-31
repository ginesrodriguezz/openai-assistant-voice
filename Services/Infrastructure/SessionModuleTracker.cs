using System.Collections.Concurrent;

using OpenAIWeb.Services.Interfaces;

namespace OpenAIWeb.Services.Infrastructure;

/// <summary>
/// Rastrea qué módulos están activos por sesión.
/// Singleton con TTL de 30 min (mismo patrón que ConversationHistoryService).
/// Los módulos se acumulan (unión) y nunca se eliminan dentro de una sesión.
/// </summary>
public class SessionModuleTracker : ISessionModuleTracker
{
    private readonly ConcurrentDictionary<string, (HashSet<string> Modules, DateTime LastAccess)> _store = new();
    private static readonly TimeSpan Expiry = TimeSpan.FromMinutes(30);

    public IReadOnlySet<string> GetActiveModules(string sessionId)
    {
        Cleanup();
        if (_store.TryGetValue(sessionId, out var entry))
        {
            _store[sessionId] = (entry.Modules, DateTime.UtcNow);
            return entry.Modules;
        }
        return new HashSet<string>();
    }

    public bool ActivateModules(string sessionId, IReadOnlySet<string> moduleIds)
    {
        if (moduleIds.Count == 0)
            return false;

        Cleanup();

        var entry = _store.GetOrAdd(sessionId, _ => (new HashSet<string>(), DateTime.UtcNow));
        var hadChanges = false;

        lock (entry.Modules)
        {
            foreach (var id in moduleIds)
            {
                if (entry.Modules.Add(id))
                    hadChanges = true;
            }
        }

        _store[sessionId] = (entry.Modules, DateTime.UtcNow);
        return hadChanges;
    }

    private void Cleanup()
    {
        var now = DateTime.UtcNow;
        foreach (var key in _store.Keys)
            if (_store.TryGetValue(key, out var e) && now - e.LastAccess > Expiry)
                _store.TryRemove(key, out _);
    }
}
