namespace OpenAIWeb.Services.Interfaces
{
    public record ChatResult(
        string Response,
        int InputTokens,
        int OutputTokens,
        long LatencyMs = 0,
        List<string>? DetectedIntents = null,
        List<string>? ToolsExecuted = null,
        string? Error = null,
        bool IsStaticResponse = false);

    public interface IOpenAIService
    {
        /// <summary>Envío sin historial (compatibilidad con código existente).</summary>
        Task<string> SendMessageAsync(string message);

        /// <summary>
        /// Envío con historial multi-turn y soporte de tool calling.
        /// sessionId identifica la conversación del usuario.
        /// </summary>
        Task<string> SendMessageAsync(string message, string sessionId);

        /// <summary>
        /// Igual que SendMessageAsync pero devuelve también los tokens usados.
        /// </summary>
        Task<ChatResult> SendMessageWithStatsAsync(string message, string sessionId);

        /// <summary>
        /// Streaming: devuelve chunks de texto conforme llegan del modelo.
        /// Incluye toda la lógica de intent detection, tool calling, etc.
        /// </summary>
        IAsyncEnumerable<string> StreamMessageAsync(string message, string sessionId);

        Task<string> SpeechToTextAsync(byte[] audioData);
        Task<byte[]> TextToSpeechAsync(string text);
    }
}
