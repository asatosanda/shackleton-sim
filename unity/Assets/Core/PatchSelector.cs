using System;
using System.Collections.Generic;

namespace Shackleton.Core
{
    /// <summary>
    /// Chooses which patches to draw: a quadtree that splits toward the viewer. A patch gives way to
    /// its four children only when all of them are ready, so the ground never has holes.
    /// </summary>
    public sealed class PatchSelector
    {
        /// <summary>A patch splits when the viewer is closer than this many patch widths.</summary>
        public const double Detail = 1.6;
        /// <summary>Blending to the coarser level starts at this share of a level's range.</summary>
        public const double BlendStart = 0.75;

        readonly TerrainStore store;
        public readonly List<TileId> Draw = new List<TileId>();
        /// <summary>Patches still to build, most useful first.</summary>
        public readonly List<TileId> Wanted = new List<TileId>();

        public PatchSelector(TerrainStore store) => this.store = store;

        /// <summary>The distance at which a level has fully blended into the next coarser one.</summary>
        public static double Range(TerrainManifest manifest, int level) =>
            Detail * Patch.Cells * Patch.Spacing(manifest, level + 1);

        /// <param name="above">Viewer's height above the ground.</param>
        public void Select(double x, double y, double above, Func<TileId, bool> isReady)
        {
            Draw.Clear();
            Wanted.Clear();
            TerrainManifest m = store.Manifest;
            TerrainLevel top = m.levels[m.levels.Length - 1];
            int shift = Patch.Source(new TileId(Patch.CoarsestLevel, 0, 0)).Level + 2 - Patch.CoarsestLevel;
            for (int py = top.first_y << shift; py < (top.first_y + top.tiles_y) << shift; py++)
                for (int px = top.first_x << shift; px < (top.first_x + top.tiles_x) << shift; px++)
                {
                    var root = new TileId(Patch.CoarsestLevel, px, py);
                    if (isReady(root))
                        Visit(root);
                    else
                        Wanted.Add(root);
                }
            Wanted.Sort((a, b) => a.Level != b.Level ? b.Level - a.Level : Distance(a).CompareTo(Distance(b)));

            void Visit(TileId id)
            {
                if (id.Level > Patch.FinestLevel && Distance(id) < Range(m, id.Level - 1) && store.Exists(Patch.Source(id.Child(0)))
                    && store.Exists(Patch.Source(id.Child(3))))
                {
                    bool ready = true;
                    for (int i = 0; i < 4; i++)
                        if (!isReady(id.Child(i)))
                        {
                            Wanted.Add(id.Child(i));
                            ready = false;
                        }
                    if (ready)
                    {
                        for (int i = 0; i < 4; i++)
                            Visit(id.Child(i));
                        return;
                    }
                }
                Draw.Add(id);
            }

            double Distance(TileId id)
            {
                double width = Patch.Cells * Patch.Spacing(m, id.Level);
                double dx = Outside(x, m.origin_x_m + id.X * width, width);
                double dy = Outside(y, m.origin_y_m + id.Y * width, width);
                return Math.Sqrt(dx * dx + dy * dy + above * above);
            }
        }

        static double Outside(double value, double low, double width) =>
            Math.Max(0, Math.Max(low - value, value - low - width));
    }
}
