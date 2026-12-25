using System;
using System.Collections.Generic;

namespace RoadLife.Core
{
    // Finds the way home from any moment of a level, for the hints. Safe to run on another thread: it only reads the level.
    public class Solver
    {
        public enum Answer { Found, Dead, Unknown } // Dead: nobody gets home from here any more; Unknown: too many positions to look at
        static readonly Move[] Moves = { Move.Wait, Move.Left, Move.Up, Move.Down, Move.Right };
        readonly Level L; readonly int period = 1; readonly List<Move> way = new List<Move>(); readonly Dictionary<ulong, int> known = new Dictionary<ulong, int>();

        public Solver(Level level)
        {
            L = level; foreach (var l in L.Lanes) if (!string.IsNullOrEmpty(l.Spawn)) period = Lcm(period, l.Spawn.Length); if (L.Cycle > 0) period = Lcm(period, L.Cycle);
            // the shortest way, worked out when the game was built: whoever meets it can follow it from there
            var s = Rules.Begin(L); foreach (char c in L.Data.way ?? "") { known[Key(s)] = way.Count; var m = Read(c); way.Add(m); s = Rules.Step(L, s, m); if (s == null) { way.Clear(); known.Clear(); break; } }
        }
        public static Move Read(char c) => c == 'U' ? Move.Up : c == 'D' ? Move.Down : c == 'L' ? Move.Left : c == 'R' ? Move.Right : Move.Wait;
        static int Lcm(int a, int b) { int x = a, y = b; while (y != 0) (x, y) = (y, x % y); return a / x * b; }

        static ulong Mix(ulong x) { x += 0x9E3779B97F4A7C15UL; x = (x ^ x >> 30) * 0xBF58476D1CE4E5B9UL; x = (x ^ x >> 27) * 0x94D049BB133111EBUL; return x ^ x >> 31; }
        static ulong At(Cell c, int what) => Mix((ulong)(c.X + 1) | (ulong)(c.Y + 1) << 8 | (ulong)what << 16);
        ulong Key(GameState s)
        {
            ulong k = At(s.Player, 1); for (int i = 0; i < s.Kids.Count; i++) k += At(s.Kids[i], 10 + i); foreach (var p in s.Pushables) k += At(p.At, 100 + (int)p.Kind);
            foreach (var c in s.Cars) k += Mix((ulong)c.Index | (ulong)c.Lane << 8 | 1UL << 40); return Mix(k + Mix((ulong)(s.Tick % period) | 1UL << 50));
        }

        public Answer Find(GameState from, int limit, out List<Move> path)
        {
            path = null; if (from.Status != Status.Play) return Answer.Dead; var seen = new HashSet<ulong>(); var states = new List<GameState>(); var back = new List<int>(); var by = new List<Move>();
            List<Move> Trace(int i) { var o = new List<Move>(); for (; i > 0; i = back[i]) o.Add(by[i]); o.Reverse(); return o; }
            seen.Add(Key(from)); states.Add(from); back.Add(-1); by.Add(Move.Wait);
            for (int i = 0; i < states.Count; i++)
            {
                var s = states[i]; if (known.TryGetValue(Key(s), out int at)) { path = Trace(i); path.AddRange(way.GetRange(at, way.Count - at)); return Answer.Found; }
                foreach (var m in Moves)
                {
                    var n = Rules.Step(L, s, m); if (n == null || n.Status == Status.Crash) continue; if (n.Status == Status.Win) { path = Trace(i); path.Add(m); return Answer.Found; }
                    if (seen.Add(Key(n))) { states.Add(n); back.Add(i); by.Add(m); }
                }
                states[i] = null; if (states.Count > limit) return Answer.Unknown;
            }
            return Answer.Dead;
        }
    }
}
