using System.Text.Json;
using OpenAIWeb.Models.Core;

using OpenAIWeb.Services.Interfaces;

namespace OpenAIWeb.Services.Chat
{
    public class ConversationLogService : IConversationLogService
    {
        private readonly string _filePath;
        private readonly object _syncRoot = new();
        private List<ConversationLog> _conversations = new();

        // Precios por millón de tokens (USD)
        private static readonly Dictionary<string, (decimal Input, decimal Output)> ModelPrices = new(StringComparer.OrdinalIgnoreCase)
        {
            ["gpt-4o"]              = (2.50m, 10.00m),
            ["gpt-4o-mini"]         = (0.15m,  0.60m),
            ["gpt-4o-realtime-preview"]      = (5.00m, 20.00m),
            ["gpt-4o-mini-realtime-preview"] = (0.60m,  2.40m),
            ["o1"]                  = (15.00m, 60.00m),
            ["o1-mini"]             = (3.00m,  12.00m),
            ["gpt-4-turbo"]         = (10.00m, 30.00m),
            ["gpt-4"]               = (30.00m, 60.00m),
            ["gpt-3.5-turbo"]       = (0.50m,   1.50m),
        };

        private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

        public ConversationLogService()
        {
            var dataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "OpenAIWeb");
            Directory.CreateDirectory(dataDir);
            _filePath = Path.Combine(dataDir, "conversations.json");
            Load();
        }

        private void Load()
        {
            try
            {
                if (File.Exists(_filePath))
                {
                    var json = File.ReadAllText(_filePath);
                    _conversations = JsonSerializer.Deserialize<List<ConversationLog>>(json, JsonOpts) ?? new();
                }
            }
            catch
            {
                _conversations = new();
            }
        }

        private void Save()
        {
            try
            {
                var json = JsonSerializer.Serialize(_conversations, JsonOpts);
                File.WriteAllText(_filePath, json);
            }
            catch { /* log silently */ }
        }

        public string StartConversation(string sessionId, string type)
        {
            var conv = new ConversationLog
            {
                SessionId = sessionId,
                Type = type,
                StartedAt = DateTime.Now
            };
            lock (_syncRoot)
            {
                _conversations.Add(conv);
                Save();
            }
            return conv.Id;
        }

        public void AddMessage(string conversationId, MessageLog message)
        {
            lock (_syncRoot)
            {
                var conv = _conversations.FirstOrDefault(c => c.Id == conversationId);
                if (conv == null) return;
                conv.Messages.Add(message);
                Save();
            }
        }

        public void AddSttCostToLastUserMessage(string conversationId, int chars, decimal cost)
        {
            lock (_syncRoot)
            {
                var conv = _conversations.FirstOrDefault(c => c.Id == conversationId);
                if (conv == null) return;
                var last = conv.Messages.LastOrDefault(m => m.Role == "user");
                if (last == null) return;
                last.SttChars += chars;
                last.SttCost += cost;
                Save();
            }
        }

        public void AddTtsCostToLastAssistantMessage(string conversationId, int chars, decimal cost)
        {
            lock (_syncRoot)
            {
                var conv = _conversations.FirstOrDefault(c => c.Id == conversationId);
                if (conv == null) return;
                var last = conv.Messages.LastOrDefault(m => m.Role == "assistant");
                if (last == null) return;
                last.TtsChars += chars;
                last.TtsCost += cost;
                Save();
            }
        }

        public void EndConversation(string conversationId)
        {
            lock (_syncRoot)
            {
                var conv = _conversations.FirstOrDefault(c => c.Id == conversationId);
                if (conv == null) return;
                conv.EndedAt = DateTime.Now;
                Save();
            }
        }

        public List<ConversationLog> GetAll()
        {
            lock (_syncRoot)
                return _conversations.OrderByDescending(c => c.StartedAt).ToList();
        }

        public ConversationLog? GetById(string id)
        {
            lock (_syncRoot)
                return _conversations.FirstOrDefault(c => c.Id == id);
        }

        public decimal CalculateChatCost(int inputTokens, int outputTokens, string model)
        {
            if (!ModelPrices.TryGetValue(model, out var prices))
                prices = (2.50m, 10.00m); // fallback gpt-4o

            return (inputTokens / 1_000_000m) * prices.Input
                 + (outputTokens / 1_000_000m) * prices.Output;
        }

        // TTS-1: $0.015 por 1.000 caracteres
        public decimal CalculateTtsCost(int chars) =>
            (chars / 1000m) * 0.015m;

        // Whisper: $0.006 por minuto ≈ 150 chars/s → $0.006 / 9000 chars ≈ $0.00000067/char
        // Aproximación práctica: $0.006 por ~1.500 chars de transcripción (aprox 10 s de audio)
        public decimal CalculateSttCost(int chars) =>
            (chars / 1500m) * 0.006m;

        public List<MessageLog> GetRecentMessagesBySessionId(string sessionId, TimeSpan maxAge)
        {
            lock (_syncRoot)
            {
                var cutoff = DateTime.Now - maxAge;
                return _conversations
                    .Where(c => c.SessionId == sessionId
                             && c.StartedAt >= cutoff
                             && c.Messages.Count > 0)
                    .OrderBy(c => c.StartedAt)
                    .SelectMany(c => c.Messages)
                    .TakeLast(20) // Últimos 20 mensajes para no sobrecargar el contexto
                    .ToList();
            }
        }
    }
}
