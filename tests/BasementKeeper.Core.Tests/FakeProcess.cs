using BasementKeeper.Core;

namespace BasementKeeper.Core.Tests;

public sealed class FakeProcess(bool running = false) : IGameProcess
{
    public bool Running { get; set; } = running;
    public bool IsRunning() => Running;
}
