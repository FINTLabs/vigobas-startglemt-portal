using System;
using System.Web.Configuration;

namespace VigoBAS_Start
{
    internal static class LocalDemo
    {
        internal static bool Enabled
        {
            get
            {
#if DEBUG
                return WebConfigurationManager.AppSettings["UseLocalDemo"] == "true";
#else
                return false;
#endif
            }
        }

#if DEBUG
        internal const string Username = "demo";
        internal const string Telephone = "99999999";
        internal const string PersonalNumber = "00000000000";
        private static readonly object Sync = new object();
        private static DateTime _recoveryCodeExpires;

        internal static bool IsDemoAccount(string username)
        {
            return string.Equals(username, Username, StringComparison.OrdinalIgnoreCase);
        }

        internal static void IssueRecoveryCode()
        {
            lock (Sync)
                _recoveryCodeExpires = DateTime.UtcNow.AddMinutes(5);
        }

        internal static bool ValidateRecoveryCode(string username, string code)
        {
            lock (Sync)
            {
                if (!IsDemoAccount(username) || code != "654321" || _recoveryCodeExpires <= DateTime.UtcNow)
                    return false;

                _recoveryCodeExpires = DateTime.MinValue;
                return true;
            }
        }
#endif
    }
}
