namespace BasementKeeper.Core;

/// <param name="Reasons">Why each mod is where it is, by folder.</param>
/// <param name="Dropped">Rules that were ignored because they contradict stronger ones.</param>
public sealed record SortResult(IReadOnlyList<Mod> Order, IReadOnlyDictionary<string, string> Reasons, IReadOnlyList<string> Dropped);

public static class Sorter
{
    /// <param name="current">In today's load order. Mods without a rule keep their place among each other.</param>
    /// <param name="ownName">The author's name. Starting with "!" is how authors ask to load early.</param>
    public static SortResult Sort(IReadOnlyList<Mod> current, CommunityRules rules, Func<Mod, IEnumerable<string>> requires, Func<Mod, string> ownName)
    {
        var reasons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var dropped = new List<string>();
        var priority = new int[current.Count];
        var ruleOf = current.Select(rules.For).ToArray();
        for (var i = 0; i < current.Count; i++)
        {
            if (ruleOf[i]?.Group is { } group && rules.Groups.TryGetValue(group, out var p)) (priority[i], reasons[current[i].Folder]) = (p, $"Community rules: {group} group.");
            else if (ownName(current[i]).TrimStart().StartsWith('!')) (priority[i], reasons[current[i].Folder]) = (rules.Groups.GetValueOrDefault("libraries", 10), "No rule. Its author asks to load early.");
            else (priority[i], reasons[current[i].Folder]) = (rules.Groups.GetValueOrDefault("content", 20), "No rule, so it keeps its place.");
        }

        var later = Enumerable.Range(0, current.Count).Select(_ => new HashSet<int>()).ToArray();
        // Strongest first. A weaker rule that would close a loop is dropped.
        for (var i = 0; i < current.Count; i++)
            foreach (var id in requires(current[i]).Concat(ruleOf[i]?.Requires ?? []))
                foreach (var need in With(id)) Link(need, i, $"Loads after {current[need].DisplayName}, which it needs.");
        for (var i = 0; i < current.Count; i++)
        {
            foreach (var id in ruleOf[i]?.After ?? []) foreach (var first in With(id)) Link(first, i, $"Community rules: after {current[first].DisplayName}.");
            foreach (var id in ruleOf[i]?.Before ?? []) foreach (var second in With(id)) Link(i, second, $"Community rules: after {current[i].DisplayName}.");
        }

        // What an early mod needs must be early too.
        for (var changed = true; changed;)
        {
            changed = false;
            for (var i = 0; i < current.Count; i++)
                foreach (var next in later[i])
                    if (priority[i] > priority[next]) { priority[i] = priority[next]; changed = true; }
        }

        var waiting = new int[current.Count];
        foreach (var next in later.SelectMany(s => s)) waiting[next]++;
        var ready = new PriorityQueue<int, (int, int)>();
        for (var i = 0; i < current.Count; i++) if (waiting[i] == 0) ready.Enqueue(i, (priority[i], i));
        var order = new List<Mod>(current.Count);
        while (ready.TryDequeue(out var i, out _))
        {
            order.Add(current[i]);
            foreach (var next in later[i]) if (--waiting[next] == 0) ready.Enqueue(next, (priority[next], next));
        }
        return new SortResult(order, reasons, dropped);

        IEnumerable<int> With(string id) => Enumerable.Range(0, current.Count).Where(n => rules.Covers(current[n].WorkshopId, id));

        void Link(int first, int second, string why)
        {
            if (first == second) return;
            if (Reaches(second, first)) { dropped.Add($"{current[second].DisplayName} after {current[first].DisplayName}"); return; }
            if (later[first].Add(second)) reasons[current[second].Folder] = why;
        }

        bool Reaches(int from, int to)
        {
            var seen = new HashSet<int> { from };
            var todo = new Stack<int>([from]);
            while (todo.TryPop(out var at))
            {
                if (at == to) return true;
                foreach (var next in later[at]) if (seen.Add(next)) todo.Push(next);
            }
            return false;
        }
    }
}
