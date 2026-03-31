namespace OpenAIWeb.Services.Interfaces
{
    public interface IRateLimiter
    {
        /// <summary>Devuelve true si la petición está permitida, false si rate-limited.</summary>
        bool TryAcquire(string sessionId);

        /// <summary>Número de mensajes off-topic consecutivos de esta sesión.</summary>
        int GetOffTopicCount(string sessionId);
        void IncrementOffTopic(string sessionId);
        void ResetOffTopic(string sessionId);
    }
}
