using System;
using System.Collections;
using System.Collections.Generic;
using Shackleton.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace Shackleton.View
{
    /// <summary>Loads terrain tiles around a fixed start point and draws them.</summary>
    public sealed class TerrainView : MonoBehaviour
    {
        // The highest gentle ground on the crater's west rim: 1739 m, on a 1 degree slope.
        public const double StartX = -2687.5, StartY = -6092.5;
        const double Detail = 1.0;
        const int ParallelDownloads = 8;

        public int Loaded { get; private set; }
        public int Total { get; private set; }
        public string Error { get; private set; }
        public bool Ready => Total > 0 && Loaded == Total;

        readonly List<TerrainTile> tiles = new List<TerrainTile>();
        LocalFrame frame;
        TerrainManifest manifest;
        Material material;

        IEnumerator Start()
        {
            material = new Material(Resources.Load<Shader>("Regolith"));
            frame = new LocalFrame(StartX, StartY);
            // A fixed, artificial sun. The real sun position arrives in milestone 3.
            Shader.SetGlobalVector("_SunDirection", Quaternion.Euler(-12, 215, 0) * Vector3.forward);

            yield return Fetch("manifest.json", bytes =>
                manifest = JsonUtility.FromJson<TerrainManifest>(System.Text.Encoding.UTF8.GetString(bytes)));
            if (Error != null)
                yield break;

            var queue = new Queue<TileId>(TerrainSelector.Select(manifest, StartX, StartY, Detail));
            Total = queue.Count;
            for (int i = 0; i < ParallelDownloads; i++)
                StartCoroutine(Work(queue));
        }

        IEnumerator Work(Queue<TileId> queue)
        {
            while (queue.Count > 0 && Error == null)
            {
                TileId id = queue.Dequeue();
                yield return Fetch($"{id}.bytes", bytes => Show(new TerrainTile(manifest, id.Level, id.X, id.Y, bytes)));
            }
        }

        void Show(TerrainTile tile)
        {
            var child = new GameObject($"{tile.Level}/{tile.X}_{tile.Y}");
            child.transform.SetParent(transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = TileMesh.Build(tile, frame, tile.Level == 0 ? 1 : 2);
            child.AddComponent<MeshRenderer>().sharedMaterial = material;
            tiles.Add(tile);
            Loaded++;
        }

        IEnumerator Fetch(string name, Action<byte[]> use)
        {
            string root = Application.streamingAssetsPath;
            if (!root.Contains("://"))
                root = "file://" + root;
            using (UnityWebRequest request = UnityWebRequest.Get($"{root}/terrain/{name}"))
            {
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success)
                    use(request.downloadHandler.data);
                else
                {
                    Error = $"Could not load {name}: {request.error}";
                    Debug.LogError(Error);
                }
            }
        }

        /// <summary>
        /// Finds the ground under a scene position. The local frame is nearly parallel to the map
        /// inside the loaded area, so a few corrections turn the position into map coordinates.
        /// </summary>
        public bool TryGetGround(Vector3 position, out float sceneHeight, out double elevation)
        {
            double x = StartX + position.x, y = StartY + position.z;
            sceneHeight = 0;
            elevation = 0;
            for (int i = 0; i < 3; i++)
            {
                if (!TrySample(x, y, out elevation))
                    return false;
                Vec3 p = frame.ToLocal(x, y, elevation);
                sceneHeight = (float)p.Z;
                x += position.x - p.X;
                y += position.z - p.Y;
            }
            return true;
        }

        bool TrySample(double x, double y, out double height)
        {
            foreach (TerrainTile tile in tiles)
            {
                double width = tile.Cells * tile.Spacing;
                if (x >= tile.West && x <= tile.West + width && y >= tile.South && y <= tile.South + width)
                {
                    height = tile.Sample(x, y);
                    return true;
                }
            }
            height = 0;
            return false;
        }
    }
}
