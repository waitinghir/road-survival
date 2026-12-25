using System;
using System.Collections.Generic;

namespace RoadLife.Core
{
    public readonly struct Cell : IEquatable<Cell>
    {
        public readonly int X, Y;
        public Cell(int x, int y) { X = x; Y = y; }
        public static Cell operator +(Cell a, Cell b) => new Cell(a.X + b.X, a.Y + b.Y);
        public bool Equals(Cell o) => X == o.X && Y == o.Y;
        public override bool Equals(object o) => o is Cell c && Equals(c);
        public override int GetHashCode() => X * 397 ^ Y;
        public static bool operator ==(Cell a, Cell b) => a.Equals(b);
        public static bool operator !=(Cell a, Cell b) => !a.Equals(b);
        public override string ToString() => X + "," + Y;
    }

    public enum Move { Wait, Up, Down, Left, Right }
    public enum Kind { Scooter, Car, Sign, Plant, Bin, Cone, Stroller }

    public class Lane
    {
        public int Id, Speed;
        public string Spawn;
        public char GateAxis; // 'h', 'v', or '\0' for the way the car is heading
        public Cell[] Cells;
    }

    public class Parked { public Cell At; public Kind Kind; }

    // One level, read from its map. Nothing here changes while playing; what changes is in GameState.
    public class Level
    {
        // map letters: # building or planter, P shop entrance, G goal, . pavement, r road, Z zebra, I junction, H planted median, ^ step
        public readonly LevelData Data;
        public readonly int W, H;
        public readonly char[,] Tiles;
        public readonly Cell Start;
        public readonly List<Parked> Parked = new List<Parked>();
        public readonly List<Pushable> Pushables = new List<Pushable>();
        public readonly List<Cell> Kids = new List<Cell>();
        public readonly Lane[] Lanes;
        public readonly HashSet<Cell> LaneCells = new HashSet<Cell>();
        public readonly bool HasStroller;

        public Level(LevelData d)
        {
            Data = d; H = d.map.Length; W = d.map[0].Length; Tiles = new char[W, H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    char ch = d.map[y][x], under = '.'; var at = new Cell(x, y);
                    switch (ch)
                    {
                        case '@': Start = at; break;
                        case 's': Parked.Add(new Parked { At = at, Kind = Kind.Scooter }); break;
                        case 'C': Parked.Add(new Parked { At = at, Kind = Kind.Car }); break;
                        case 'c': Parked.Add(new Parked { At = at, Kind = Kind.Car }); under = 'r'; break;
                        case 'n': Pushables.Add(new Pushable(at, Kind.Sign)); break;
                        case 'u': Pushables.Add(new Pushable(at, Kind.Plant)); break;
                        case 'b': Pushables.Add(new Pushable(at, Kind.Bin)); break;
                        case 'o': Pushables.Add(new Pushable(at, Kind.Cone)); under = 'r'; break;
                        case 'B': Pushables.Add(new Pushable(at, Kind.Stroller)); HasStroller = true; break;
                        default: under = ch; break;
                    }
                    Tiles[x, y] = under;
                }
            Lanes = new Lane[d.lanes.Length];
            for (int i = 0; i < Lanes.Length; i++)
            {
                var ld = d.lanes[i]; var cells = new List<Cell> { new Cell(ld.path[0].x, ld.path[0].y) };
                for (int k = 1; k < ld.path.Length; k++)
                {
                    var end = new Cell(ld.path[k].x, ld.path[k].y);
                    while (cells[cells.Count - 1] != end)
                    {
                        var c = cells[cells.Count - 1];
                        cells.Add(new Cell(c.X + Math.Sign(end.X - c.X), c.Y + Math.Sign(end.Y - c.Y)));
                    }
                }
                Lanes[i] = new Lane { Id = i, Speed = Math.Max(1, ld.speed), Spawn = ld.spawn, GateAxis = string.IsNullOrEmpty(ld.gateAxis) ? '\0' : ld.gateAxis[0], Cells = cells.ToArray() };
                LaneCells.UnionWith(cells);
            }
            if (d.kids != null) foreach (var k in d.kids) Kids.Add(new Cell(k.x, k.y));
        }

        public char Tile(Cell c) => c.X < 0 || c.Y < 0 || c.X >= W || c.Y >= H ? '#' : Tiles[c.X, c.Y];
        public bool IsParked(Cell c) { foreach (var p in Parked) if (p.At == c) return true; return false; }

        public int Cycle => Data.light == null || Data.light.g <= 0 ? 0 : 2 * Data.light.g + 2 * Data.light.r; // how long the light takes to come round
        // is the light green for traffic on this axis?
        public bool Green(int tick, char axis)
        {
            var l = Data.light; if (l == null || l.g <= 0) return true;
            int len = 2 * l.g + 2 * l.r, t = ((tick + l.offset) % len + len) % len;
            return axis == 'v' ? t < l.g : t >= l.g + l.r && t < 2 * l.g + l.r;
        }
    }
}
