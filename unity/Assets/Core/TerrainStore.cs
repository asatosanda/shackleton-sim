using System;
using System.Collections.Generic;

namespace Shackleton.Core
{
    /// <summary>The terrain tiles in memory, and the ground surface they describe.</summary>
    public sealed class TerrainStore : IGround
    {
        public readonly TerrainManifest Manifest;
        readonly Dictionary<TileId, TerrainTile> tiles = new Dictionary<TileId, TerrainTile>();
        readonly Func<TileId, byte[]> load;

        /// <param name="load">Reads a missing tile at once. Leave it out where loading takes time.</param>
        public TerrainStore(TerrainManifest manifest, Func<TileId, byte[]> load = null)
        {
            Manifest = manifest;
            this.load = load;
        }

        public string Digest => Manifest.digest;

        public void Add(TileId id, byte[] data) => tiles[id] = new TerrainTile(Manifest, id.Level, id.X, id.Y, data);

        public bool Exists(TileId id) =>
            id.Level >= 0 && id.Level < Manifest.levels.Length && Manifest.levels[id.Level].Contains(id.X, id.Y);

        public TerrainTile Get(TileId id)
        {
            if (tiles.TryGetValue(id, out TerrainTile tile))
                return tile;
            if (load == null || !Exists(id))
                return null;
            Add(id, load(id));
            return tiles[id];
        }

        public TileId TileAt(int level, double x, double y)
        {
            double width = Manifest.tile_cells * Manifest.levels[level].spacing_m;
            return new TileId(level, (int)Math.Floor((x - Manifest.origin_x_m) / width),
                              (int)Math.Floor((y - Manifest.origin_y_m) / width));
        }

        public GroundState StateAround(double x, double y, double radius)
        {
            GroundState state = GroundState.Ready;
            for (int i = 0; i < 4; i++)
            {
                TileId id = TileAt(0, x + (i % 2 * 2 - 1) * radius, y + (i / 2 * 2 - 1) * radius);
                if (!Exists(id))
                    return GroundState.Outside;
                if (Get(id) == null)
                    state = GroundState.Loading;
            }
            return state;
        }

        public double Height(double x, double y)
        {
            TerrainTile tile = Get(TileAt(0, x, y))
                ?? throw new InvalidOperationException($"No fine terrain is loaded at {x}, {y}.");
            return tile.Smooth(x, y) + Craters.Height(x, y, 0);
        }

        public void Heights(double west, double south, int width, double spacing, double[] into)
        {
            for (int row = 0, i = 0; row < width; row++)
                for (int col = 0; col < width; col++, i++)
                {
                    double x = west + col * spacing, y = south + row * spacing;
                    into[i] = Get(TileAt(0, x, y)).Smooth(x, y);
                }
            Craters.AddTo(into, width, west, south, spacing);
        }

        /// <summary>Height from the finest level in memory, for placing cameras.</summary>
        public bool TryAnyHeight(double x, double y, out double height)
        {
            for (int level = 0; level < Manifest.levels.Length; level++)
                if (tiles.TryGetValue(TileAt(level, x, y), out TerrainTile tile))
                {
                    height = level == 0 ? Height(x, y) : tile.Sample(x, y);
                    return true;
                }
            height = 0;
            return false;
        }
    }

    public enum GroundState { Ready, Loading, Outside }

    /// <summary>The ground as the simulation sees it. Heights never depend on what is on screen.</summary>
    public interface IGround
    {
        string Digest { get; }
        GroundState StateAround(double x, double y, double radius);
        double Height(double x, double y);
        /// <summary>Fills a square grid of heights, south row first.</summary>
        void Heights(double west, double south, int width, double spacing, double[] into);
    }
}
