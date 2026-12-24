using System;
using Shackleton.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shackleton.View
{
    /// <summary>Copies a patch into a mesh, with a skirt that hides any gap to its neighbors.</summary>
    public static class PatchMesh
    {
        const int Side = Patch.Side, Cells = Patch.Cells, Skirt = 4 * Cells;
        static readonly ushort[] Triangles = MakeTriangles();

        public static Mesh Build(Patch patch, TerrainManifest manifest)
        {
            int count = Side * Side + Skirt;
            var positions = new Vector3[count];
            var normals = new Vector3[count];
            var coarse = new Vector4[count];   // Coarse normal, then the height offset to the coarse surface.
            for (int i = 0; i < Side * Side; i++)
            {
                positions[i] = ToScene(patch.Positions, i);
                normals[i] = ToScene(patch.CoarseNormals, i);
                coarse[i] = normals[i];
                coarse[i].w = patch.CoarseOffsets[i];
                normals[i] = ToScene(patch.Normals, i);
            }
            // Map position relative to the start, for looking up shadows.
            var map = new Vector2[count];
            double spacing = Patch.Spacing(manifest, patch.Id.Level);
            double west = manifest.origin_x_m + patch.Id.X * (double)Cells * spacing - TerrainView.StartX;
            double south = manifest.origin_y_m + patch.Id.Y * (double)Cells * spacing - TerrainView.StartY;
            for (int i = 0; i < Side * Side; i++)
                map[i] = new Vector2((float)(west + i % Side * spacing), (float)(south + i / Side * spacing));
            float drop = (float)(4 * spacing) + 0.5f;
            for (int k = 0; k < Skirt; k++)
            {
                int i = Side * Side + k, top = Edge(k);
                positions[i] = positions[top] + Vector3.down * drop;
                normals[i] = normals[top];
                coarse[i] = coarse[top];
                map[i] = map[top];
            }

            var mesh = new Mesh { name = patch.Id.ToString() };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, coarse);
            mesh.SetUVs(1, map);
            mesh.SetIndices(Triangles, MeshTopology.Triangles, 0);
            mesh.UploadMeshData(true);
            return mesh;
        }

        // The local frame has z up; Unity has y up.
        static Vector3 ToScene(float[] values, int i) => new Vector3(values[i * 3], values[i * 3 + 2], values[i * 3 + 1]);

        /// <summary>The k-th vertex around the edge, counterclockwise from the southwest corner.</summary>
        static int Edge(int k)
        {
            int along = k % Cells;
            switch (k / Cells % 4)
            {
                case 0: return along;
                case 1: return along * Side + Cells;
                case 2: return Side * Side - 1 - along;
                default: return (Cells - along) * Side;
            }
        }

        static ushort[] MakeTriangles()
        {
            var list = new ushort[(Cells * Cells + Skirt) * 6];
            int n = 0;
            for (int row = 0; row < Cells; row++)
                for (int col = 0; col < Cells; col++)
                {
                    int i = row * Side + col;
                    Quad(i, i + Side, i + Side + 1, i + 1);
                }
            for (int k = 0; k < Skirt; k++)
            {
                int next = (k + 1) % Skirt;
                Quad(Side * Side + k, Edge(k), Edge(next), Side * Side + next);
            }
            return list;

            void Quad(int a, int b, int c, int d)
            {
                foreach (int v in new[] { a, b, c, a, c, d })
                    list[n++] = (ushort)v;
            }
        }
    }
}
