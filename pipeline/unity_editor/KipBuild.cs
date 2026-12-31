// Batch-mode player build for the native rebuild.
//   Unity -batchmode -nographics -quit -projectPath work/project -buildTarget OSXUniversal \
//         -executeMethod KipBuild.BuildMac -logFile work/reports/build-mac.log [-kipBuildOut path.app]
//   ... -buildTarget Win64 -executeMethod KipBuild.BuildWin [-kipBuildOut path.exe]
// Builds every enabled scene of EditorBuildSettings as a Mono player for macOS on Apple silicon
// (default work/builds/mac/KnowledgeIsPower.app) or Windows x64 (work/builds/win/KnowledgeIsPower.exe), rebuilds the AssetBundles labelled in the project
// over the PS4 copies in the player, and writes StreamingAssets/PortInputAxes.json.
// Log lines are prefixed with [KipBuild]; any failure exits the editor with code 1.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

public static class KipBuild
{
    const string k_Name = "KnowledgeIsPower";

    static void Log(string msg) { Debug.Log("[KipBuild] " + msg); }

    static void Fail(string msg)
    {
        Debug.LogError("[KipBuild] FAILED: " + msg);
        if (Application.isBatchMode)
            EditorApplication.Exit(1);
        throw new BuildFailedException(msg);
    }

    static string ProjectRoot { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..")); } }

    static string Arg(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        return null;
    }

    static string OutPath(string folder, string file)
    {
        return Arg("-kipBuildOut") ?? Path.GetFullPath(Path.Combine(ProjectRoot, "..", "builds", folder, file));
    }

    static void Configure(BuildTarget target)
    {
        if (EditorUserBuildSettings.activeBuildTarget != target &&
            !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, target))
            Fail("could not switch the active build target to " + target + " (build support missing?)");
        if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone) != ScriptingImplementation.Mono2x)
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
    }

    static void ConfigureMac()
    {
        Configure(BuildTarget.StandaloneOSX);
        Type t = AppDomain.CurrentDomain.GetAssemblies()
                          .Select(a => a.GetType("UnityEditor.OSXStandalone.UserBuildSettings", false))
                          .FirstOrDefault(x => x != null);
        var prop = t != null ? t.GetProperty("architecture") : null;
        if (prop == null)
            Fail("UnityEditor.OSXStandalone.UserBuildSettings.architecture not found (Mac build support missing?)");
        prop.SetValue(null, Enum.Parse(prop.PropertyType, "ARM64"), null);
    }

    // The exported AudioManager has m_DisableAudio = 1 (PS4 project); PortAudio plays through Unity audio.
    static void EnableAudio()
    {
        var objs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset");
        if (objs == null || objs.Length == 0) { Log("AudioManager.asset not found"); return; }
        var so = new SerializedObject(objs[0]);
        var p = so.FindProperty("m_DisableAudio");
        if (p != null && p.boolValue)
        {
            p.boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Log("AudioManager: audio enabled");
        }
    }

    public static void BuildMac()
    {
        ConfigureMac();
        string app = OutPath("mac", k_Name + ".app");
        BuildFor(BuildTarget.StandaloneOSX, app, Path.Combine(app, "Contents", "Resources", "Data", "StreamingAssets"));
    }

    // Direct3D 11 only: every PC that can run the game has it, so there is one renderer to test.
    public static void BuildWin()
    {
        Configure(BuildTarget.StandaloneWindows64);
        var apis = new[] { GraphicsDeviceType.Direct3D11 };
        if (PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64) ||
            !PlayerSettings.GetGraphicsAPIs(BuildTarget.StandaloneWindows64).SequenceEqual(apis))
        {
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, apis);
        }
        string exe = OutPath("win", k_Name + ".exe");
        BuildFor(BuildTarget.StandaloneWindows64, exe,
                 Path.Combine(Path.GetDirectoryName(exe), Path.GetFileNameWithoutExtension(exe) + "_Data", "StreamingAssets"));
    }

    static void BuildFor(BuildTarget target, string app, string sa)
    {
        EnableAudio();
        KipTmpUpgrade.Run(); // font assets must be upgraded before the player is built (also after a --sync-only)
        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled && !string.IsNullOrEmpty(s.path)).Select(s => s.path).ToArray();
        if (scenes.Length == 0)
            Fail("EditorBuildSettings has no enabled scenes");
        Log("scenes: " + scenes.Length + " -> " + string.Join(", ", scenes.Select(Path.GetFileNameWithoutExtension)));
        Directory.CreateDirectory(Path.GetDirectoryName(app));
        var options = new BuildPlayerOptions
        {
            scenes = scenes, locationPathName = app, target = target,
            targetGroup = BuildTargetGroup.Standalone, options = (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-kipDevBuild") >= 0 ? BuildOptions.Development : BuildOptions.None) | BuildOptions.DetailedBuildReport,
        };
        MakeParticleMeshesReadable();
        // Mac App Store receipt validation makes an unsigned player quit with exit code 173; off for this build only.
        bool receipt = PlayerSettings.useMacAppStoreValidation;
        bool background = PlayerSettings.runInBackground;
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-kipClean") >= 0)
            options.options |= BuildOptions.CleanBuildCache;
        BuildReport report;
        try
        {
            PlayerSettings.useMacAppStoreValidation = false;
            PlayerSettings.runInBackground = true; // phones keep talking while the window is unfocused
            report = BuildPipeline.BuildPlayer(options);
        }
        finally
        {
            PlayerSettings.useMacAppStoreValidation = receipt;
            PlayerSettings.runInBackground = background;
        }
        BuildSummary s = report.summary;
        Log(string.Format("player result: {0}, {1} errors, {2} warnings, {3:F0} s", s.result, s.totalErrors, s.totalWarnings, s.totalTime.TotalSeconds));
        if (s.result != BuildResult.Succeeded)
        {
            foreach (var step in report.steps)
                foreach (var m in step.messages)
                    if (m.type == LogType.Error || m.type == LogType.Exception)
                        Debug.LogError("[KipBuild] ERROR " + step.name + ": " + m.content);
            Fail("player build " + s.result);
        }
        DumpContents(report);
        WriteInputAxes(sa);
        BuildAssetBundles(sa, target);
        Log("RESULT: Succeeded " + app);
    }

    // One line per packed object of every output file: <file> <type> <size> <source asset>; written to
    // work/reports/build-contents.txt, to find which asset a "file is corrupted" serialization crash is about.
    static void DumpContents(BuildReport report)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var pa in report.packedAssets)
            foreach (var c in pa.contents)
                sb.Append(pa.shortPath).Append(' ').Append(c.type != null ? c.type.Name : "?").Append(' ')
                  .Append(c.packedSize).Append(' ').Append(c.sourceAssetPath).Append('\n');
        string dir = Path.GetFullPath(Path.Combine(ProjectRoot, "..", "reports"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "build-contents.txt"), sb.ToString());
    }

    // The PS4 AssetBundles (Unity 5.x) cannot be read by the new player; rebuild them from the labelled assets,
    // keeping the shipped file name (ClipDirector.unity3d).
    static void BuildAssetBundles(string streamingAssets, BuildTarget target)
    {
        var builds = new List<AssetBundleBuild>();
        foreach (string name in AssetDatabase.GetAllAssetBundleNames())
        {
            string[] assets = AssetDatabase.GetAssetPathsFromAssetBundle(name);
            if (assets.Length > 0)
                builds.Add(new AssetBundleBuild { assetBundleName = name, assetNames = assets });
        }
        string srcBundles = Path.Combine(Application.streamingAssetsPath, "AssetBundles");
        string[] shipped = Directory.Exists(srcBundles) ? Directory.GetFiles(srcBundles, "*.unity3d") : new string[0];
        if (builds.Count == 0)
        {
            if (shipped.Length > 0)
                Fail("StreamingAssets has bundles but no asset carries a bundle label");
            return;
        }
        string tmp = Path.Combine(ProjectRoot, "Temp", "KipAssetBundles");
        if (Directory.Exists(tmp))
            Directory.Delete(tmp, true);
        Directory.CreateDirectory(tmp);
        AssetBundleManifest manifest = BuildPipeline.BuildAssetBundles(tmp, builds.ToArray(),
            BuildAssetBundleOptions.ChunkBasedCompression, target);
        if (manifest == null)
            Fail("BuildPipeline.BuildAssetBundles returned no manifest");
        string dstDir = Path.Combine(streamingAssets, "AssetBundles");
        Directory.CreateDirectory(dstDir);
        foreach (string bundle in manifest.GetAllAssetBundles())
        {
            string shippedName = shipped.Select(Path.GetFileName)
                .FirstOrDefault(f => string.Equals(f, bundle, StringComparison.OrdinalIgnoreCase));
            foreach (string stale in Directory.GetFiles(dstDir).Where(f =>
                         string.Equals(Path.GetFileName(f), bundle, StringComparison.OrdinalIgnoreCase)))
                File.Delete(stale);
            File.Copy(Path.Combine(tmp, bundle), Path.Combine(dstDir, shippedName ?? bundle), true);
            Log("bundle written: " + (shippedName ?? bundle));
        }
    }

    // Particle System shape modules read their mesh on the CPU: the player rejects meshes with m_IsReadable 0
    // ("Read/Write is disabled on mesh 'Door_Glow'"). Meshes used as shapes are marked readable before the build.
    static void MakeParticleMeshesReadable()
    {
        int n = 0;
        foreach (string guid in AssetDatabase.FindAssets("Door_Glow t:Mesh"))
        {
            Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(AssetDatabase.GUIDToAssetPath(guid));
            if (m == null || m.isReadable)
                continue;
            var so = new SerializedObject(m);
            so.FindProperty("m_IsReadable").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(m);
            n++;
        }
        if (n > 0)
            AssetDatabase.SaveAssets();
        Log("meshes made readable: " + n);
    }

    // Dump InputManager's axes to JSON so the runtime input shim (PortDebug.PortInput) can map scripted keys to
    // GetButton / GetAxis names the way the legacy input manager would.
    static void WriteInputAxes(string streamingAssets)
    {
        UnityEngine.Object im = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/InputManager.asset").FirstOrDefault();
        if (im == null)
        {
            Debug.LogWarning("[KipBuild] InputManager.asset not loadable; scripted GetButton/GetAxis disabled");
            return;
        }
        var so = new SerializedObject(im);
        SerializedProperty axes = so.FindProperty("m_Axes");
        var sb = new System.Text.StringBuilder("{\"axes\":[\n");
        for (int i = 0; i < axes.arraySize; i++)
        {
            SerializedProperty a = axes.GetArrayElementAtIndex(i);
            if (i > 0)
                sb.Append(",\n");
            sb.Append("{");
            foreach (string f in new[] { "m_Name", "negativeButton", "positiveButton", "altNegativeButton", "altPositiveButton" })
                sb.Append('"').Append(f).Append("\":\"").Append((a.FindPropertyRelative(f).stringValue ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"")).Append("\",");
            sb.Append("\"type\":").Append(a.FindPropertyRelative("type").intValue).Append(',');
            sb.Append("\"axis\":").Append(a.FindPropertyRelative("axis").intValue).Append(',');
            sb.Append("\"invert\":").Append(a.FindPropertyRelative("invert").boolValue ? "true" : "false");
            sb.Append("}");
        }
        sb.Append("\n]}\n");
        Directory.CreateDirectory(streamingAssets);
        File.WriteAllText(Path.Combine(streamingAssets, "PortInputAxes.json"), sb.ToString());
        Log("input axes: " + axes.arraySize);
    }
}
