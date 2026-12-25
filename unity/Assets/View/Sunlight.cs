using System;
using System.Collections;
using System.Diagnostics;
using Shackleton.Core;
using UnityEngine;

namespace Shackleton.View
{
    /// <summary>The date, the Sun's position, and which ground it lights.</summary>
    public sealed class Sunlight : MonoBehaviour
    {
        // Local summer, with the start and much of the rim in sunlight.
        static readonly DateTime StartTime = new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc);
        const float WorkMilliseconds = 5, LoadingMilliseconds = 30;
        const int LinesAtOnce = 16;
        const float SoilSeconds = 0.3f;       // Shortest time between shadow updates for changed soil.
        const double SmallestMove = 0.0002;   // Radians of sun motion worth redrawing shadows for.

        static readonly int[] Maps = { Id("_ShadowFar"), Id("_ShadowMid"), Id("_ShadowRim"), Id("_ShadowNear"), Id("_ShadowClose") };
        static readonly int[] Places = { Id("_ShadowFarPlace"), Id("_ShadowMidPlace"), Id("_ShadowRimPlace"), Id("_ShadowNearPlace"), Id("_ShadowClosePlace") };
        static int Id(string name) => Shader.PropertyToID(name);

        public TerrainView Terrain;
        public Session Session;

        public DateTime Time { get; private set; } = StartTime;
        /// <summary>The Sun as currently drawn. It trails Time by the second or so shadows take.</summary>
        public SunState State { get; private set; }
        public bool Ready { get; private set; }
        /// <summary>Camera exposure in stops. Zero shows a white, fully lit surface as white.</summary>
        public float Exposure { get; set; } = 3.5f;
        /// <summary>Unphysical light for finding the way in the dark.</summary>
        public bool HelperLight { get; set; }

        readonly Texture2D[] textures = new Texture2D[5];
        readonly Stopwatch clock = new Stopwatch();
        SunTable table;
        Shadows shadows;
        // One window around the camera and a finer one around the rover.
        readonly NearShadow[] windows = new NearShadow[2];
        readonly bool[] valid = new bool[2], moves = new bool[2];
        readonly (double x, double y)[] centers = new (double, double)[2];
        Transform disk;

        void Awake()
        {
            SetSoil();
            // Nothing is drawn until the first shadows are ready.
            Terrain.Camera.cullingMask = 0;
        }

        IEnumerator Start()
        {
            MakeDisk();
            yield return Terrain.Fetch("sun.bytes", bytes => table = new SunTable(bytes));
            if (table == null)
                yield break;
            while (Terrain.Store == null)
                yield return null;
            shadows = new Shadows(Terrain.Store.Manifest);
            windows[0] = new NearShadow(0.5, shadows.Grids[2]);
            windows[1] = new NearShadow(0.1, windows[0].Grid);
            for (int i = 0; i < textures.Length; i++)
            {
                int side = Grid(i).Side;
                textures[i] = new Texture2D(side, side, TextureFormat.R8, false, true) { wrapMode = TextureWrapMode.Clamp };
                Shader.SetGlobalTexture(Maps[i], textures[i]);
            }
            for (int g = 0; g < 3; g++)
                for (int i = 0; i < shadows.TileCount(g); i++)
                {
                    TileId id = shadows.Tile(g, i);
                    while (Terrain.Request(id))
                        yield return null;
                    shadows.Fill(g, i, Terrain.Store.Get(id));
                    // Ask for the next few now so that they download together.
                    for (int next = i + 1; next < Math.Min(i + 8, shadows.TileCount(g)); next++)
                        Terrain.Request(shadows.Tile(g, next));
                }
            yield return KeepUpToDate();
        }

        ShadowGrid Grid(int i) => i < 3 ? shadows.Grids[i] : windows[i - 3].Grid;

        IEnumerator KeepUpToDate()
        {
            int soilShown = 0;
            float soilTime = 0;
            while (true)
            {
                SunState wanted = table.At(Time);
                bool sunMoved = !Ready || (wanted.Sun - State.Sun).Length > SmallestMove;
                SoilLayer soil = Session.Soil;
                int soilNow = soil == null ? 0 : soil.Version;
                bool soilMoved = soilNow != soilShown && UnityEngine.Time.time > soilTime + SoilSeconds;
                // Each window redraws if it moves, and so do the finer ones inside it.
                int first = sunMoved ? 0 : soilMoved ? 1 : 2;
                for (int w = 1; w >= 0; w--)
                {
                    Terrain.ToMap(Terrain.Camera.transform.position, out double x, out double y);
                    if (w == 1 && Session.Running)
                        (x, y) = (Session.State.X, Session.State.Y);
                    if ((!valid[w] || windows[w].OffCenter(x, y) > 0.2) && windows[w].CanCover(Terrain.Store, x, y))
                    {
                        first = Math.Min(first, w);
                        moves[w] = true;
                        centers[w] = (x, y);
                    }
                }
                if (first == 2)
                {
                    yield return null;
                    continue;
                }

                clock.Restart();
                if (sunMoved)
                {
                    shadows.Begin(wanted);
                    while (shadows.Working)
                    {
                        shadows.Advance(LinesAtOnce);
                        if (OutOfTime())
                            yield return null;
                    }
                }
                for (int w = first; w < 2; w++)
                {
                    NearShadow window = windows[w];
                    if (moves[w])
                    {
                        moves[w] = false;
                        window.CenterOn(centers[w].x, centers[w].y);
                        while (!window.Fill(Terrain.Store, 4))
                            if (OutOfTime())
                                yield return null;
                        valid[w] = true;
                    }
                    if (!valid[w])
                        continue;
                    window.AddSoil(soil);
                    window.Grid.Begin(sunMoved ? wanted : State);
                    while (!window.Grid.Advance(LinesAtOnce))
                        if (OutOfTime())
                            yield return null;
                }
                soilShown = soilNow;
                soilTime = UnityEngine.Time.time;
                // Everything changes in one frame, so light and shadow always agree.
                for (int i = sunMoved ? 0 : 3 + first; i < textures.Length; i++)
                    Show(i, i < 3 || valid[i - 3]);
                if (sunMoved)
                    Apply(wanted);
                Ready = true;
                Terrain.Camera.cullingMask = ~0;
                yield return null;
            }
        }

        /// <summary>Visible share of the Sun at a map position, from the finest shadow map there.</summary>
        public double VisibleAt(double x, double y)
        {
            for (int i = 4; i > 0; i--)
            {
                ShadowGrid g = Grid(i);
                double size = (g.Side - 1) * g.Spacing;
                if ((i < 3 || valid[i - 3]) && x >= g.West && y >= g.South && x <= g.West + size && y <= g.South + size)
                    return g.Sample(x, y);
            }
            return shadows.Grids[0].Sample(x, y);
        }

        bool OutOfTime()
        {
            if (clock.Elapsed.TotalMilliseconds < (Ready ? WorkMilliseconds : LoadingMilliseconds))
                return false;
            clock.Restart();
            return true;
        }

        void Show(int i, bool filled)
        {
            ShadowGrid grid = Grid(i);
            if (filled)
            {
                textures[i].SetPixelData(grid.Lit, 0);
                textures[i].Apply(false);
            }
            // Texture position = (map position relative to the start - xy) * z, with samples at texel centers.
            double size = grid.Side * grid.Spacing;
            Shader.SetGlobalVector(Places[i], new Vector4((float)(grid.West - grid.Spacing / 2 - TerrainView.StartX),
                (float)(grid.South - grid.Spacing / 2 - TerrainView.StartY), filled ? (float)(1 / size) : 0, 0));
        }

        void Apply(SunState sun)
        {
            State = sun;
            Shader.SetGlobalVector("_SunDirection", ToScene(sun.Sun));
            Vector4 earth = ToScene(sun.Earth);
            earth.w = earth.y > 0 ? (float)sun.Earthshine : 0;
            Shader.SetGlobalVector("_Earth", earth);
        }

        Vector3 ToScene(Vec3 direction) => TerrainView.ToScene(Terrain.Frame.DirectionToLocal(direction));

        static void SetSoil()
        {
            float tan = Mathf.Tan((float)Hapke.Roughness);
            Shader.SetGlobalVector("_Soil", new Vector4((float)Hapke.W, (float)Hapke.B, (float)Hapke.C, (float)Hapke.Surge));
            Shader.SetGlobalVector("_SoilSurface", new Vector4((float)Hapke.SurgeWidth, tan, 1 / Mathf.Sqrt(1 + Mathf.PI * tan * tan)));
        }

        public void MoveTime(TimeSpan by)
        {
            if (table == null)
                return;
            DateTime time = Time + by;
            Time = time < table.First ? table.First : time > table.Last ? table.Last : time;
        }

        void Update()
        {
            MoveTime(TimeSpan.FromSeconds(UnityEngine.Time.deltaTime));
            Shader.SetGlobalVector("_Camera", new Vector4(Mathf.Pow(2, Exposure), HelperLight ? 0.05f : 0));
        }

        /// <summary>The Sun itself, drawn at its true size and hidden by any terrain in front.</summary>
        void MakeDisk()
        {
            var mesh = new Mesh { name = "Sun" };
            mesh.SetVertices(new[] { new Vector3(-1, -1), new Vector3(-1, 1), new Vector3(1, 1), new Vector3(1, -1) });
            mesh.SetIndices(new[] { 0, 1, 2, 0, 2, 3 }, MeshTopology.Triangles, 0);
            var child = new GameObject("Sun");
            child.transform.SetParent(transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            child.AddComponent<MeshRenderer>().sharedMaterial = new Material(Resources.Load<Shader>("SunDisk"));
            child.SetActive(false);
            disk = child.transform;
        }

        void LateUpdate()
        {
            if (!Ready)
                return;
            float distance = Terrain.Camera.farClipPlane * 0.8f;
            Vector3 direction = ToScene(State.Sun);
            disk.gameObject.SetActive(true);
            disk.position = Terrain.Camera.transform.position + direction * distance;
            disk.rotation = Quaternion.LookRotation(direction);
            disk.localScale = Vector3.one * distance * Mathf.Tan((float)State.Radius);
        }
    }
}
