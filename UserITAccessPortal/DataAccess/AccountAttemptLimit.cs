using System;
using System.Collections.Generic;
using System.Linq;

namespace VigoBAS_Start.DataAccess
{
    internal sealed class AccountAttemptLimit
    {
        internal static readonly AccountAttemptLimit Shared = new AccountAttemptLimit();
        private readonly Dictionary<string, Window> _windows = new Dictionary<string, Window>(StringComparer.OrdinalIgnoreCase);
        private DateTime _nextCleanup;

        internal bool TryTake(string operation, string account, string address, int accountLimit, int addressLimit, DateTime now)
        {
            lock (_windows)
            {
                if (now >= _nextCleanup)
                {
                    foreach (var key in _windows.Where(entry => entry.Value.ExpiresAt <= now).Select(entry => entry.Key).ToArray())
                        _windows.Remove(key);
                    _nextCleanup = now.AddMinutes(1);
                }

                var accountKey = operation + ":account:" + account;
                var addressKey = operation + ":address:" + address;
                var accountWindow = GetWindow(accountKey, now);
                var addressWindow = GetWindow(addressKey, now);
                if (accountWindow.Count >= accountLimit || addressWindow.Count >= addressLimit || _windows.Count >= 20000)
                    return false;

                accountWindow.Count++;
                addressWindow.Count++;
                _windows[accountKey] = accountWindow;
                _windows[addressKey] = addressWindow;
                return true;
            }
        }

        private Window GetWindow(string key, DateTime now)
        {
            if (_windows.TryGetValue(key, out var window) && now < window.ExpiresAt)
                return window;

            return new Window { ExpiresAt = now.AddMinutes(10) };
        }

        private sealed class Window
        {
            internal DateTime ExpiresAt;
            internal int Count;
        }
    }
}
