using OpenAIWeb.Models.Core;

namespace OpenAIWeb.Services.Interfaces
{
    public interface IConversationLogService
    {
        string StartConversation(string sessionId, string type);
        void AddMessage(string conversationId, MessageLog message);
        void AddSttCostToLastUserMessage(string conversationId, int chars, decimal cost);
        void AddTtsCostToLastAssistantMessage(string conversationId, int chars, decimal cost);
        void EndConversation(string conversationId);
        List<ConversationLog> GetAll();
        ConversationLog? GetById(string id);
        decimal CalculateChatCost(int inputTokens, int outputTokens, string model);
        decimal CalculateTtsCost(int chars);
        decimal CalculateSttCost(int chars);

        /// <summary>
        /// Devuelve los mensajes de conversaciones recientes para un sessionId dado.
        /// Se usa para inyectar contexto previo en nuevas sesiones de Realtime.
        /// </summary>
        List<MessageLog> GetRecentMessagesBySessionId(string sessionId, TimeSpan maxAge);
    }
}
