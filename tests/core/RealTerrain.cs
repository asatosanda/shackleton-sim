using System.IO;
using System.Runtime.CompilerServices;
using Shackleton.Core;

/// <summary>The real tiles. Build them first: python -m tools.terrain.build</summary>
static class RealTerrain
{
    public static TerrainStore Open([CallerFilePath] string path = "") =>
        DiskTerrain.Open(Path.Combine(Path.GetDirectoryName(path), "../../unity/Assets/StreamingAssets/terrain"));

    public static string TestFile(string name, [CallerFilePath] string path = "") =>
        Path.Combine(Path.GetDirectoryName(path), name);
}
