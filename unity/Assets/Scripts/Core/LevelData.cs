using System;

namespace RoadLife.Core
{
    // The shape of Resources/levels.json, which `npm run build` writes from game/proto-levels.js. Never edit that file by hand.
    // Plain public fields only, so Unity's JsonUtility can read it.
    [Serializable] public class LevelBook { public LevelData[] levels; }

    [Serializable]
    public class LevelData
    {
        public int id;
        public int par;          // fewest steps, found by the solver
        public string way;       // the shortest solution, one letter per step (U D L R, . = wait)
        public string name, goal, issue, intro, tip, fact;
        public string[] map;
        public int warm = 24;    // ticks of traffic before the first move
        public LaneData[] lanes;
        public CellData[] kids;  // the line of children, nearest first
        public LightData light;  // light.g == 0: no traffic light
        public SignalData[] signals; // where the lights stand (for drawing only)
    }

    [Serializable]
    public class LaneData
    {
        public CellData[] path;  // corner points, in driving order
        public string spawn;     // one character per tick: '0' nothing, '1' a car
        public int speed = 1;    // cells per tick
        public string gateAxis;  // "h" or "v": obey the light of that axis whatever way the car is heading; "" = its own axis
    }

    [Serializable] public class CellData { public int x, y; }
    [Serializable] public class LightData { public int g, r, offset; }
    [Serializable] public class SignalData { public int x, y; public string axis; }
}
