using OpenAI.Chat;

namespace OpenAIWeb.Services.Interfaces;

public interface IConversationHistoryService
{
    List<ChatMessage> GetHistory(string sessionId);
    void AddMessage(string sessionId, ChatMessage message);
    void ClearHistory(string sessionId);

    /// <summary>
    /// Reemplaza el system message en history[0] (o lo inserta si no existe).
    /// Usado para recomponer el prompt cuando se activan nuevos módulos.
    /// </summary>
    void UpdateSystemMessage(string sessionId, string newSystemPrompt);
}
