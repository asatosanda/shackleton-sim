using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using Shackleton.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace Shackleton.View
{
    /// <summary>Downloads terrain tiles and draws the patches that suit the camera's position.</summary>
    public sealed class TerrainView : MonoBehaviour
    {
        // The highest gentle ground on the crater's west rim: 1739 m, on a 1 degree slope.
        public const double StartX = -2687.5, StartY = -6092.5;
        const int ParallelDownloads = 8, PatchLimit = 1500;
        const float LoadingMilliseconds = 40, PlayingMilliseconds = 4;

        sealed class Drawn
        {
            public GameObject Object;
            public Mesh Mesh;
            public int LastUsed;
        }

        static readonly int Blend = Shader.PropertyToID("_Blend"), Viewer = Shader.PropertyToID("_Viewer");

        public Camera Camera;
        public TerrainStore Store { get; private set; }
        public LocalFrame Frame { get; private set; }
        public string Error { get; private set; }
        /// <summary>True once the first full view is on screen.</summary>
        public bool Ready { get; private set; }
        public int Remaining => selector == null ? 0 : selector.Wanted.Count;
        public int PatchCount => selector == null ? 0 : selector.Draw.Count;

        readonly Dictionary<TileId, Drawn> patches = new Dictionary<TileId, Drawn>();
        readonly HashSet<TileId> requested = new HashSet<TileId>();
        readonly Stopwatch clock = new Stopwatch();
        PatchSelector selector;
        Material material;
        int downloads, frameNumber;

        IEnumerator Start()
        {
            material = new Material(Resources.Load<Shader>("Regolith"));
            Frame = new LocalFrame(StartX, StartY);
            // A fixed, artificial sun. The real sun position arrives in milestone 3.
            Shader.SetGlobalVector("_SunDirection", Quaternion.Euler(-12, 215, 0) * Vector3.forward);
            yield return Fetch("manifest.json", bytes =>
            {
                Store = new TerrainStore(JsonUtility.FromJson<TerrainManifest>(Encoding.UTF8.GetString(bytes)));
                selector = new PatchSelector(Store);
            });
        }

        void LateUpdate()
        {
            if (selector == null || Error != null)
                return;
            frameNumber++;
            Vector3 eye = Camera.transform.position;
            ToMap(eye, out double x, out double y);
            float above = TryGetGround(eye, out float ground, out _) ? Mathf.Max(0, eye.y - ground) : 0;
            Shader.SetGlobalVector(Viewer, new Vector4(eye.x, eye.z, above * above, 0));

            selector.Select(x, y, above, patches.ContainsKey);
            clock.Restart();
            float budget = Ready ? PlayingMilliseconds : LoadingMilliseconds;
            foreach (TileId id in selector.Wanted)
            {
                if (clock.Elapsed.TotalMilliseconds > budget)
                    break;
                TryBuild(id);
            }
            if (selector.Wanted.Count == 0)
                Ready = true;

            foreach (TileId id in selector.Draw)
                patches[id].LastUsed = frameNumber;
            foreach (Drawn patch in patches.Values)
            {
                bool show = patch.LastUsed == frameNumber;
                if (patch.Object.activeSelf != show)
                    patch.Object.SetActive(show);
            }
            if (patches.Count > PatchLimit)
                DropOldest();
        }

        void TryBuild(TileId id)
        {
            TileId source = Patch.Source(id);
            TileId coarse = Patch.Source(new TileId(id.Level + 1, id.X >> 1, id.Y >> 1));
            bool missing = Request(source);
            if (id.Level < Patch.CoarsestLevel)
                missing |= Request(coarse);
            if (missing)
                return;

            Patch patch = Patch.Build(Store, Frame, id);
            var child = new GameObject(id.ToString());
            child.transform.SetParent(transform, false);
            child.transform.position = ToScene(patch.Center);
            Mesh mesh = PatchMesh.Build(patch, Store.Manifest);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            var block = new MaterialPropertyBlock();
            float end = id.Level == Patch.CoarsestLevel ? 1e9f : (float)PatchSelector.Range(Store.Manifest, id.Level);
            block.SetVector(Blend, new Vector4(end * (float)PatchSelector.BlendStart, end));
            renderer.SetPropertyBlock(block);
            patches[id] = new Drawn { Object = child, Mesh = mesh, LastUsed = frameNumber };
        }

        /// <summary>Starts a download if one is needed. Returns true while the tile is missing.</summary>
        public bool Request(TileId id)
        {
            if (Store.Get(id) != null)
                return false;
            if (downloads < ParallelDownloads && requested.Add(id))
                StartCoroutine(Fetch($"{id}.bytes", bytes => Store.Add(id, bytes)));
            return true;
        }

        void DropOldest()
        {
            var old = new List<KeyValuePair<TileId, Drawn>>(patches);
            old.Sort((a, b) => a.Value.LastUsed.CompareTo(b.Value.LastUsed));
            for (int i = 0; i < old.Count - PatchLimit * 3 / 4 && old[i].Value.LastUsed < frameNumber; i++)
            {
                Destroy(old[i].Value.Object);
                Destroy(old[i].Value.Mesh);
                patches.Remove(old[i].Key);
            }
        }

        IEnumerator Fetch(string name, Action<byte[]> use)
        {
            string root = Application.streamingAssetsPath;
            if (!root.Contains("://"))
                root = "file://" + root;
            downloads++;
            using (UnityWebRequest request = UnityWebRequest.Get($"{root}/terrain/{name}"))
            {
                yield return request.SendWebRequest();
                downloads--;
                if (request.result == UnityWebRequest.Result.Success)
                    use(request.downloadHandler.data);
                else
                {
                    Error = $"Could not load {name}: {request.error}";
                    UnityEngine.Debug.LogError(Error);
                }
            }
        }

        public static Vector3 ToScene(Vec3 p) => new Vector3((float)p.X, (float)p.Z, (float)p.Y);

        public Vector3 ScenePoint(double x, double y, double height) => ToScene(Frame.ToLocal(x, y, height));

        /// <summary>
        /// Map position under a scene position. The two frames are nearly parallel in the area shown,
        /// so a few corrections are enough.
        /// </summary>
        public void ToMap(Vector3 position, out double x, out double y)
        {
            x = StartX + position.x;
            y = StartY + position.z;
            for (int i = 0; i < 3; i++)
            {
                Store.TryAnyHeight(x, y, out double height);
                Vec3 p = Frame.ToLocal(x, y, height);
                x += position.x - p.X;
                y += position.z - p.Y;
            }
        }

        public bool TryGetGround(Vector3 position, out float sceneHeight, out double elevation)
        {
            ToMap(position, out double x, out double y);
            bool found = Store.TryAnyHeight(x, y, out elevation);
            sceneHeight = (float)Frame.ToLocal(x, y, elevation).Z;
            return found;
        }
    }
}
