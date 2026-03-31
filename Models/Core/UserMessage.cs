namespace OpenAIWeb.Models.Core
{
    public class UserMessage
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
        public string CallerName { get; set; } = "";
        public string CallerPhone { get; set; } = "";
        public string MessageText { get; set; } = "";
        public string SessionId { get; set; } = "";
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
