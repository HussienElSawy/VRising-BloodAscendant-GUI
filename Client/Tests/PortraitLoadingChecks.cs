using BloodAscendant.Client.UI;

internal static class PortraitLoadingChecks
{
    internal static void Run()
    {
        LoaderWaitsForSystem();
        LoaderFailuresRetryThenDisable();
        PortraitTimesOutButRecovers();
        Console.WriteLine("Client portrait loading checks passed.");
    }

    private static void LoaderWaitsForSystem()
    {
        var gate = new PortraitLoaderGate();
        Check(gate.ShouldBind(0), "an unbound loader should bind immediately");
        gate.NotReady(0);
        Check(!gate.ShouldBind(1), "a missing loader system should not be polled every frame");
        Check(gate.ShouldBind(PortraitLoaderGate.BindRetrySeconds), "a missing loader system should be retried");
        gate.Bound();
        Check(gate.State == PortraitLoaderState.Ready && !gate.ShouldBind(10), "a bound loader should not rebind");
        gate.Reset();
        Check(gate.State == PortraitLoaderState.Waiting && gate.ShouldBind(0), "a world reset should require a new binding");
        gate.Unsupported();
        Check(!gate.ShouldBind(1000), "an unsupported game build should never retry");
    }

    private static void LoaderFailuresRetryThenDisable()
    {
        var gate = new PortraitLoaderGate();
        gate.Bound();
        gate.Failed(0);
        Check(gate.State == PortraitLoaderState.Waiting && !gate.ShouldBind(1), "a failed call should back off");
        Check(gate.ShouldBind(PortraitLoaderGate.FailureRetrySeconds), "a failed call should rebind after backoff");
        gate.Bound();
        gate.Succeeded();
        gate.Failed(10);
        gate.Bound();
        gate.Failed(20);
        Check(gate.State == PortraitLoaderState.Waiting, "a success should reset the failure count");
        gate.Bound();
        gate.Failed(30);
        Check(gate.State == PortraitLoaderState.Unsupported, "repeated consecutive failures should disable portraits");
    }

    private static void PortraitTimesOutButRecovers()
    {
        var waits = new PortraitWaits();
        Check(waits.Observe(1, 0, false, out bool timedOut) == PortraitStatus.Loading && !timedOut,
            "a new request should be loading");
        Check(waits.Observe(1, PortraitWaits.TimeoutSeconds - 1, false, out timedOut) == PortraitStatus.Loading,
            "a streaming portrait should stay loading before the timeout");
        Check(waits.Observe(1, PortraitWaits.TimeoutSeconds, false, out timedOut) == PortraitStatus.Unavailable && timedOut,
            "a portrait that never streams should become explicitly unavailable");
        waits.Observe(1, PortraitWaits.TimeoutSeconds + 1, false, out timedOut);
        Check(!timedOut, "the timeout should be reported once");
        Check(waits.Observe(2, PortraitWaits.TimeoutSeconds, false, out _) == PortraitStatus.Loading,
            "each portrait should have its own timeout");
        Check(waits.Observe(1, 100, true, out _) == PortraitStatus.Loaded, "a late portrait should still be shown");
        Check(waits.Observe(1, 101, false, out _) == PortraitStatus.Loading, "an unloaded portrait should restart its wait");
        Check(PortraitText.Label(PortraitStatus.Loading, false) == "LOADING\nPORTRAIT" &&
            PortraitText.Label(PortraitStatus.Unavailable, false) == "PORTRAIT\nUNAVAILABLE" &&
            PortraitText.Label(PortraitStatus.Loaded, true) == "", "portrait labels should state the real status");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}