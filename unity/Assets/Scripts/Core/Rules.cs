using System;
using System.Collections.Generic;

namespace RoadLife.Core
{
    // The rules of the game, ported from game/core.js (the options the shipped levels use). You move one step, then every car
    // drives at its fixed speed. `npm run unity:test` plays the same moves in both versions and compares every step.
    public static class Rules
    {
        const string Walkable = ".rIZGP^", PushOnto = ".Pr", StrollerOnto = ".PrZIG", Junction = "IZ";
        static readonly Cell[] Deltas = { new Cell(0, 0), new Cell(0, -1), new Cell(0, 1), new Cell(-1, 0), new Cell(1, 0) };
        public static Cell Delta(Move m) => Deltas[(int)m];

        public static GameState Begin(Level L)
        {
            var s = new GameState { Player = L.Start };
            s.Pushables.AddRange(L.Pushables); s.Kids.AddRange(L.Kids);
            for (int i = 0; i < L.Data.warm; i++) Traffic(L, s, false);
            return s;
        }

        // the state after one move, or null if the way is blocked (then no turn is spent)
        public static GameState Step(Level L, GameState from, Move move)
        {
            if (from.Status != Status.Play) return null;
            var s = from.Copy(); s.Pushed = -1;
            if (move != Move.Wait)
            {
                Cell d = Delta(move), to = s.Player + d;
                if (!Walkable.Contains(L.Tile(to)) || L.IsParked(to) || s.Kids.Contains(to)) return null;
                // nobody goes in at the door while a child is still on the road
                if (s.Kids.Count > 0 && !L.HasStroller && L.Tile(to) == 'G')
                {
                    if (L.LaneCells.Contains(s.Player)) return null;
                    for (int i = 0; i < s.Kids.Count - 1; i++) if (L.LaneCells.Contains(s.Kids[i])) return null;
                }
                if (CarAt(L, s, to)) return null;
                int pi = s.Pushables.FindIndex(p => p.At == to);
                if (pi >= 0)
                {
                    Cell b = to + d; bool stroller = s.Pushables[pi].Kind == Kind.Stroller;
                    // a stroller can roll onto the road, but not over a step; everything else stays on the pavement
                    if (stroller ? !StrollerOnto.Contains(L.Tile(b)) || L.Tile(to) == '^' : !PushOnto.Contains(L.Tile(b)) || L.LaneCells.Contains(b)) return null;
                    if (s.Pushables.Exists(p => p.At == b) || s.Kids.Contains(b) || L.IsParked(b) || CarAt(L, s, b)) return null;
                    s.Pushables[pi] = new Pushable(b, s.Pushables[pi].Kind); s.Pushed = pi;
                }
                for (int i = s.Kids.Count - 1; i >= 0; i--) s.Kids[i] = i > 0 ? s.Kids[i - 1] : s.Player;
                s.Player = to; s.Facing = move;
            }
            s.Steps++;
            Cell mustGetHome = L.HasStroller ? s.Pushables.Find(p => p.Kind == Kind.Stroller).At : s.Player;
            if (L.Tile(mustGetHome) == 'G') { s.Status = Status.Win; return s; }
            Traffic(L, s, true);
            return s;
        }

        static bool CarAt(Level L, GameState s, Cell c) { foreach (var v in s.Cars) if (L.Lanes[v.Lane].Cells[v.Index] == c) return true; return false; }

        static void Traffic(Level L, GameState s, bool withPlayer)
        {
            var taken = new HashSet<Cell>(); foreach (var v in s.Cars) taken.Add(L.Lanes[v.Lane].Cells[v.Index]);
            var blocked = new HashSet<Cell>(); foreach (var p in L.Parked) blocked.Add(p.At);
            foreach (var p in s.Pushables) if (p.Kind != Kind.Stroller) blocked.Add(p.At);
            int maxSpeed = 1; foreach (var l in L.Lanes) maxSpeed = Math.Max(maxSpeed, l.Speed);
            // fast cars take their cells one at a time, so nobody jumps over anybody
            for (int sub = 0; sub < maxSpeed; sub++)
                foreach (var lane in L.Lanes)
                {
                    if (sub >= lane.Speed) continue;
                    var mine = s.Cars.FindAll(v => v.Lane == lane.Id); mine.Sort((a, b) => b.Index - a.Index); // the car in front goes first
                    foreach (var v in mine)
                    {
                        int at = s.Cars.FindIndex(o => o.Id == v.Id); Cell cur = lane.Cells[v.Index];
                        if (v.Index == lane.Cells.Length - 1) { taken.Remove(cur); s.Cars.RemoveAt(at); continue; }
                        Cell next = lane.Cells[v.Index + 1];
                        char axis = lane.GateAxis != '\0' ? lane.GateAxis : next.X != cur.X ? 'h' : 'v';
                        if (!Junction.Contains(L.Tile(cur)) && Junction.Contains(L.Tile(next)) && !L.Green(s.Tick, axis)) continue;
                        if (taken.Contains(next) || blocked.Contains(next)) continue;
                        if (withPlayer) Check(s, next);
                        taken.Remove(cur); taken.Add(next); s.Cars[at] = new Vehicle(v.Id, v.Lane, v.Index + 1);
                    }
                }
            foreach (var lane in L.Lanes)
            {
                if (string.IsNullOrEmpty(lane.Spawn) || lane.Spawn[s.Tick % lane.Spawn.Length] == '0' || !taken.Add(lane.Cells[0])) continue;
                s.Cars.Add(new Vehicle(s.NextCarId++, lane.Id, 0));
                if (withPlayer) Check(s, lane.Cells[0]);
            }
            s.Tick++;
        }

        // a car has just driven into this cell: who was standing there?
        static void Check(GameState s, Cell c)
        {
            if (s.Status != Status.Play) return;
            if (s.Player == c) s.Hit = Hit.Player;
            else if (s.Pushables.Exists(p => p.Kind == Kind.Stroller && p.At == c)) s.Hit = Hit.Stroller;
            else if (s.Kids.Contains(c)) s.Hit = Hit.Kid;
            else return;
            s.Status = Status.Crash;
        }

        // for each cell a car will drive into within n turns: in how many turns. 1 = red, you are hit if you end your move there
        public static Dictionary<Cell, int> Danger(Level L, GameState state, int n)
        {
            var found = new Dictionary<Cell, int>(); var s = state.Copy(); s.Status = Status.Play;
            void Mark(Lane lane, int from, int to, int k) { for (int i = from; i <= to; i++) if (!found.ContainsKey(lane.Cells[i])) found[lane.Cells[i]] = k; }
            for (int k = 1; k <= n; k++)
            {
                var before = new Dictionary<int, Vehicle>(); foreach (var v in s.Cars) before[v.Id] = v;
                Traffic(L, s, false);
                foreach (var v in s.Cars) { Mark(L.Lanes[v.Lane], before.TryGetValue(v.Id, out var o) ? o.Index + 1 : 0, v.Index, k); before.Remove(v.Id); }
                // cars that left the map still crossed the cells up to its edge
                foreach (var v in before.Values) { var lane = L.Lanes[v.Lane]; Mark(lane, v.Index + 1, lane.Cells.Length - 1, k); }
            }
            return found;
        }

        // the fewest steps possible, or close to it, is three stars
        public static int Stars(LevelData d, int steps) => steps <= d.par + 2 ? 3 : steps <= d.par + 10 ? 2 : 1;
    }
}
