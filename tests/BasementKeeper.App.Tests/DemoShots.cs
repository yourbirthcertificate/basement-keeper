using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BasementKeeper.App.Controls;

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

        (string Title, string Picture, long Likes)[] jokes =
        [
            ("Realistic Guppy", "guppy", 9), ("Cricket's Head Every Run (not cheating)", "cricket", 1001), ("Honest Death Screen", "skill", 47210),
            ("Cool Isaac (tears down, drip up)", "cool", 6969), ("Mom's Foot, Museum Edition", "foot", 2000), ("Poop Rework: Finally 2-Ply", "poop", 22222),
            ("Delirium's Birthday (be nice)", "party", 1), ("Boss Farts 2: Louder", "fart", 80085),
        ];
        foreach (var joke in jokes) { app.Steam.Titles.Add(joke.Title); app.Steam.Likes[joke.Title] = joke.Likes; }
        app.Steam.Subscribed.Add(jokes[1].Title);
        vm.CurrentPage = "workshop"; Dispatcher.UIThread.RunJobs();
        foreach (var (thumb, i) in window.GetVisualDescendants().OfType<ModThumb>().Where(t => t.IsEffectivelyVisible).Take(jokes.Length).Select((t, i) => (t, i)))
            ((Panel)thumb.Child!).Children.OfType<Image>().Single().Source = new Bitmap(Path.Combine(folder, "..", "demo-mods", jokes[i].Picture + ".jpg"));
        Save("workshop", "workshop");
        Save("diagnose", "diagnose");
        vm.SetEnabled(vm.Mods.Single(m => m.Name == "The Lamplighter"), false);
        await vm.PlayCommand.ExecuteAsync(null);
        Save("mods", "run-warning");
    }
}
