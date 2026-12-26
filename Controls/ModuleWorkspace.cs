using Microsoft.Web.WebView2.Core;
using PKUDesktop.Models;
using PKUDesktop.Services;

namespace PKUDesktop.Controls;

/// <summary>
/// Holds one campus module's primary page plus any popup child pages opened within that module.
/// </summary>
public sealed class ModuleSession : IDisposable
{
    public string ModuleId { get; }
    public string ModuleName { get; }
    public List<WebPageHost> Pages { get; } = [];
    public int ActiveIndex { get; set; }

    public WebPageHost? ActivePage =>
        ActiveIndex >= 0 && ActiveIndex < Pages.Count ? Pages[ActiveIndex] : Pages.FirstOrDefault();

    public ModuleSession(string moduleId, string moduleName)
    {
        ModuleId = moduleId;
        ModuleName = moduleName;
    }

    public void Dispose()
    {
        foreach (var page in Pages)
        {
            page.Dispose();
        }
        Pages.Clear();
    }
}

/// <summary>
/// LRU cache manager for campus modules: keeps the most recently used N modules alive in memory
/// for instant 0ms zero-flash switching, while disposing least-recently-used modules to bound RAM.
/// </summary>
public sealed class ModuleLruManager : IDisposable
{
    private readonly LinkedList<string> _lruOrder = new();
    private readonly Dictionary<string, ModuleSession> _sessions = new(StringComparer.OrdinalIgnoreCase);

    public int CachedCount => _sessions.Count;
    public IReadOnlyCollection<string> CachedModuleIds => _sessions.Keys;
    public string? ActiveModuleId => _lruOrder.First?.Value;
    public ModuleSession? ActiveSession =>
        ActiveModuleId is not null && _sessions.TryGetValue(ActiveModuleId, out var session) ? session : null;

    public bool Contains(string moduleId) => _sessions.ContainsKey(moduleId);

    public ModuleSession? TryGet(string moduleId)
        => _sessions.TryGetValue(moduleId, out var session) ? session : null;

    public IEnumerable<ModuleSession> AllSessions => _sessions.Values;

    public void TouchOrAdd(ModuleSession session, int maxCachedModules, Action<ModuleSession>? onBeforeEvict = null)
    {
        var limit = Math.Clamp(maxCachedModules, 1, 5);
        if (_sessions.TryGetValue(session.ModuleId, out var existingSession) && !ReferenceEquals(existingSession, session))
        {
            onBeforeEvict?.Invoke(existingSession);
            existingSession.Dispose();
        }
        _sessions[session.ModuleId] = session;

        var existingNode = _lruOrder.Find(session.ModuleId);
        if (existingNode is not null)
        {
            _lruOrder.Remove(existingNode);
        }
        _lruOrder.AddFirst(session.ModuleId);

        EvictOverflow(limit, onBeforeEvict, session.ModuleId);
    }

    public void EnforceLimit(int maxCachedModules, Action<ModuleSession>? onBeforeEvict = null, string? protectedModuleId = null)
    {
        EvictOverflow(Math.Clamp(maxCachedModules, 1, 5), onBeforeEvict, protectedModuleId);
    }

    public bool Remove(string moduleId)
    {
        var node = _lruOrder.Find(moduleId);
        if (node is not null)
        {
            _lruOrder.Remove(node);
        }
        if (_sessions.Remove(moduleId, out var session))
        {
            session.Dispose();
            return true;
        }
        return false;
    }

    public void ClearAll()
    {
        foreach (var session in _sessions.Values)
        {
            session.Dispose();
        }
        _sessions.Clear();
        _lruOrder.Clear();
    }

    private void EvictOverflow(int maxCachedModules, Action<ModuleSession>? onBeforeEvict = null, string? protectedModuleId = null)
    {
        while (_lruOrder.Count > maxCachedModules && _lruOrder.Last is not null)
        {
            var candidate = _lruOrder.Last;
            while (candidate is not null
                && !string.IsNullOrEmpty(protectedModuleId)
                && string.Equals(candidate.Value, protectedModuleId, StringComparison.OrdinalIgnoreCase))
            {
                candidate = candidate.Previous;
            }
            if (candidate is null)
            {
                break;
            }

            _lruOrder.Remove(candidate);
            if (_sessions.Remove(candidate.Value, out var evicted))
            {
                onBeforeEvict?.Invoke(evicted);
                evicted.Dispose();
            }
        }
    }

    public void Dispose() => ClearAll();
}
