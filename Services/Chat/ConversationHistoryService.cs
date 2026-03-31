using System.Collections.Concurrent;
using OpenAI.Chat;

using OpenAIWeb.Services.Interfaces;

namespace OpenAIWeb.Services.Chat;

/// <summary>
/// Almacena el historial de conversación por sesión en memoria.
/// Singleton: vive mientras la app esté corriendo.
/// Limpieza automática a los 30 min de inactividad.
/// </summary>
public class ConversationHistoryService : IConversationHistoryService
{
    private readonly ConcurrentDictionary<string, (List<ChatMessage> Messages, DateTime LastAccess)> _store = new();
    private static readonly TimeSpan Expiry = TimeSpan.FromMinutes(30);

    public List<ChatMessage> GetHistory(string sessionId)
    {
        Cleanup();
        if (_store.TryGetValue(sessionId, out var entry))
        {
            _store[sessionId] = (entry.Messages, DateTime.UtcNow);
            return entry.Messages;
        }
        var newList = new List<ChatMessage>();
        _store[sessionId] = (newList, DateTime.UtcNow);
        return newList;
    }

    public void AddMessage(string sessionId, ChatMessage message)
    {
        var history = GetHistory(sessionId);
        history.Add(message);
        _store[sessionId] = (history, DateTime.UtcNow);
    }

    public void ClearHistory(string sessionId) => _store.TryRemove(sessionId, out _);

    public void UpdateSystemMessage(string sessionId, string newSystemPrompt)
    {
        var history = GetHistory(sessionId);
        var systemMsg = ChatMessage.CreateSystemMessage(newSystemPrompt);

        if (history.Count > 0)
            history[0] = systemMsg;
        else
            history.Insert(0, systemMsg);
    }

    private void Cleanup()
    {
        var now = DateTime.UtcNow;
        foreach (var key in _store.Keys)
            if (_store.TryGetValue(key, out var e) && now - e.LastAccess > Expiry)
                _store.TryRemove(key, out _);
    }
}
