using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace BasementKeeper.App.Tests;

/// <summary>Makes the README's pictures, with made-up mods. Set DEMO_SHOTS to the folder to put them in.</summary>
public sealed class DemoShots : IDisposable
{
    readonly AppUnderTest app = new();
    public void Dispose() => app.Dispose();

    [AvaloniaFact]
    public async Task Make()
    {
        if (Environment.GetEnvironmentVariable("DEMO_SHOTS") is not { } folder) return;
        string[] on = ["Soggy Basement", "Better Shopkeepers", "Tear Trails", "Room Names", "Extra Cellar Rooms", "The Lamplighter", "Coin Magnet", "Moth Familiars", "Loud Bosses", "Cosy Hearts"];
        string[] off = ["Endless Attic", "Tiny Isaac", "Rainy Depths", "Paper Flies", "Old Menu Music", "Golden Bombs Plus"];
        foreach (var (name, i) in on.Concat(off).Select((n, i) => (n, i))) app.Game.AddMod($"{name.ToLowerInvariant()}_{9000 + i}", name, $"{9000 + i}", enabled: i < on.Length);
        app.WriteLog("2027-01-01 12:00:00", "moth familiars_9007", "the lamplighter_9005", "the lamplighter_9005");
        app.AddLauncher(); app.AddSave("11");
        File.WriteAllText(Path.Combine(app.Game.Paths.SteamDir!, "userdata", "11", "250900", "remote", "rep+gamestate1.dat"), "run");
        var vm = app.Open();
        var window = new MainWindow { Width = 1280, Height = 800, DataContext = vm };
        window.Show();
        void Save(string page, string name)
        {
            vm.CurrentPage = page; vm.Notice = null; Dispatcher.UIThread.RunJobs();
            window.CaptureRenderedFrame()!.Save(Path.Combine(folder, name + ".png"), new PngBitmapEncoderOptions());
        }
        Save("mods", "mods");
        Save("diagnose", "diagnose");
        vm.SetEnabled(vm.Mods.Single(m => m.Name == "The Lamplighter"), false);
        await vm.PlayCommand.ExecuteAsync(null);
        Save("mods", "run-warning");
    }
}
