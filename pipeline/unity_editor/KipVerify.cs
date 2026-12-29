// Batch-mode check of the project: opens every scene, loads every prefab and counts the components whose
// script did not bind (missing script) and the components of each assembly. Result: JSON at -kipVerifyOut.
// Run: Unity -batchmode -nographics -quit -projectPath P -executeMethod KipVerify.Run -kipVerifyOut file.json
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class KipVerify
{
    class Tally
    {
        public int objects, components, missing;
        public SortedDictionary<string, int> byAssembly = new SortedDictionary<string, int>();
        public SortedDictionary<string, int> missingByObject = new SortedDictionary<string, int>();
    }

    static void Count(GameObject go, string where, Tally t)
    {
        t.objects++;
        var comps = go.GetComponents<Component>();
        foreach (var c in comps)
        {
            t.components++;
            if (c == null)
            {
                t.missing++;
                t.missingByObject[where + ":" + go.name] = t.missingByObject.TryGetValue(where + ":" + go.name, out var n) ? n + 1 : 1;
                continue;
            }
            if (c is MonoBehaviour)
            {
                var a = c.GetType().Assembly.GetName().Name;
                t.byAssembly[a] = t.byAssembly.TryGetValue(a, out var k) ? k + 1 : 1;
            }
        }
    }

    static string Esc(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    static string Json(string name, Tally t) =>
        "{\"name\":" + Esc(name) + ",\"objects\":" + t.objects + ",\"components\":" + t.components + ",\"missing\":" + t.missing +
        ",\"by_assembly\":{" + string.Join(",", t.byAssembly.Select(kv => Esc(kv.Key) + ":" + kv.Value)) + "}" +
        ",\"missing_objects\":{" + string.Join(",", t.missingByObject.Take(40).Select(kv => Esc(kv.Key) + ":" + kv.Value)) + "}}";

    public static void Run()
    {
        var args = Environment.GetCommandLineArgs();
        var outPath = args[Array.IndexOf(args, "-kipVerifyOut") + 1];
        var scenes = new List<string>();
        var prefabs = new List<string>();
        foreach (var g in AssetDatabase.FindAssets("t:Scene", new[] { "Assets" })) scenes.Add(AssetDatabase.GUIDToAssetPath(g));
        foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" })) prefabs.Add(AssetDatabase.GUIDToAssetPath(g));
        scenes.Sort(); prefabs.Sort();
        var sceneJson = new List<string>();
        foreach (var path in scenes)
        {
            var t = new Tally();
            try
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var tr in root.GetComponentsInChildren<Transform>(true)) Count(tr.gameObject, path, t);
            }
            catch (Exception e) { Debug.LogError("KipVerify scene " + path + ": " + e.Message); }
            sceneJson.Add(Json(path, t));
        }
        var prefabJson = new List<string>();
        foreach (var path in prefabs)
        {
            var t = new Tally();
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (root != null)
                foreach (var tr in root.GetComponentsInChildren<Transform>(true)) Count(tr.gameObject, path, t);
            prefabJson.Add(Json(path, t));
        }
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        File.WriteAllText(outPath, "{\"scenes\":[" + string.Join(",", sceneJson) + "],\"prefabs\":[" + string.Join(",", prefabJson) + "]}");
        Debug.Log("KipVerify: " + scenes.Count + " scenes, " + prefabs.Count + " prefabs");
    }
}
