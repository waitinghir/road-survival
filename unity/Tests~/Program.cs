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
        // the hints: from many moments of random play, a way that is found has to lead home
        var random = new Random(5); var clock = new System.Diagnostics.Stopwatch();
        foreach (var L in levels.Values)
        {
            var solver = new Solver(L); var n = new int[3]; double worst = 0; if (solver.Find(Rules.Begin(L), 60000, out var first) != Solver.Answer.Found || first.Count != L.Data.par) { Console.WriteLine($"{L.Data.id}: the hint from the start is off"); return 1; }
            for (int g = 0; g < 12; g++)
            {
                var t = Rules.Begin(L); for (int i = 0; i < g * 2; i++) { var x = Rules.Step(L, t, i < g ? first[i % first.Count] : (Move)random.Next(5)); if (x != null && x.Status == Status.Play) t = x; }
                clock.Restart(); var a = solver.Find(t, 60000, out var way); worst = Math.Max(worst, clock.Elapsed.TotalMilliseconds); n[(int)a]++; if (a != Solver.Answer.Found) continue; foreach (var m in way) { t = Rules.Step(L, t, m); if (t == null) break; } if (t == null || t.Status != Status.Win) { Console.WriteLine($"{L.Data.id}: a hint doesn't lead home"); return 1; }
            }
            Console.WriteLine($"{L.Data.id}: hints {n[0]} found, {n[1]} hopeless, {n[2]} unknown, slowest {worst:0} ms");
        }
        return count.Count == levels.Count ? 0 : 1;
    }
}
