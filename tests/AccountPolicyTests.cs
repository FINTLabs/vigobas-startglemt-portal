using System;
using VigoBAS_Start;
using VigoBAS_Start.DataAccess;
using VigoBAS_Start.Models;

public static class AccountPolicyTests
{
    public static void Run()
    {
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var flow = new AccountFlow("demo", AccountFlow.Activation, "VerifyPhone", start);

        Expect(flow.CanAct(AccountFlow.Activation, "VerifyPhone", "Demo", flow.Id, start), "Valid activation step");
        Expect(!flow.CanAct(AccountFlow.Recovery, "VerifyPhone", "demo", flow.Id, start), "Wrong purpose");
        Expect(!flow.CanAct(AccountFlow.Activation, "SetPassword", "demo", flow.Id, start), "Wrong step");
        Expect(!flow.CanAct(AccountFlow.Activation, "VerifyPhone", "another", flow.Id, start), "Wrong account");
        Expect(!flow.CanAct(AccountFlow.Activation, "VerifyPhone", "demo", "another-flow", start), "Wrong authorization");
        Expect(!flow.CanAct(AccountFlow.Activation, "VerifyPhone", "demo", flow.Id, start.AddMinutes(10)), "Expired authorization");

        flow.MoveTo("SetPassword");
        Expect(flow.CanAct(AccountFlow.Activation, "SetPassword", "demo", flow.Id, start), "Completed required verification");
        flow.Consume();
        Expect(!flow.CanAct(AccountFlow.Activation, "SetPassword", "demo", flow.Id, start), "Consumed authorization");

        var limit = new AccountAttemptLimit();
        Expect(limit.TryTake("code", "demo", "client-a", 2, 2, start), "First account attempt");
        Expect(limit.TryTake("code", "Demo", "client-b", 2, 2, start), "Second account attempt");
        Expect(!limit.TryTake("code", "demo", "client-c", 2, 2, start), "Shared account quota");
        Expect(limit.TryTake("code", "second", "client-a", 2, 2, start), "Second client attempt");
        Expect(!limit.TryTake("code", "third", "client-a", 2, 2, start), "Shared client quota");
        Expect(limit.TryTake("send", "demo", "client-a", 2, 2, start), "Independent operation quotas");
        Expect(limit.TryTake("code", "demo", "client-a", 2, 2, start.AddMinutes(10)), "Renewed quotas");
        Console.WriteLine("OK: flytautorisasjon, utløp, engangsbruk og delte forsøksgrenser");

        var phone = PhoneNumber.Parse("99999999");
        Expect(!phone.Equals((PhoneNumber)null), "Null phone number");
        Expect(!phone.Equals((object)"99999999"), "Different object type");
        Expect(phone.Equals(PhoneNumber.Parse("+47 999 99 999")), "Implicit Norwegian country code");
        Expect(!phone.Equals(PhoneNumber.Parse("+46 999 99 999")), "Different country code");
        Console.WriteLine("OK: sammenligning av telefonnumre");
    }

    private static void Expect(bool condition, string test)
    {
        if (!condition)
            throw new InvalidOperationException(test);
    }
}
