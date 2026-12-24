using System;
using System.IO;
using Shackleton.View;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Shackleton.Editor
{
    /// <summary>Creates the scene from code and builds the web player.</summary>
    public static class Builder
    {
        const string ScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("Shackleton/Create scene")]
        public static void CreateScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var terrain = new GameObject("Terrain").AddComponent<TerrainView>();
            var viewer = new GameObject("Camera") { tag = "MainCamera" };
            var camera = viewer.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.nearClipPlane = 1;
            camera.farClipPlane = 100000;
            viewer.AddComponent<FlyCamera>().Terrain = terrain;
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        // Run with: -batchmode -quit -executeMethod Shackleton.Editor.Builder.Web -customBuildPath <folder>
        public static void Web()
        {
            if (!File.Exists("Assets/StreamingAssets/terrain/manifest.json"))
                throw new BuildFailedException("Terrain is missing. Run: python -m tools.terrain.build");

            CreateScene();
            PlayerSettings.companyName = "Asato Sanda";
            PlayerSettings.productName = "Shackleton simulator";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = true;
            // GitHub Pages cannot send compression headers, so the loader unpacks the files itself.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Argument("-customBuildPath") ?? "Build/web",
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Web build {report.summary.result}: {report.summary.totalErrors} errors");
        }

        static string Argument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
