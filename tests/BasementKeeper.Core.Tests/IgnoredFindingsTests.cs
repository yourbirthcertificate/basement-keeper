using BasementKeeper.Core;

namespace BasementKeeper.Core.Tests;

public sealed class IgnoredFindingsTests : IDisposable
{
    readonly string dir = Directory.CreateTempSubdirectory("bk-ign-").FullName;
    readonly DateTimeOffset run = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
    public void Dispose() => Directory.Delete(dir, true);
    static Finding F(string name) => new(null, name, FailureKind.KeptFailing, Sureness.Unknown, 1, "");

    [Fact]
    public void Ignored_until_a_newer_log_even_after_restart()
    {
        new IgnoredFindings(dir).Ignore(run, F("a"));
        var after = new IgnoredFindings(dir);
        Assert.True(after.IsIgnored(run, F("A")));
        Assert.False(after.IsIgnored(run, F("b")));
        Assert.False(after.IsIgnored(run.AddMinutes(1), F("a")));
    }

    [Fact]
    public void Ignoring_in_a_newer_log_forgets_the_old_ones_and_can_be_undone()
    {
        var ignored = new IgnoredFindings(dir);
        ignored.Ignore(run, F("a")); ignored.Ignore(run.AddDays(1), F("b"));
        Assert.False(ignored.IsIgnored(run, F("a")));
        ignored.Restore(F("b"));
        Assert.False(ignored.IsIgnored(run.AddDays(1), F("b")));
    }
}
