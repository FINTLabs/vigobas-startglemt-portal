using System;

namespace VigoBAS_Start.Models
{
    internal sealed class AccountFlow
    {
        internal const string SessionKey = "AccountFlow";
        internal const string ClaimType = "vigobas:account-flow";
        internal const string Activation = "activation";
        internal const string Recovery = "recovery";

        internal AccountFlow(string username, string purpose, string step, DateTime now)
        {
            Username = username;
            Purpose = purpose;
            Step = step;
            ExpiresAt = now.AddMinutes(10);
            Id = Guid.NewGuid().ToString("N");
        }

        internal string Username { get; }
        internal string Purpose { get; }
        internal string Step { get; private set; }
        internal DateTime ExpiresAt { get; }
        internal string Id { get; }
        internal bool CodeSent { get; set; }

        internal bool IsAt(string purpose, string step, DateTime now)
        {
            return now < ExpiresAt && Purpose == purpose && Step == step;
        }

        internal bool CanAct(string purpose, string step, string username, string id, DateTime now)
        {
            return IsAt(purpose, step, now) && Id == id &&
                string.Equals(Username, username, StringComparison.OrdinalIgnoreCase);
        }

        internal void MoveTo(string step)
        {
            Step = step;
        }

        internal void Consume()
        {
            Step = null;
        }
    }
}
