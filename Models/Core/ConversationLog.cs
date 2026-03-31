using System.Text.Json.Serialization;

namespace OpenAIWeb.Models.Core
{
    public class ConversationLog
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
        public string SessionId { get; set; } = string.Empty;
        public string Type { get; set; } = "text"; // "text" | "voice"
        public DateTime StartedAt { get; set; } = DateTime.Now;
        public DateTime? EndedAt { get; set; }
        public List<MessageLog> Messages { get; set; } = new();

        [JsonIgnore]
        public int TotalRequests => Messages.Count(m => m.Role == "assistant");
        [JsonIgnore]
        public int TotalInputTokens => Messages.Sum(m => m.InputTokens);
        [JsonIgnore]
        public int TotalOutputTokens => Messages.Sum(m => m.OutputTokens);
        [JsonIgnore]
        public int TotalSttChars => Messages.Sum(m => m.SttChars);
        [JsonIgnore]
        public int TotalTtsChars => Messages.Sum(m => m.TtsChars);
        [JsonIgnore]
        public decimal TotalChatCost => Messages.Sum(m => m.ChatCost);
        [JsonIgnore]
        public decimal TotalSttCost => Messages.Sum(m => m.SttCost);
        [JsonIgnore]
        public decimal TotalTtsCost => Messages.Sum(m => m.TtsCost);
        [JsonIgnore]
        public decimal TotalCost => Messages.Sum(m => m.ChatCost + m.SttCost + m.TtsCost);
    }

    public class MessageLog
    {
        public string Role { get; set; } = string.Empty;       // "user" | "assistant"
        public string Content { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; } = DateTime.Now;
        public int InputTokens { get; set; }
        public int OutputTokens { get; set; }
        public int SttChars { get; set; }   // caracteres transcritos via Whisper
        public int TtsChars { get; set; }   // caracteres enviados a TTS
        public decimal ChatCost { get; set; }
        public decimal SttCost { get; set; }
        public decimal TtsCost { get; set; }

        // Observabilidad
        public long LatencyMs { get; set; }
        public List<string> DetectedIntents { get; set; } = new();
        public List<string> ToolsExecuted { get; set; } = new();
        public string? Error { get; set; }
        public bool IsStaticResponse { get; set; }

        [JsonIgnore]
        public decimal TotalCost => ChatCost + SttCost + TtsCost;
    }
}
