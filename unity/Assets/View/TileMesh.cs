using System.Collections.Generic;
using Shackleton.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shackleton.View
{
    public static class TileMesh
    {
        /// <summary>
        /// Builds a mesh in the local frame, using every stride-th sample. A skirt hangs from the
        /// edge to hide gaps beside tiles with a different level of detail.
        /// </summary>
        public static Mesh Build(TerrainTile tile, LocalFrame frame, int stride)
        {
            int cells = tile.Cells / stride, side = cells + 1, full = tile.Cells + 3;
            var points = new Vector3[full * full];
            for (int row = -1; row <= tile.Cells + 1; row++)
                for (int col = -1; col <= tile.Cells + 1; col++)
                {
                    Vec3 p = frame.ToLocal(tile.West + col * tile.Spacing, tile.South + row * tile.Spacing,
                                           tile.HeightAt(row, col));
                    points[(row + 1) * full + col + 1] = new Vector3((float)p.X, (float)p.Z, (float)p.Y);
                }

            var vertices = new List<Vector3>(side * side + 4 * side);
            var normals = new List<Vector3>(side * side + 4 * side);
            for (int row = 0; row < side; row++)
                for (int col = 0; col < side; col++)
                {
                    int i = (row * stride + 1) * full + col * stride + 1;
                    vertices.Add(points[i]);
                    normals.Add(Vector3.Cross(points[i + full] - points[i - full], points[i + 1] - points[i - 1]).normalized);
                }

            var triangles = new List<int>(cells * cells * 6 + cells * 24);
            for (int row = 0; row < cells; row++)
                for (int col = 0; col < cells; col++)
                {
                    int i = row * side + col;
                    Quad(i, i + side, i + side + 1, i + 1);
                }

            var drop = Vector3.down * (float)(tile.Spacing * 10);
            Skirt(0, 1);
            Skirt(side - 1, side);
            Skirt(side * side - 1, -1);
            Skirt(side * (side - 1), -side);

            var mesh = new Mesh { name = $"{tile.Level}/{tile.X}_{tile.Y}", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;

            void Quad(int a, int b, int c, int d)
            {
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(a); triangles.Add(c); triangles.Add(d);
            }

            // Walks one edge counterclockwise, seen from above, so the skirt faces outward.
            void Skirt(int start, int step)
            {
                int first = vertices.Count;
                for (int k = 0; k < side; k++)
                {
                    int top = start + k * step;
                    vertices.Add(vertices[top] + drop);
                    normals.Add(normals[top]);
                    if (k > 0)
                        Quad(first + k - 1, top - step, top, first + k);
                }
            }
        }
    }
}
