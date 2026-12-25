using System;
using System.IO;
using System.Text.Json;
using Shackleton.Core;

/// <summary>Reads the terrain and sun table straight from the folder the import tools write.</summary>
public static class DiskTerrain
{
    public static TerrainStore Open(string folder)
    {
        var manifest = JsonSerializer.Deserialize<TerrainManifest>(
            File.ReadAllText(Path.Combine(folder, "manifest.json")),
            new JsonSerializerOptions { IncludeFields = true });
        return new TerrainStore(manifest, id => File.ReadAllBytes(Path.Combine(folder, $"{id}.bytes")));
    }

    public static Sky OpenSky(TerrainStore ground, string sunFile)
    {
        var shadows = new Shadows(ground.Manifest);
        shadows.FillAll(ground);
        return new Sky(new SunTable(File.ReadAllBytes(sunFile)), shadows);
    }

    /// <summary>The repository, from wherever the program was built.</summary>
    public static string Root
    {
        get
        {
            string folder = AppContext.BaseDirectory;
            while (!Directory.Exists(Path.Combine(folder, "unity/Assets")))
                folder = Path.GetDirectoryName(folder) ?? throw new DirectoryNotFoundException("Run this inside the repository.");
            return folder;
        }
    }
}
