using System.IO;
using System.Text.Json;
using Shackleton.Core;

/// <summary>Reads terrain tiles straight from the folder made by tools.terrain.build.</summary>
public static class DiskTerrain
{
    public static TerrainStore Open(string folder)
    {
        var manifest = JsonSerializer.Deserialize<TerrainManifest>(
            File.ReadAllText(Path.Combine(folder, "manifest.json")),
            new JsonSerializerOptions { IncludeFields = true });
        return new TerrainStore(manifest, id => File.ReadAllBytes(Path.Combine(folder, $"{id}.bytes")));
    }
}
