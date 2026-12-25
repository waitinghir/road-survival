// Plays the games written by game/tools/unity-traces.js with the C# rules. Every step has to come out the same.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using RoadLife.Core;

static class Program
{
    static string Msg(GameState s) => s.Hit switch { Hit.Player => "car", Hit.Stroller => "stroller", Hit.Kid => "kid", _ => "-" };
    static string Sorted(IEnumerable<string> a) { var l = a.ToList(); l.Sort(string.CompareOrdinal); return string.Join(" ", l); }
    static string Show(Level L, GameState s) => string.Join(";", s.Status.ToString().ToLower(), Msg(s), s.Steps, s.Tick, s.Player, string.Join(" ", s.Kids),
        string.Join(" ", s.Pushables.Select(p => p.Kind.ToString().ToLower() + p.At)), Sorted(s.Cars.Select(c => c.Lane + ":" + c.Index)), Sorted(Rules.Danger(L, s, 3).Select(k => k.Key + "=" + k.Value)));

    static int Main(string[] args)
    {
        LevelData[] read(string f) => JsonSerializer.Deserialize<LevelBook>(File.ReadAllText(Path.Combine("unity", "Assets", "Resources", f)), new JsonSerializerOptions { IncludeFields = true }).levels;
        var levels = read("levels.json").Concat(read("path.json")).ToDictionary(d => d.id, d => new Level(d)); var count = new SortedDictionary<int, int[]>();
        GameState s = null;
        foreach (var line in File.ReadLines(args[0]))
        {
            var p = line.Split('|'); var id = int.Parse(p[0]); var L = levels[id]; if (!count.ContainsKey(id)) count[id] = new int[2]; string got;
            if (p[1] == "start") { s = Rules.Begin(L); got = Show(L, s); }
            else
            {
                var before = Show(L, s); var n = Rules.Step(L, s, p[1] switch { "U" => Move.Up, "D" => Move.Down, "L" => Move.Left, "R" => Move.Right, _ => Move.Wait });
                if (Show(L, s) != before) { Console.WriteLine(id + ": Step changed the state it was given"); return 1; }
                got = n == null ? "blocked" : Show(L, n); if (n != null) s = n;
            }
            if (got != p[2]) { Console.WriteLine($"{id} {p[1]}\n  web   {p[2]}\n  unity {got}"); return 1; }
            count[id][0]++; if (got.StartsWith("win")) count[id][1]++;
        }
        foreach (var k in count) Console.WriteLine($"{k.Key}: {k.Value[0]} steps the same, {k.Value[1]} wins");
        return count.Count == levels.Count ? 0 : 1;
    }
}
