using System.Text;
using BasementKeeper.Core;

namespace BasementKeeper.Core.Tests;

public sealed class LoadOrderTests : IDisposable
{
    readonly FakeGame game = new();
    readonly FakeProcess isaac = new();
    static readonly CommunityRules Rules = new([], [new ModRule(Id: "77", KeepName: true)], []);
    public void Dispose() => game.Dispose();
    LoadOrder Open() => new(Path.Combine(game.Root, "data"), new WriteGuard(isaac), Rules);
    string[] GameOrder() => [.. LoadOrder.Current(game.Scan()).Select(m => m.Folder)];
    IReadOnlyList<Mod> In(params string[] folders) => LoadOrder.Arrange(game.Scan(), folders);
    string Xml(string folder) => File.ReadAllText(Path.Combine(game.Paths.ModsDir, folder, "metadata.xml"));
    static string[] Folders(IEnumerable<Mod> mods) => [.. mods.Select(m => m.Folder)];

    [Fact]
    public void Current_order_is_case_sensitive_by_name()
    {
        game.AddMod("1", "apple"); game.AddMod("2", "Zebra"); game.AddMod("3", "!!lib"); game.AddMod("4", "[REP] x");
        Assert.Equal(["3", "2", "4", "1"], GameOrder());
    }

    [Fact]
    public void Apply_gives_the_game_the_chosen_order_and_undo_restores_every_byte()
    {
        game.AddMod("a", "!!~Apple & <pear>"); game.AddMod("b", "Berry"); game.AddMod("c", "cherry", enabled: false);
        var before = new[] { "a", "b", "c" }.Select(Xml).ToArray();
        var order = Open();
        var chosen = In("c", "b", "a");
        Assert.True(order.Differs(chosen));
        var undo = order.Apply(order.Plan(chosen), Folders(chosen));
        Assert.Equal(["c", "b", "a"], GameOrder());
        Assert.Equal(["001 cherry", "002 Berry", "003 Apple & <pear>"], LoadOrder.Current(game.Scan()).Select(m => m.Name));
        Assert.False(order.Differs(order.Chosen(game.Scan())));
        undo();
        Assert.Equal(before, new[] { "a", "b", "c" }.Select(Xml));
    }

    [Fact]
    public void Own_names_are_shown_and_can_be_restored_after_a_restart()
    {
        game.AddMod("a", "!!Apple"); game.AddMod("b", "Berry");
        var before = Xml("a");
        var first = Open(); first.Apply(first.Plan(In("b", "a")), ["b", "a"]);
        var order = Open();
        Assert.Equal(["Apple", "Berry"], order.WithOwnNames(game.Scan()).Select(m => m.DisplayName));
        order.Apply(order.Plan(In("a", "b")), ["a", "b"]);   // a second time must not lose the real original
        order.Apply(order.PlanOriginalNames(game.Scan()), []);
        Assert.Equal(before, Xml("a"));
    }

    [Theory]
    [InlineData("Baby's \"best\" > mod")]
    [InlineData("Baby&apos;s &#39;best&#39; &quot;mod&quot; &amp; more")]
    [InlineData("  Spaces, é\r\n ")]
    public void Names_come_back_byte_for_byte_however_they_were_written(string written)
    {
        game.AddMod("a", rawXml: $"<metadata><name>{written}</name><id>1</id></metadata>"); game.AddMod("b", "Berry");
        var file = Path.Combine(game.Paths.ModsDir, "a", "metadata.xml");
        var before = File.ReadAllBytes(file);
        var order = Open();
        order.Apply(order.Plan(In("b", "a")), ["b", "a"])();   // save and undo
        Assert.Equal(before, File.ReadAllBytes(file));
        order.Apply(order.Plan(In("b", "a")), ["b", "a"]);
        order = Open(); order.Apply(order.Plan(In("a", "b")), ["a", "b"]);
        order = Open(); order.Apply(order.PlanOriginalNames(game.Scan()), []);
        Assert.Equal(before, File.ReadAllBytes(file));
    }

    [Fact]
    public void Name_put_back_by_an_update_shows_the_chosen_order_as_unsaved()
    {
        game.AddMod("a", "Apple"); game.AddMod("b", "Berry");
        var order = Open(); order.Apply(order.Plan(In("b", "a")), ["b", "a"]);
        game.AddMod("b", "Berry 2");
        order = Open();
        var chosen = order.Chosen(game.Scan());
        Assert.Equal(["b", "a"], Folders(chosen));
        Assert.True(order.Differs(chosen));
        Assert.Equal("Berry 2", order.OriginalName(chosen[0]));
        order.KeepCurrent(game.Scan());
        Assert.False(Open().Differs(Open().Chosen(game.Scan())));
    }

    [Fact]
    public void New_mods_do_not_make_the_order_unsaved()
    {
        game.AddMod("a", "Apple"); game.AddMod("b", "Berry");
        var order = Open(); order.Apply(order.Plan(In("b", "a")), ["b", "a"]);
        game.AddMod("lib", "!lib"); game.AddMod("z", "Zoo");
        var chosen = order.Chosen(game.Scan());
        Assert.Equal(["lib", "b", "a", "z"], Folders(chosen));
        Assert.False(order.Differs(chosen));
    }

    [Fact]
    public void Apply_while_running_or_with_a_locked_file_changes_nothing()
    {
        game.AddMod("a", "Apple"); game.AddMod("b", "Berry"); game.AddMod("c", "Cherry");
        var before = new[] { "a", "b", "c" }.Select(Xml).ToArray();
        var order = Open(); var chosen = In("c", "b", "a");
        isaac.Running = true;
        Assert.Throws<GameRunningException>(() => order.Apply(order.Plan(chosen), Folders(chosen)));
        isaac.Running = false;
        using (File.Open(Path.Combine(game.Paths.ModsDir, "a", "metadata.xml"), FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.ThrowsAny<Exception>(() => order.Apply(order.Plan(chosen), Folders(chosen)));
        Assert.Equal(before, new[] { "a", "b", "c" }.Select(Xml));
        Assert.Equal(["a", "b", "c"], Folders(Open().Chosen(game.Scan())));
    }

    [Fact]
    public void Broken_and_protected_mods_are_left_alone()
    {
        game.AddMod("a", "Apple"); game.AddMod("bad", rawXml: "<metadata><name>x"); game.AddMod("keep", "Keep me", "77");
        var order = Open(); var chosen = In("keep", "bad", "a");
        Assert.Equal(["a"], order.Plan(chosen).Select(r => r.Mod.Folder));
        Assert.False(order.Differs(chosen));
    }

    [Theory]
    [InlineData("<metadata>\r\n\t<!-- <name>no</name> --><description><![CDATA[<name>no</name>]]></description><name >Old é</name><id>1</id></metadata>")]
    [InlineData("<?xml version='1.0' encoding='utf-8'?><metadata><id>é</id><name></name></metadata>")]
    public void Rename_touches_only_the_name(string xml)
    {
        var changed = Encoding.UTF8.GetString(MetadataName.Replace(Encoding.UTF8.GetBytes(xml), "New & ü"));
        Assert.Contains(">New &amp; ü</name>", changed);
        Assert.Equal(xml.Length - (xml.Contains("Old") ? 5 : 0) + "New &amp; ü".Length, changed.Length);
    }

    [Fact]
    public void Rename_refuses_what_it_cannot_do_safely()
    {
        Assert.Throws<InvalidDataException>(() => MetadataName.Replace("<metadata><name/></metadata>"u8.ToArray(), "x"));
        Assert.Throws<InvalidDataException>(() => MetadataName.Replace(Encoding.Latin1.GetBytes("<?xml version='1.0' encoding='iso-8859-1'?><metadata><name>a</name></metadata>"), "ü"));
    }
}

public sealed class SorterTests
{
    static Mod M(string folder, string? id = null, string? name = null, params string[] tags) =>
        new(folder, "", name ?? folder, name ?? folder, id, "", "", tags, true, true, null, null);
    static readonly CommunityRules Rules = new(new() { ["framework"] = 0, ["libraries"] = 10, ["content"] = 20, ["music"] = 45 },
        [new ModRule(Id: "1", Group: "framework"), new ModRule(Id: "2", Group: "framework", After: ["1"]), new ModRule(Tag: "Sounds", Group: "music"),
         new ModRule(Id: "8", Group: "content", After: ["9"]), new ModRule(Id: "9", Group: "content", After: ["8"])], [["2", "22"]]);
    static SortResult Sort(Mod[] mods, params (string Mod, string Needs)[] needs) =>
        Sorter.Sort(mods, Rules, m => needs.Where(n => n.Mod == m.Folder).Select(n => n.Needs), m => m.Name);
    static string Folders(SortResult r) => string.Join(" ", r.Order.Select(m => m.Folder));

    [Fact]
    public void Groups_sort_and_mods_without_a_rule_keep_their_order() =>
        Assert.Equal("api menu !lib z a song", Folders(Sort([M("song", tags: "Sounds"), M("z"), M("menu", "2"), M("a"), M("!lib"), M("api", "1")])));

    [Fact]
    public void Requirements_come_first_even_for_early_mods()
    {
        var result = Sort([M("menu", "2"), M("x"), M("base", "5")], ("menu", "5"));
        Assert.Equal("base menu x", Folders(result));
        Assert.Equal("Loads after base, which it needs.", result.Reasons["menu"]);
    }

    [Fact]
    public void Loops_drop_the_weaker_rule_and_say_so()
    {
        var result = Sort([M("p", "8"), M("q", "9")], ("p", "9"));
        Assert.Equal("q p", Folders(result));
        Assert.Equal(["q after p"], result.Dropped);
    }

    [Fact]
    public void Sorting_twice_changes_nothing()
    {
        var once = Sort([M("song", tags: "Sounds"), M("menu", "22"), M("x"), M("api", "1")], ("x", "2"));
        Assert.Equal(Folders(once), Folders(Sort([.. once.Order], ("x", "2"))));
    }

    [Fact]
    public void Built_in_rules_load()
    {
        Assert.True(CommunityRules.BuiltIn.Mods.Count > 80);
        Assert.Equal("framework", CommunityRules.BuiltIn.For(M("minimapi_1978904635", "1978904635"))!.Group);
        Assert.True(CommunityRules.BuiltIn.KeepsName(M("x", "3639995205")));
        Assert.False(CommunityRules.BuiltIn.KeepsName(M("local")));
    }
}

public sealed class ModChecksTests : IDisposable
{
    readonly FakeGame game = new();
    public void Dispose() => game.Dispose();
    static readonly CommunityRules Rules = new([], [], [["2", "22"]]);
    readonly Dictionary<string, RequiredItem[]> steam = [];
    IReadOnlyList<Issue> Issues(string folder, LaunchMode mode = LaunchMode.Repentogon)
    {
        var mods = LoadOrder.Current(game.Scan());
        return new ModChecks(Rules, m => steam.GetValueOrDefault(m.Folder)).Find(mods, new OverlapFinder().Find(mods.Where(m => m.Enabled)), mode)[folder];
    }
    void AddFile(string mod, string path, string text)
    {
        var full = Path.Combine(game.Paths.ModsDir, mod, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!); File.WriteAllText(full, text);
    }

    [Fact]
    public void Requirement_missing_off_late_or_fine()
    {
        game.AddMod("a", "A", "1"); steam["a"] = [new("2", "[REP] Lib")];
        Assert.Equal(("Needs Lib", "2"), (Assert.Single(Issues("a")).Short, Issues("a")[0].MissingId));
        game.AddMod("lib", "B lib", "2", enabled: false);
        Assert.Equal("It needs B lib, which is off.", Assert.Single(Issues("a")).Text);
        game.AddMod("other", "!B2", "22");
        Assert.Empty(Issues("a"));   // an interchangeable one is on
        Directory.Delete(Path.Combine(game.Paths.ModsDir, "other"), true);
        File.Delete(Path.Combine(game.Paths.ModsDir, "lib", "disable.it"));
        Assert.Equal(IssueLevel.Warning, Assert.Single(Issues("a")).Level);   // B lib loads after A
    }

    [Fact]
    public void Repentogon_requirement_follows_the_launch_mode()
    {
        game.AddMod("a"); steam["a"] = [new(SteamRequirements.RepentogonId, "REPENTOGON: x")];
        Assert.Empty(Issues("a"));
        Assert.Equal("Needs REPENTOGON", Assert.Single(Issues("a", LaunchMode.Vanilla)).Short);
    }

    [Fact]
    public void Overlap_needs_different_contents_and_skips_shared_menus()
    {
        game.AddMod("a"); game.AddMod("b"); game.AddMod("off", enabled: false);
        AddFile("a", "resources/gfx/x.png", "1"); AddFile("b", "resources-dlc3/gfx/X.png", "2"); AddFile("off", "resources/gfx/x.png", "3");
        AddFile("a", "resources/gfx/same.png", "1"); AddFile("b", "resources/gfx/same.png", "1");
        AddFile("a", "resources/gfx/ui/deadseascrolls/f.png", "1"); AddFile("b", "resources/gfx/ui/deadseascrolls/f.png", "2");
        var issue = Assert.Single(Issues("a"));
        Assert.Equal((IssueLevel.Note, "Overlaps b"), (issue.Level, issue.Short));
        Assert.Contains("gfx/x.png", issue.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(Issues("off"));
    }

    [Fact]
    public void Author_says_incompatible_only_counts_links_under_that_heading()
    {
        const string text = "[h1] Works with [/h1] [url=https://steamcommunity.com/sharedfiles/filedetails/?id=5]x[/url]\n[h1] Incompatibilities [/h1]\n[*] [url=https://steamcommunity.com/sharedfiles/filedetails/?id=6]y[/url] bad\n[h2]Thanks[/h2] https://steamcommunity.com/sharedfiles/filedetails/?id=7";
        Assert.Equal(["6"], ModChecks.SaidIncompatible(text));
        game.AddMod("a", rawXml: $"<metadata><name>a</name><description>{text}</description></metadata>"); game.AddMod("y", "y", "6"); game.AddMod("x", "x", "5");
        Assert.Equal("Clashes with y", Assert.Single(Issues("a")).Short);
        Assert.Equal("Clashes with a", Assert.Single(Issues("y")).Short);
        Assert.Empty(Issues("x"));
    }
}

public sealed class SteamRequirementsTests : IDisposable
{
    sealed class Steam(Func<string, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop) => Task.FromResult(answer(request.RequestUri!.Query));
    }
    readonly FakeGame game = new();
    public void Dispose() => game.Dispose();
    const string Page = """
        <div class="workshopItemTitle">Mod</div>
        <div class="requiredItemsContainer" id="RequiredItems">
            <a href="https://steamcommunity.com/workshop/filedetails/?id=3127536138" target="_blank" data-subscribed="0">
                <div class="requiredItem">
                    REPENTOGON: Isaac Script Extender </div>
            </a>
            <a href="https://steamcommunity.com/workshop/filedetails/?id=1978904635" target="_blank">
                <div class="requiredItem"> MiniMAPI &amp; more </div>
            </a>
        </div></div><a href="https://steamcommunity.com/sharedfiles/filedetails/?id=1">other</a>
        """;
    SteamRequirements Open(Func<string, HttpResponseMessage> answer) => new(Path.Combine(game.Root, "data"), new HttpClient(new Steam(answer)), TimeProvider.System, TimeSpan.Zero);

    [Fact]
    public void Parse_reads_required_items()
    {
        Assert.Equal([new("3127536138", "REPENTOGON: Isaac Script Extender"), new("1978904635", "MiniMAPI & more")], SteamRequirements.Parse(Page)!);
        Assert.Empty(SteamRequirements.Parse("<div class=\"workshopItemTitle\">")!);
        Assert.Null(SteamRequirements.Parse("<html>Error</html>"));
    }

    [Fact]
    public async Task Check_remembers_answers_and_keeps_them_when_Steam_fails()
    {
        game.AddMod("a", id: "10"); game.AddMod("local", id: "");
        var steam = Open(_ => new() { Content = new StringContent(Page) });
        Assert.Null(steam.Of(game.Mod("a")));
        Assert.Equal(new RequirementCheck(1, null), await steam.Check(steam.Waiting(game.Scan()), null, default));
        game.AddMod("b", id: "11");
        var later = Open(_ => new(System.Net.HttpStatusCode.TooManyRequests));
        Assert.Equal(["b"], later.Waiting(game.Scan()).Select(m => m.Folder));   // goes on where it stopped
        var answers = 0;
        var busy = Open(_ => ++answers < 4 ? new(System.Net.HttpStatusCode.TooManyRequests) : new() { Content = new StringContent(Page) });
        var rests = 0;
        Assert.Equal(new RequirementCheck(1, null), await busy.Check(busy.Waiting(game.Scan()), (_, resting) => rests += resting ? 1 : 0, default));
        Assert.Equal(3, rests);
        game.AddMod("c", id: "12"); later = Open(_ => new(System.Net.HttpStatusCode.TooManyRequests));
        Assert.Contains("slow down", (await later.Check(later.Waiting(game.Scan()), null, default)).Problem);
        Assert.Equal(2, later.Of(game.Mod("a"))!.Count);
        Assert.Null(later.Of(game.Mod("local")));
    }
}
