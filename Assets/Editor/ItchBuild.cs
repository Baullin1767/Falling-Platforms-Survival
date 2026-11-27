using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class ItchBuild
{
    [MenuItem("Tools/Falling Platforms/Capture release previews")]
    public static void Preview()
    {
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/GameScene.unity");
        var game = UnityEngine.Object.FindAnyObjectByType<FallingPlatformsSurvival.GameManager>();
        game.RestartRun();
        Physics2D.SyncTransforms();
        var canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
        var camera = Camera.main;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 1;
        canvas.sortingOrder = 32760;
        Directory.CreateDirectory("Builds/Previews");
        Capture("Builds/Previews/gameplay.png");
        game.HandlePlayerDeath();
        Capture("Builds/Previews/game-over.png");

        void Capture(string path)
        {
            var target = new RenderTexture(960, 640, 24);
            var previous = RenderTexture.active;
            camera.targetTexture = target;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            var texture = new Texture2D(960, 640, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, 960, 640), 0, 0);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            camera.targetTexture = null;
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(texture);
            UnityEngine.Object.DestroyImmediate(target);
        }
        // Restore the authored scene before building; previews never persist runtime objects.
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/MainMenuScene.unity");
    }

    public static void PreviewAndWebGL()
    {
        Preview();
        WebGL();
    }

    [MenuItem("Tools/Falling Platforms/Build itch WebGL")]
    public static void WebGL()
    {
        var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
        if (scenes.Length == 0) throw new BuildFailedException("No enabled scenes.");
        var directory = Path.GetFullPath("Builds/Itch-WebGL");
        Directory.CreateDirectory(directory);
        if (File.Exists("Builds/itch-build-success.txt")) File.Delete("Builds/itch-build-success.txt");
        var template = PlayerSettings.WebGL.template;
        var compression = PlayerSettings.WebGL.compressionFormat;
        try
        {
            PlayerSettings.bundleVersion = "1.2.0";
            PlayerSettings.WebGL.template = "APPLICATION:Default";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = directory,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("itch WebGL build failed: " + report.summary.result);
            File.WriteAllText("Builds/itch-build-success.txt", DateTime.UtcNow.ToString("O"));
            Debug.Log("itch WebGL build succeeded: " + directory);
        }
        finally
        {
            PlayerSettings.WebGL.template = template;
            PlayerSettings.WebGL.compressionFormat = compression;
        }
    }

    [Serializable]
    private sealed class SigningSettings
    {
        public string password;
    }

    [MenuItem("Tools/Falling Platforms/Build itch Android")]
    public static void Android()
    {
        var settings = JsonUtility.FromJson<SigningSettings>(File.ReadAllText(".itch-signing/signing.json"));
        var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
        var directory = Path.GetFullPath("Builds/Itch-Android");
        Directory.CreateDirectory(directory);
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.toxicpandajump.umd");
        PlayerSettings.productName = "Toxic Panda Jump";
        PlayerSettings.bundleVersion = "1.2.0";
        PlayerSettings.Android.bundleVersionCode = 3;
        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName = Path.GetFullPath(".itch-signing/itch-release.jks");
        PlayerSettings.Android.keyaliasName = "itch-release";
        PlayerSettings.Android.keystorePass = settings.password;
        PlayerSettings.Android.keyaliasPass = settings.password;
        EditorUserBuildSettings.buildAppBundle = false;
        try
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(directory, "Toxic-Panda-Jump-1.2.0.apk"),
                target = BuildTarget.Android,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("itch Android build failed: " + report.summary.result);
            File.WriteAllText("Builds/itch-android-build-success.txt", DateTime.UtcNow.ToString("O"));
            Debug.Log("itch Android build succeeded: " + directory);
        }
        finally
        {
            PlayerSettings.Android.keystorePass = "";
            PlayerSettings.Android.keyaliasPass = "";
        }
    }
}
