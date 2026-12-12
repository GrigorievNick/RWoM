using System;
using System.Collections.Generic;

namespace TorannMagic.Utils
{
    public class SimpleCache<TKey, TValue>
    {
        private class CacheValue<T>
        {
            public readonly T Value;
            public readonly DateTime Timeout;
            public CacheValue(T value, double secondsToTimeout)
            {
                Value = value;
                Timeout = DateTime.UtcNow.AddSeconds(secondsToTimeout);
            }
        }

        private readonly Dictionary<TKey, CacheValue<TValue>> cache;
        private readonly List<TKey> keysToRemove = new List<TKey>();
        private DateTime nextFlush;
        private readonly double minutesUntilFlush;
        private int lastGameHash;

        public SimpleCache(double minutesUntilFlush)
        {
            cache = new Dictionary<TKey, CacheValue<TValue>>();
            nextFlush = DateTime.UtcNow.AddMinutes(minutesUntilFlush);
            this.minutesUntilFlush = minutesUntilFlush;
        }

        private void EnsureCurrentGame()
        {
            int gameHash = Verse.Current.Game != null
                ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Verse.Current.Game)
                : 0;
            if (gameHash != lastGameHash)
            {
                cache.Clear();
                lastGameHash = gameHash;
            }
        }

        private void FlushExpiredIfNeeded(DateTime now)
        {
            if (now <= nextFlush)
                return;

            keysToRemove.Clear();
            foreach (var kv in cache)
            {
                if (now > kv.Value.Timeout)
                    keysToRemove.Add(kv.Key);
            }
            for (int i = 0; i < keysToRemove.Count; i++)
            {
                cache.Remove(keysToRemove[i]);
            }
            keysToRemove.Clear();
            nextFlush = now.AddMinutes(minutesUntilFlush);
        }

        public TValue GetOrCreate(TKey key, Func<TValue> valueGetter, double secondsToTimeout)
        {
            EnsureCurrentGame();
            DateTime now = DateTime.UtcNow;
            if (cache.TryGetValue(key, out CacheValue<TValue> cacheValue) && cacheValue != null && cacheValue.Timeout > now)
            {
                return cacheValue.Value;
            }

            FlushExpiredIfNeeded(now);
            cacheValue = new CacheValue<TValue>(valueGetter(), secondsToTimeout);
            cache[key] = cacheValue;
            return cacheValue.Value;
        }

        public TValue GetOrCreate<TState>(TKey key, TState state, Func<TState, TValue> valueGetter, double secondsToTimeout)
        {
            EnsureCurrentGame();
            DateTime now = DateTime.UtcNow;
            if (cache.TryGetValue(key, out CacheValue<TValue> cacheValue) && cacheValue != null && cacheValue.Timeout > now)
            {
                return cacheValue.Value;
            }

            FlushExpiredIfNeeded(now);
            cacheValue = new CacheValue<TValue>(valueGetter(state), secondsToTimeout);
            cache[key] = cacheValue;
            return cacheValue.Value;
        }
    }
}
