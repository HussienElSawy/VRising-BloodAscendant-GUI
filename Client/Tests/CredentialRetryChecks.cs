using BloodAscendant.Client.UI;

internal static class CredentialRetryChecks
{
    internal static void Run()
    {
        TransientRefusalsAreBounded();
        PermanentFailureStops();
        CharacterReadinessReopensOnce();
        Console.WriteLine("Client credential retry checks passed.");
    }

    private static void TransientRefusalsAreBounded()
    {
        var retry = new CredentialRetryPolicy();
        Check(!retry.ShouldAttempt(0), "nothing should be sent before the server announces the feature");
        retry.Request();
        Check(retry.ShouldAttempt(0), "an announcement should request a challenge");
        retry.Sent();
        Check(!retry.ShouldAttempt(0), "a sent challenge should not be repeated while it is outstanding");
        long now = 0;
        long expected = CredentialRetryPolicy.FirstDelayMilliseconds;
        for (int attempt = 0; attempt < CredentialRetryPolicy.MaximumRetries; attempt++)
        {
            long? delay = attempt % 2 == 0 ? retry.Failed("BUSY", now) : retry.Failed("UNAVAILABLE", now);
            Check(delay == Math.Min(expected, CredentialRetryPolicy.MaximumDelayMilliseconds), "transient refusals should back off");
            Check(!retry.ShouldAttempt(now + delay!.Value - 1) && retry.ShouldAttempt(now + delay.Value),
                "a retry should wait for its backoff");
            now += delay.Value;
            retry.Sent();
            expected *= 2;
        }
        Check(retry.Unanswered(now) is null && retry.Exhausted && !retry.ShouldAttempt(now + 100000),
            "unanswered and refused challenges should share one bounded budget");
        retry.Request();
        Check(retry.ShouldAttempt(now) && !retry.Exhausted, "a new server announcement should reopen the budget");
        retry.Sent();
        Check(retry.SendFailed(now) == CredentialRetryPolicy.FirstDelayMilliseconds, "send failures should back off");
    }

    private static void PermanentFailureStops()
    {
        var retry = new CredentialRetryPolicy();
        retry.Request();
        retry.Sent();
        Check(retry.Failed("FAILED", 0) is null && !retry.ShouldAttempt(100000), "FAILED should not be retried");
        retry.Request();
        retry.Sent();
        retry.Bound();
        Check(!retry.ShouldAttempt(100000) && !retry.ObserveCharacterReady(false) && !retry.ObserveCharacterReady(true),
            "a bound credential should not be challenged again by readiness");
    }

    private static void CharacterReadinessReopensOnce()
    {
        var retry = new CredentialRetryPolicy();
        retry.Request();
        retry.Sent();
        Check(!retry.ObserveCharacterReady(true), "an already-created character is not a readiness transition");
        retry.Reset();
        retry.Request();
        retry.Sent();
        for (int attempt = 0; attempt < CredentialRetryPolicy.MaximumRetries; attempt++)
        {
            retry.Failed("UNAVAILABLE", 0);
            retry.Sent();
        }
        retry.Failed("UNAVAILABLE", 0);
        Check(retry.Exhausted, "character creation can outlast the retry budget");
        Check(!retry.ObserveCharacterReady(false) && !retry.ObserveCharacterReady(false), "waiting is not readiness");
        Check(retry.ObserveCharacterReady(true) && retry.ShouldAttempt(0) && !retry.Exhausted,
            "the created character should reopen the budget");
        Check(!retry.ObserveCharacterReady(true), "repeated readiness observations should be idempotent");
        retry.Sent();
        retry.Failed("BUSY", 0);
        Check(!retry.ObserveCharacterReady(false) && !retry.ObserveCharacterReady(true),
            "readiness should reopen the budget only once per connection");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}