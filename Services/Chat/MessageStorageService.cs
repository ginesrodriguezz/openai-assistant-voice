using System.Linq;
using System.Text.Json;
using OpenAIWeb.Models.Core;

using OpenAIWeb.Services.Interfaces;

namespace OpenAIWeb.Services.Chat
{
    public class MessageStorageService : IMessageStorageService
    {
        private readonly string _filePath;
        private readonly object _syncRoot = new();
        private List<UserMessage> _messages = new();

        private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

        public MessageStorageService()
        {
            var dataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "OpenAIWeb");
            Directory.CreateDirectory(dataDir);
            _filePath = Path.Combine(dataDir, "messages.json");
            Load();
        }

        private void Load()
        {
            try
            {
                if (File.Exists(_filePath))
                {
                    var json = File.ReadAllText(_filePath);
                    _messages = JsonSerializer.Deserialize<List<UserMessage>>(json, JsonOpts) ?? new();
                }
            }
            catch
            {
                _messages = new();
            }
        }

        private void Save()
        {
            try
            {
                var json = JsonSerializer.Serialize(_messages, JsonOpts);
                File.WriteAllText(_filePath, json);
            }
            catch { /* log silently */ }
        }

        public Task SaveMessageAsync(string callerName, string callerPhone, string messageText, string sessionId)
        {
            lock (_syncRoot)
            {
                _messages.Add(new UserMessage
                {
                    CallerName = callerName,
                    CallerPhone = callerPhone,
                    MessageText = messageText,
                    SessionId = sessionId,
                    CreatedAt = DateTime.Now
                });
                Save();
            }
            return Task.CompletedTask;
        }

        public List<UserMessage> GetAll()
        {
            lock (_syncRoot)
            {
                return _messages
                    .OrderByDescending(m => m.CreatedAt)
                    .ToList();
            }
        }
    }
}
