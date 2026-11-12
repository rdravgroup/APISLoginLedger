using System.Collections.Concurrent;
using System.Threading;

namespace store_app_apis.Service
{
    public class UsageTracker : IUsageTracker
    {
        private record Window(long Minute, int Count);

        private readonly ConcurrentDictionary<string, Window> _store = new();

        public bool TryAcquire(string companyId, int maxPerMinute, out int remaining)
        {
            if (string.IsNullOrWhiteSpace(companyId)) companyId = "global";
            var currentMinute = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60;

            while (true)
            {
                if (!_store.TryGetValue(companyId, out var win))
                {
                    var nw = new Window(currentMinute, 1);
                    if (_store.TryAdd(companyId, nw))
                    {
                        remaining = Math.Max(0, maxPerMinute - 1);
                        return true;
                    }
                    continue; // retry
                }

                if (win.Minute != currentMinute)
                {
                    var nw = new Window(currentMinute, 1);
                    if (_store.TryUpdate(companyId, nw, win))
                    {
                        remaining = Math.Max(0, maxPerMinute - 1);
                        return true;
                    }
                    continue; // retry
                }

                if (win.Count >= maxPerMinute)
                {
                    remaining = 0;
                    return false;
                }

                var updated = new Window(win.Minute, win.Count + 1);
                if (_store.TryUpdate(companyId, updated, win))
                {
                    remaining = Math.Max(0, maxPerMinute - (win.Count + 1));
                    return true;
                }
                // retry on contention
            }
        }

        public (int count, int remaining) GetUsage(string companyId, int maxPerMinute)
        {
            if (string.IsNullOrWhiteSpace(companyId)) companyId = "global";
            var currentMinute = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60;
            if (_store.TryGetValue(companyId, out var win) && win.Minute == currentMinute)
            {
                return (win.Count, Math.Max(0, maxPerMinute - win.Count));
            }
            return (0, maxPerMinute);
        }
    }
}
