using System.Collections.Concurrent;

using OpenAIWeb.Services.Interfaces;

namespace OpenAIWeb.Services.Infrastructure
{
    public class RateLimiter : IRateLimiter
    {
        private readonly ConcurrentDictionary<string, SessionRate> _store = new();
        private const int MaxMessagesPerMinute = 15;
        private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);
        private static readonly TimeSpan SessionExpiry = TimeSpan.FromMinutes(30);

        public bool TryAcquire(string sessionId)
        {
            Cleanup();
            var now = DateTime.UtcNow;
            var rate = _store.GetOrAdd(sessionId, _ => new SessionRate(now));

            // Si la ventana expiró, reiniciar contador
            if (now - rate.WindowStart > Window)
            {
                rate.Count = 1;
                rate.WindowStart = now;
                rate.LastAccess = now;
                return true;
            }

            rate.LastAccess = now;
            rate.Count++;
            return rate.Count <= MaxMessagesPerMinute;
        }

        public int GetOffTopicCount(string sessionId)
        {
            return _store.TryGetValue(sessionId, out var rate) ? rate.OffTopicCount : 0;
        }

        public void IncrementOffTopic(string sessionId)
        {
            var rate = _store.GetOrAdd(sessionId, _ => new SessionRate(DateTime.UtcNow));
            rate.OffTopicCount++;
            rate.LastAccess = DateTime.UtcNow;
        }

        public void ResetOffTopic(string sessionId)
        {
            if (_store.TryGetValue(sessionId, out var rate))
            {
                rate.OffTopicCount = 0;
                rate.LastAccess = DateTime.UtcNow;
            }
        }

        private void Cleanup()
        {
            var now = DateTime.UtcNow;
            foreach (var key in _store.Keys)
                if (_store.TryGetValue(key, out var r) && now - r.LastAccess > SessionExpiry)
                    _store.TryRemove(key, out _);
        }

        private class SessionRate
        {
            public int Count;
            public int OffTopicCount;
            public DateTime WindowStart;
            public DateTime LastAccess;

            public SessionRate(DateTime now)
            {
                Count = 0;
                OffTopicCount = 0;
                WindowStart = now;
                LastAccess = now;
            }
        }
    }
}
