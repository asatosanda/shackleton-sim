using System;
using System.Collections.Generic;

namespace Shackleton.Core
{
    /// <summary>
    /// How digging, dumping and wheels have changed the ground, on a 5 cm grid that exists only where
    /// something has changed. Heights are whole numbers, so soil that moves is never lost to rounding.
    /// See docs/design/digging.md.
    /// </summary>
    public sealed class SoilLayer
    {
        public const double Cell = 0.05;
        /// <summary>Height steps per meter.</summary>
        public const int PerMeter = 65536;
        /// <summary>Cubic meters in one height step on one grid point.</summary>
        public const double VolumeStep = Cell * Cell / PerMeter;
        public const int BlockSide = 16;
        const int Shift = 6, ChunkSide = 1 << Shift, Mask = ChunkSide - 1;

        // Loose soil slides where it is steeper than its friction angle, 35 degrees.
        const double Repose = 0.70020754, Diagonal = 1.4142135623730951;
        const int SlidesPerTick = 3000, SmallestSlide = 16;

        sealed class Chunk
        {
            /// <summary>Soil added or taken away, and how far wheels have pressed the surface down.</summary>
            public readonly int[] Moved = new int[ChunkSide * ChunkSide], Rut = new int[ChunkSide * ChunkSide];
            public double[] Natural;
            public int Version;
        }

        readonly IGround ground;
        readonly Dictionary<(int, int), Chunk> chunks = new Dictionary<(int, int), Chunk>();
        readonly Queue<(int, int)> unsettled = new Queue<(int, int)>();
        readonly HashSet<(int, int)> waiting = new HashSet<(int, int)>();
        Chunk recent;
        (int, int) recentKey;

        /// <summary>A running fingerprint of every change so far.</summary>
        public long Fingerprint { get; private set; }
        /// <summary>Counts changes, so a view can tell when to redraw.</summary>
        public int Version { get; private set; }
        public bool Settled => unsettled.Count == 0;

        public SoilLayer(IGround ground) => this.ground = ground;

        public static int Index(double position) => (int)Math.Floor(position / Cell + 0.5);

        Chunk Find(int col, int row, bool create)
        {
            var key = (col >> Shift, row >> Shift);
            if (recent != null && key == recentKey)
                return recent;
            if (!chunks.TryGetValue(key, out Chunk chunk))
            {
                if (!create)
                    return null;
                chunks[key] = chunk = new Chunk();
            }
            recent = chunk;
            recentKey = key;
            return chunk;
        }

        static int Slot(int col, int row) => (row & Mask) * ChunkSide + (col & Mask);

        int Moved(int col, int row)
        {
            Chunk chunk = Find(col, row, false);
            return chunk == null ? 0 : chunk.Moved[Slot(col, row)];
        }

        /// <summary>Change of the visible surface at a grid point, in height steps.</summary>
        public int Change(int col, int row)
        {
            Chunk chunk = Find(col, row, false);
            int i = Slot(col, row);
            return chunk == null ? 0 : chunk.Moved[i] - chunk.Rut[i];
        }

        /// <summary>
        /// Height change that carries a wheel: moved soil, without the ruts. A wheel's own sinkage
        /// already accounts for the rut under it.
        /// </summary>
        public double Support(double x, double y) => Blend(x, y, Moved);

        /// <summary>Height change of the visible surface at a map position, in meters.</summary>
        public double Surface(double x, double y) => Blend(x, y, Change);

        static double Blend(double x, double y, Func<int, int, int> at)
        {
            double u = x / Cell, v = y / Cell;
            int col = (int)Math.Floor(u), row = (int)Math.Floor(v);
            u -= col;
            v -= row;
            return ((at(col, row) * (1 - u) + at(col + 1, row) * u) * (1 - v)
                    + (at(col, row + 1) * (1 - u) + at(col + 1, row + 1) * u) * v) / PerMeter;
        }

        /// <summary>Height of the changed surface at a grid point, in meters.</summary>
        public double Height(int col, int row)
        {
            int i = Slot(col, row);
            Chunk chunk = Find(col, row, true);
            return Natural(chunk, col, row)[i] + (chunk.Moved[i] - chunk.Rut[i]) / (double)PerMeter;
        }

        double[] Natural(Chunk chunk, int col, int row)
        {
            if (chunk.Natural == null)
            {
                chunk.Natural = new double[ChunkSide * ChunkSide];
                ground.Heights((col & ~Mask) * Cell, (row & ~Mask) * Cell, ChunkSide, Cell, chunk.Natural);
            }
            return chunk.Natural;
        }

        /// <summary>Adds soil at a grid point, or takes it away.</summary>
        public void Move(int col, int row, int steps)
        {
            if (steps == 0)
                return;
            Chunk chunk = Find(col, row, true);
            chunk.Moved[Slot(col, row)] += steps;
            Note(chunk, col, row, steps);
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (waiting.Add((col + dx, row + dy)))
                        unsettled.Enqueue((col + dx, row + dy));
        }

        /// <summary>Presses a grid point down to a depth, unless it is already that deep.</summary>
        public void Press(int col, int row, int steps)
        {
            Chunk chunk = Find(col, row, true);
            int[] rut = chunk.Rut;
            int i = Slot(col, row);
            if (rut[i] >= steps)
                return;
            Note(chunk, col, row, rut[i] - steps);
            rut[i] = steps;
        }

        void Note(Chunk chunk, int col, int row, int steps)
        {
            chunk.Version = ++Version;
            unchecked
            {
                Fingerprint = (Fingerprint ^ ((long)col << 40 ^ (long)row << 20 ^ steps)) * 1099511628211L + 1;
            }
        }

        /// <summary>Lets steep loose soil slide, a limited amount each tick.</summary>
        public void Settle()
        {
            for (int n = 0; n < SlidesPerTick && unsettled.Count > 0; n++)
            {
                (int col, int row) = unsettled.Dequeue();
                waiting.Remove((col, row));
                double height = Height(col, row), natural = NaturalHeight(col, row), most = 0;
                int toCol = 0, toRow = 0;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0)
                            continue;
                        double run = dx != 0 && dy != 0 ? Cell * Diagonal : Cell;
                        // Ground that is naturally steeper than loose soil can stand stays as it is.
                        double stable = Math.Max(Repose * run, natural - NaturalHeight(col + dx, row + dy));
                        double excess = (height - Height(col + dx, row + dy) - stable) / run;
                        if (excess > most)
                        {
                            most = excess;
                            toCol = col + dx;
                            toRow = row + dy;
                        }
                    }
                double length = toCol != col && toRow != row ? Cell * Diagonal : Cell;
                int slide = (int)(most * length / 2 * PerMeter);
                if (slide < SmallestSlide)
                    continue;
                Move(col, row, -slide);
                Move(toCol, toRow, slide);
            }
        }

        double NaturalHeight(int col, int row) => Natural(Find(col, row, true), col, row)[Slot(col, row)];

        /// <summary>Sum of all soil moved, in volume steps. Together with the bucket this never changes.</summary>
        public long TotalMoved()
        {
            long sum = 0;
            foreach (Chunk chunk in chunks.Values)
                foreach (int steps in chunk.Moved)
                    sum += steps;
            return sum;
        }

        /// <summary>
        /// Writes surface changes, in meters, into a square map whose first point is given. Only parts
        /// changed after a version are written. Also marks each block of BlockSide points that has a change
        /// in it or within two points of it.
        /// </summary>
        public void CopyTo(float[] map, int side, int firstCol, int firstRow, int after, byte[] blocks)
        {
            foreach (var pair in chunks)
            {
                Chunk chunk = pair.Value;
                if (chunk.Version <= after)
                    continue;
                int left = (pair.Key.Item1 << Shift) - firstCol, bottom = (pair.Key.Item2 << Shift) - firstRow;
                for (int row = Math.Max(0, -bottom); row < Math.Min(ChunkSide, side - bottom); row++)
                    for (int col = Math.Max(0, -left); col < Math.Min(ChunkSide, side - left); col++)
                    {
                        int i = row * ChunkSide + col;
                        int change = chunk.Moved[i] - chunk.Rut[i], y = bottom + row, x = left + col;
                        map[y * side + x] = change / (float)PerMeter;
                        if (change == 0)
                            continue;
                        for (int dy = -2; dy <= 2; dy += 4)
                            for (int dx = -2; dx <= 2; dx += 4)
                                if (x + dx >= 0 && y + dy >= 0 && x + dx < side && y + dy < side)
                                    blocks[(y + dy) / BlockSide * (side / BlockSide) + (x + dx) / BlockSide] = 255;
                    }
            }
        }

        /// <summary>Lists every changed point: column, row, moved, rut. In a fixed order. Limits work on whole blocks.</summary>
        public IEnumerable<(int col, int row, int moved, int rut)> Changes(
            double west = double.MinValue, double south = double.MinValue, double east = double.MaxValue, double north = double.MaxValue)
        {
            var keys = new List<(int, int)>(chunks.Keys);
            keys.Sort();
            foreach ((int x, int y) in keys)
            {
                const double width = ChunkSide * Cell;
                if ((x + 1) * width < west || x * width > east || (y + 1) * width < south || y * width > north)
                    continue;
                Chunk chunk = chunks[(x, y)];
                for (int i = 0; i < ChunkSide * ChunkSide; i++)
                    if (chunk.Moved[i] != 0 || chunk.Rut[i] != 0)
                        yield return ((x << Shift) + (i & Mask), (y << Shift) + (i >> Shift), chunk.Moved[i], chunk.Rut[i]);
            }
        }

        /// <summary>Restores a point listed by Changes.</summary>
        public void Restore(int col, int row, int moved, int rut)
        {
            Move(col, row, moved);
            Press(col, row, rut);
        }
    }
}
