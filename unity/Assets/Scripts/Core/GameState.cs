using System.Collections.Generic;

namespace RoadLife.Core
{
    public enum Status { Play, Win, Crash }
    public enum Hit { None, Player, Stroller, Kid }

    public readonly struct Pushable
    {
        public readonly Cell At; public readonly Kind Kind;
        public Pushable(Cell at, Kind kind) { At = at; Kind = kind; }
    }

    public readonly struct Vehicle
    {
        public readonly int Id, Lane, Index; // Index: which cell of its lane it is on
        public Vehicle(int id, int lane, int index) { Id = id; Lane = lane; Index = index; }
    }

    // One moment of play. Rules.Step never changes the state it is given, so undo is just keeping the old ones.
    public class GameState
    {
        public Cell Player;
        public Move Facing = Move.Up;
        public List<Pushable> Pushables = new List<Pushable>();
        public List<Cell> Kids = new List<Cell>();
        public List<Vehicle> Cars = new List<Vehicle>();
        public int Tick, Steps, NextCarId = 1;
        public int Pushed = -1; // which pushable the last step moved, or -1
        public Status Status;
        public Hit Hit;

        public GameState Copy()
        {
            var s = (GameState)MemberwiseClone();
            s.Pushables = new List<Pushable>(Pushables); s.Kids = new List<Cell>(Kids); s.Cars = new List<Vehicle>(Cars);
            return s;
        }
    }
}
