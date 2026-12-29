// Observation hooks for automated runs of the player. Inert unless started with -portObserve <dir>.
// Writes <dir>/events.log: scene loads and every Error / Assert / Exception the player logs with its stack
// trace ("ERR <time> <type>: <message>"), and a screenshot every -portShotInterval seconds (default 3) and on
// every scene load (<dir>/<seq>_<scene>_<reason>.png). pipeline/run_native.py reads events.log.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using PortDebug;

namespace KipPort
{
    [DefaultExecutionOrder(-32000)]
    public sealed class PortObserver : MonoBehaviour
    {
        static PortObserver s_instance;
        string m_dir;
        StreamWriter m_events;
        readonly object m_lock = new object();
        readonly System.Diagnostics.Stopwatch m_clock = System.Diagnostics.Stopwatch.StartNew();
        float m_interval = 3f;
        float m_next;
        float m_lastFlowShot;
        int m_seq;
        string m_kipScene;
        float m_kipRenderAt;
        List<string> m_kipQueue;
        float m_kipLoadAt = 4f;
        List<PortKeyEvent> m_keys = new List<PortKeyEvent>();
        readonly List<string> m_pendingShots = new List<string>();

        static string Arg(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            string[] args = Environment.GetCommandLineArgs();
            string dir = Arg(args, "-portObserve");
            if (string.IsNullOrEmpty(dir) || s_instance != null)
                return;
            Directory.CreateDirectory(dir);
            var go = new GameObject("KipPortObserver") { hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave };
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<PortObserver>();
            s_instance.m_dir = dir;
            string iv = Arg(args, "-portShotInterval");
            float f;
            if (iv != null && float.TryParse(iv, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f) && f >= 0.1f)
                s_instance.m_interval = f;
            string keys = Arg(args, "-portKeys");
            var errs = new List<string>();
            s_instance.m_keys = PortKeyScript.Parse(keys, errs);
            foreach (string e in errs)
                Debug.LogWarning("[KipObserve] -portKeys: " + e);
            s_instance.m_kipScene = Arg(args, "-kipScene");
            s_instance.m_texDiag = Array.IndexOf(args, "-portTexDiag") >= 0;
            s_instance.m_sweepScene = Arg(args, "-portSweep"); // scene name prefix, e.g. Final or FrontEnd
            s_instance.m_sweep = s_instance.m_sweepScene != null;
            string ts = Arg(args, "-portTimeScale"); // speeds a test run up; phones are real time, so keep it modest
            float tsv;
            if (ts != null && float.TryParse(ts, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out tsv) && tsv > 0f)
                Time.timeScale = tsv;
            s_instance.m_probe = Arg(args, "-portProbe");
            s_instance.m_toggle = Arg(args, "-portToggle"); // component type switched off and on every 10 s, with the frame rate of each stretch
            s_instance.m_splatStats = Array.IndexOf(args, "-portSplat") >= 0;
            s_instance.m_powerShots = Array.IndexOf(args, "-portPowerShots") >= 0; // burst of shots during every power play, at game speed 1
            s_instance.m_events = new StreamWriter(Path.Combine(dir, "events.log"), false) { AutoFlush = true };
            // the development build's on-screen error console would cover the screenshots; events.log has everything
            Debug.developerConsoleEnabled = false;
            Application.logMessageReceivedThreaded += s_instance.OnLog;
            SceneManager.sceneLoaded += s_instance.OnScene;
            s_instance.Write("INFO started");
            s_instance.LogQuality();
        }

        // -portTexDiag: dump the textures of the Doormask material (format, size, centre texels) once per room scene
        bool m_texDiag;
        System.Collections.IEnumerator TexDiag(string scene)
        {
            yield return new WaitForSecondsRealtime(3f);
            var seen = new HashSet<string>();
            string env = "TEXDIAG-ENV " + scene + " ambientMode=" + RenderSettings.ambientMode + " ambientIntensity=" + RenderSettings.ambientIntensity + " sky=" + RenderSettings.ambientSkyColor + " eq=" + RenderSettings.ambientEquatorColor + " ground=" + RenderSettings.ambientGroundColor
                + " reflMode=" + RenderSettings.defaultReflectionMode + " reflIntensity=" + RenderSettings.reflectionIntensity + " reflBounces=" + RenderSettings.reflectionBounces + " customRefl=" + (RenderSettings.customReflectionTexture != null ? RenderSettings.customReflectionTexture.name : "null")
                + " skybox=" + (RenderSettings.skybox != null ? RenderSettings.skybox.name : "null") + " SH0=" + RenderSettings.ambientProbe[0, 0] + "," + RenderSettings.ambientProbe[1, 0] + "," + RenderSettings.ambientProbe[2, 0];
            foreach (var pr in UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
                env += " probe[" + pr.name + " mode=" + pr.mode + " hdr=" + pr.hdr + " intensity=" + pr.intensity + " box=" + pr.boxProjection + " size=" + pr.size + " center=" + pr.transform.position + " tex=" + (pr.customBakedTexture != null ? pr.customBakedTexture.name + "/" + pr.customBakedTexture.width : "null") + " texture=" + (pr.texture != null ? pr.texture.name : "null") + " enabled=" + pr.enabled + "]";
            foreach (var pr in UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
                env += " baked[" + pr.name + "]=" + (pr.bakedTexture != null ? pr.bakedTexture.name : "null");
            env += " defaultTex=" + (ReflectionProbe.defaultTexture != null ? ReflectionProbe.defaultTexture.name + "/" + ReflectionProbe.defaultTexture.width : "null");
            foreach (var cm in Resources.FindObjectsOfTypeAll<Cubemap>()) env += " cube:" + cm.name + "/" + cm.width + "/" + cm.format;
            Write("INFO " + env);
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                var m = r.sharedMaterial;
                if (m == null || m.shader == null || !m.shader.name.Contains("Doormask") || !m.name.StartsWith("Door_") || !seen.Add(m.name)) continue;
                string line = "TEXDIAG " + scene + " mat=" + m.name + " metallic=" + m.GetFloat("_METALLIC") + " tint=" + m.GetColor("_PrimaryTint") + " sec=" + m.GetColor("_SecondaryTint");
                foreach (string pn in new[] { "_MainTex", "_BumpMap", "_DoorCompMAP", "_AO", "_Emissive", "_glitter" })
                {
                    var t = m.GetTexture(pn) as Texture2D;
                    if (t == null) { line += " | " + pn + "=null"; continue; }
                    var rt = RenderTexture.GetTemporary(t.width, t.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                    Graphics.Blit(t, rt);
                    var prev = RenderTexture.active; RenderTexture.active = rt;
                    var rd = new Texture2D(1, 1, TextureFormat.RGBA32, false, true);
                    string px = "";
                    foreach (float u in new[] { 0.25f, 0.5f, 0.75f })
                    {
                        rd.ReadPixels(new Rect(u * t.width, u * t.height, 1, 1), 0, 0); rd.Apply();
                        Color32 c = rd.GetPixel(0, 0); px += " (" + c.r + "," + c.g + "," + c.b + "," + c.a + ")";
                    }
                    RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                    line += " | " + pn + "=" + t.name + " " + t.format + " " + t.width + "x" + t.height + " mips=" + t.mipmapCount + " px" + px;
                }
                Write("INFO " + line);
                if (seen.Count >= 2) break;
            }
        }

        // audit: which quality level the player really runs (the export's Standalone default was index 5 of 2 levels)
        void LogQuality()
        {
            int q = QualitySettings.GetQualityLevel();
            string[] names = QualitySettings.names;
            string line = "[KipQuality] level=" + q + " name=" + (q >= 0 && q < names.Length ? names[q] : "?") + " levels=" + string.Join(",", names)
                + " shadows=" + QualitySettings.shadows + " shadowRes=" + QualitySettings.shadowResolution + " shadowDist=" + QualitySettings.shadowDistance
                + " cascades=" + QualitySettings.shadowCascades + " globalTexLimit=" + QualitySettings.globalTextureMipmapLimit
                + " skinWeights=" + QualitySettings.skinWeights + " aniso=" + QualitySettings.anisotropicFiltering
                + " softParticles=" + QualitySettings.softParticles + " pixelLights=" + QualitySettings.pixelLightCount
                + " aa=" + QualitySettings.antiAliasing + " vsync=" + QualitySettings.vSyncCount + " colorSpace=" + QualitySettings.activeColorSpace;
            Debug.Log(line);
            Write("INFO " + line);
        }

        void Write(string line)
        {
            lock (m_lock)
                m_events.WriteLine(line);
        }

        double Now { get { return m_clock.Elapsed.TotalSeconds; } }

        void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Log || type == LogType.Warning)
                return;
            Write("ERR " + Now.ToString("F2") + " " + type + ": " + msg.Replace('\n', ' ') + "\n" + (stack ?? ""));
        }

        void OnScene(Scene s, LoadSceneMode mode)
        {
            Write("SCENE " + Now.ToString("F2") + " " + s.name + " (index " + s.buildIndex + ", " + mode + ")");
            Debug.Log("[KipObserve] scene loaded: " + s.name + " t=" + Now.ToString("F1"));
            if (s.name == "Boot") LogQuality();
            if (m_texDiag && s.name.StartsWith("Room_")) StartCoroutine(TexDiag(s.name));
            ShotLater(2.5f, "scene_" + s.name);
            ShotLater(6f, "scene_" + s.name + "_late");
        }

        // -portProbe x,y;x,y (normalised, y from the top): at every shot, logs the renderers whose bounds the camera ray through that
        // point enters (nearest 4: object, materials, shader), to find which material a screen region belongs to
        bool m_splatStats;
        string m_probe; readonly HashSet<string> m_probeLit = new HashSet<string>();
        void ProbeShot(string tag)
        {
            bool rays = !string.IsNullOrEmpty(m_probe);
            if (!rays && !m_splatStats) return; // -portSplat: only the splat render texture statistics (the ray probe is slow: it scans every renderer per camera)
            string sn = SceneManager.GetActiveScene().name;
            if (rays && m_probeLit.Add(sn))
            {
                string env = "PROBELIGHTS " + sn + " ambientMode=" + RenderSettings.ambientMode + " int=" + RenderSettings.ambientIntensity + " sky=" + RenderSettings.ambientSkyColor + " SH0=" + RenderSettings.ambientProbe[0, 0] + "," + RenderSettings.ambientProbe[1, 0] + "," + RenderSettings.ambientProbe[2, 0] + " renderPath=" + (Camera.allCameras.Length > 0 ? Camera.allCameras[0].actualRenderingPath.ToString() : "?");
                foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.enabled && l.gameObject.activeInHierarchy)
                        env += " | " + l.name + " " + l.type + " i=" + l.intensity + " c=" + l.color + " sh=" + l.shadows + " mask=" + l.cullingMask + " rot=" + l.transform.eulerAngles;
                Write(env);
            }
            if (rays || tag.Contains("_pp7_") || tag.Contains("_pp10_") || tag.Contains("_pp12_"))
            {
                var seenRt = new HashSet<RenderTexture>(); string sl = "";
                foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m == null || !m.HasProperty("_SplatLayer")) continue;
                        var rt = m.GetTexture("_SplatLayer") as RenderTexture;
                        if (rt == null || !seenRt.Add(rt)) continue;
                        var tmp = RenderTexture.GetTemporary(16, 16, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                        Graphics.Blit(rt, tmp);
                        var prev = RenderTexture.active; RenderTexture.active = tmp;
                        var rd = new Texture2D(16, 16, TextureFormat.RGBA32, false, true); rd.ReadPixels(new Rect(0, 0, 16, 16), 0, 0); rd.Apply();
                        RenderTexture.active = prev; RenderTexture.ReleaseTemporary(tmp);
                        Color acc = Color.black; Color32[] px = rd.GetPixels32(); float amin = 1f;
                        Color32 deep = px[0];
                        foreach (var c in px) { acc += (Color)c; amin = Mathf.Min(amin, c.a / 255f); if (c.a < deep.a) deep = c; }
                        acc /= px.Length; UnityEngine.Object.Destroy(rd);
                        sl += " | splat " + rt.name + " " + rt.width + "x" + rt.height + " fmt=" + rt.format + " srgb=" + rt.sRGB + " mean=" + acc + " minA=" + amin.ToString("F2") + " deepest=" + (Color)deep + " on " + r.gameObject.name;
                    }
                }
                if (sl.Length > 0) Write("PROBESPLAT " + SceneManager.GetActiveScene().name + sl);
            }
            if (rays)
            foreach (var cam in Camera.allCameras)
            {
              if (!cam.enabled || cam.orthographic) continue;
              foreach (string pt in m_probe.Split(';'))
              {
                string[] xy = pt.Split(',');
                if (xy.Length != 2) continue;
                float x = float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), y = float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture);
                Ray ray = cam.ViewportPointToRay(new Vector3(x, 1f - y, 0f));
                var hits = new List<KeyValuePair<float, Renderer>>();
                foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                    float d;
                    if (r.bounds.IntersectRay(ray, out d)) hits.Add(new KeyValuePair<float, Renderer>(d, r));
                }
                hits.RemoveAll(h => h.Key < 0f || h.Value.bounds.size.magnitude > 60f); // skip the room-sized shells behind the camera and the walls
                hits.Sort((a, b) => a.Key.CompareTo(b.Key));
                string line = "PROBE " + tag + " cam=" + cam.name + " pos=" + cam.transform.position + " fwd=" + cam.transform.forward + " rect=" + cam.pixelRect + " dir=" + ray.direction + " n=" + hits.Count + " (" + pt + ")";
                for (int i = 0; i < hits.Count && i < 8; i++)
                {
                    var r = hits[i].Value; string ms = "";
                    foreach (var m in r.sharedMaterials) if (m != null) ms += m.name + "[" + (m.shader != null ? m.shader.name : "?") + (m.HasProperty("_ICE_Offset") ? " ice=" + m.GetFloat("_ICE_Offset").ToString("F2") : "") + "] ";
                    line += " | " + hits[i].Key.ToString("F1") + " " + r.gameObject.name + " " + ms;
                }
                Write(line);
              }
            }
        }

        // FINALAV: avatars in the finale scenes at every shot (FZ-38: one avatar per player on the pyramid)
        void LogFinaleAvatars(string tag)
        {
            string sn = SceneManager.GetActiveScene().name;
            if (!sn.StartsWith("Final")) return;
            string line = "FINALAV " + tag + " clients=" + Wish.Core.Singleton<Wish.PG.Clients>.Instance.GetCount();
            foreach (var a in UnityEngine.Object.FindObjectsByType<KnowledgeIsPower.AvatarController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var cam = Camera.allCameras.Length > 0 ? Camera.allCameras[0] : null;
                line += " | " + a.name + " slot=" + a.SlotId + " active=" + a.gameObject.activeInHierarchy + " pos=" + a.transform.position + " parent=" + (a.transform.parent != null ? a.transform.parent.name : "-");
            }
            Write(line);
        }

        void Shot(string scene, string reason)
        {
            LogFinaleAvatars(scene + "_" + reason);
            ProbeShot(scene + "_" + reason);
            m_pendingShots.Add(Path.Combine(m_dir, (m_seq++).ToString("D4") + "_" + scene + "_" + reason + ".png"));
        }

        // Shots taken a little after a scene load or a flow change (the frame of the change itself is usually still black).
        readonly List<KeyValuePair<float, string>> m_delayed = new List<KeyValuePair<float, string>>();

        void ShotLater(float delay, string name)
        {
            m_delayed.Add(new KeyValuePair<float, string>(Time.unscaledTime + delay, name));
        }

        // one line about the UI event system: current module, selected object, navigation events on
        static string s_lastCoros = "";

        // Names of the game coroutines currently running (CoroutineManager.m_StoredCoroutines), logged when the set changes.
        static string Coroutines()
        {
            try
            {
                var f = typeof(CoroutineManager).GetField("m_StoredCoroutines", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                var cf = typeof(CoroutineManager.CustomCoroutine).GetField("m_Coroutine", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var dict = f.GetValue(null) as System.Collections.IDictionary;
                var names = new System.Collections.Generic.List<string>();
                foreach (System.Collections.DictionaryEntry kv in dict)
                    foreach (var c in (System.Collections.IEnumerable)kv.Value)
                    {
                        var e = cf.GetValue(c);
                        if (e == null) continue;
                        var sf = e.GetType().GetField("<>1__state", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                        names.Add(e.GetType().Name + (sf != null ? ":" + sf.GetValue(e) : ""));
                    }
                return string.Join(",", names);
            }
            catch (System.Exception ex)
            {
                return "err:" + ex.Message;
            }
        }

        static string MenuProbe()
        {
            try
            {
                var md = UnityEngine.Object.FindObjectOfType<MenuDisplay>(); var pg = UnityEngine.Object.FindObjectOfType<PauseGame>();
                return "inFront=" + FrontEndSequence.s_InFrontend + " canPause=" + (pg != null && pg.CanPause)
                    + " mdEnabled=" + (md != null && md.Enabled) + " playerList=" + PlayerListDisplay.PlayerListActive
                    + " trans=" + Menu.MenuInTransition + " loading=" + Menu.m_Loading + " active=" + Menu.MenuActive
                    + " page=" + (Menu.CurrentMenuPage != null ? Menu.CurrentMenuPage.name + "@" + Menu.CurrentMenuPage.MenuPagePosition : "null");
            }
            catch (Exception e) { return "err " + e.GetType().Name; }
        }

        static string Probe()
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (es == null)
                return "eventsystem=none";
            var m = es.currentInputModule;
            return "eventsystem=" + es.name + " module=" + (m == null ? "none" : m.GetType().Name + "(active=" + m.isActiveAndEnabled + ")") +
                   " selected=" + (es.currentSelectedGameObject == null ? "none" : es.currentSelectedGameObject.name) +
                   " nav=" + es.sendNavigationEvents + " modules=" + es.GetComponents<UnityEngine.EventSystems.BaseInputModule>().Length;
        }

        void OnKey(PortKeyEvent e, bool down)
        {
            Write("KEY " + Now.ToString("F2") + " " + (down ? "down " : "up ") + e.spec);
        }

        // -kipScene <name>: load that scene directly (single mode) a few seconds after start, for looking at a set
        // without playing a game. Room tints normally come from ScenarioColouriser; default them when it is absent.
        static bool s_kwLogged;
        bool m_kipPoke;
        float m_kipPokeNext;
        // KIP-DIAG: podium check. Triggers the win-scene animator and logs the Flap_* rotations until the render.
        void KipPoke()
        {
            if (!m_kipPoke || Time.unscaledTime < m_kipPokeNext) return;
            m_kipPokeNext = Time.unscaledTime + 0.25f;
            var flap = GameObject.Find("Flap_01");
            if (flap == null) return;
            if (m_kipPokeT0 < 0f) m_kipPokeT0 = Time.unscaledTime;
            if (m_kipPokeDone == 0 && Time.unscaledTime > m_kipPokeT0 + 1.5f)
            {
                m_kipPokeDone = 1;
                foreach (var a in UnityEngine.Object.FindObjectsByType<Animator>(FindObjectsSortMode.None))
                    if (a.runtimeAnimatorController != null && a.runtimeAnimatorController.name == "WinFlowController") { a.SetTrigger("WinnerIN"); Write("INFO poke WinnerIN " + a.name); }
            }
            Write("FLAP " + Time.unscaledTime.ToString("F1") + " f1=" + flap.transform.localEulerAngles.ToString("F1") + " f5=" + GameObject.Find("Flap_05").transform.localEulerAngles.ToString("F1") + " q1=" + flap.transform.localRotation.ToString("F3") + " st=" + AnimStates());
        }
        int m_kipPokeDone;
        float m_kipPokeT0 = -1f;
        static string AnimStates()
        {
            foreach (var a in UnityEngine.Object.FindObjectsByType<Animator>(FindObjectsSortMode.None))
                if (a.runtimeAnimatorController != null && a.runtimeAnimatorController.name == "WinFlowController")
                {
                    var si = a.GetCurrentAnimatorStateInfo(0);
                    var clips = a.GetCurrentAnimatorClipInfo(0);
                    return si.shortNameHash + " t=" + si.normalizedTime.ToString("F2") + " " + (clips.Length > 0 ? clips[0].clip.name + " len=" + clips[0].clip.length + " legacy=" + clips[0].clip.legacy : "-") + " trig=" + a.GetBool("WinnerIN") + " tr=" + a.IsInTransition(0) + " en=" + a.enabled + " act=" + a.gameObject.activeInHierarchy + " pc=" + a.parameterCount + " lc=" + a.layerCount + " in=" + string.Join(",", System.Array.FindAll(new[] { "Reset", "WinnerIN", "WinnerScroll", "CloseUp_01", "CloseUp_02", "OUT", "WinnerEVERYONE", "EveryoneReveal", "Finish" }, n => a.GetCurrentAnimatorStateInfo(0).IsName(n)));
                }
            return "?";
        }

        void KipSceneTick()
        {
            KipPoke();
            if (m_kipScene == null || Time.unscaledTime < m_kipLoadAt || m_kipRenderAt < 0f)
                return;
            if (m_kipQueue == null)
                m_kipQueue = new List<string>(m_kipScene.Split(','));
            if (m_kipRenderAt > 0f)
            {
                if (Time.unscaledTime >= m_kipRenderAt)
                {
                    m_kipRenderAt = 0f;
                    KipRender();
                    m_kipLoadAt = Time.unscaledTime;
                }
                return;
            }
            if (m_kipQueue.Count == 0)
            {
                m_kipScene = null;
                m_kipRenderAt = -1f;
                return;
            }
            string name = m_kipQueue[0];
            m_kipQueue.RemoveAt(0);
            Write("INFO kipScene " + name);
            m_kipRenderAt = Time.unscaledTime + 4f;
            if (name.StartsWith("Finale_Pyramid")) { m_kipRenderAt = Time.unscaledTime + 16f; m_kipPoke = true; }
            SceneManager.LoadScene(name);
            Shader.SetGlobalColor("_BackgroundTint", new Color(0.62f, 0.12f, 0.45f, 1f));
            Shader.SetGlobalColor("_PrimaryTint", new Color(0.8f, 0.5f, 0.1f, 1f));
            Shader.SetGlobalColor("_SecondaryTint", new Color(0.3f, 0.6f, 0.9f, 1f));
        }

        // Offscreen render of every camera of the loaded scene (works in -batchmode and with a locked screen, where
        // the window never presents): <dir>/kipscene_<scene>.png, 1280x720.
        void KipRender()
        {
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var cams = new List<Camera>(Camera.allCameras);
            if (cams.Count == 0)
            {
                // room scenes carry no camera (the main camera lives in Party-Master): frame the renderers' bounds
                bool any = false;
                Bounds bb = new Bounds();
                foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (!r.enabled || r is ParticleSystemRenderer) continue;
                    if (!any) { bb = r.bounds; any = true; } else bb.Encapsulate(r.bounds);
                }
                var go = new GameObject("KipSceneCamera");
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = 50f; cam.nearClipPlane = 0.3f; cam.farClipPlane = 500f;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.1f, 0.1f, 0.1f);
                float d = Mathf.Max(bb.extents.magnitude * 1.1f, 5f);
                go.transform.position = bb.center + new Vector3(0f, bb.extents.y * 0.2f, -d);
                go.transform.LookAt(bb.center);
                Write("INFO kipCamera bounds " + bb.center + " " + bb.size);
                cams.Add(cam);
            }
            cams.Sort((a, b) => a.depth.CompareTo(b.depth));
            foreach (var c in cams)
            {
                if (c.targetTexture != null || !c.enabled)
                    continue;
                c.targetTexture = rt;
                c.aspect = 16f / 9f;
                try { c.Render(); }
                catch (Exception e) { Write("ERR kipRender " + c.name + " " + e.Message); }
                c.targetTexture = null;
            }
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            string scene = SceneManager.GetActiveScene().name;
            File.WriteAllBytes(Path.Combine(m_dir, "kipscene_" + scene + ".png"), tex.EncodeToPNG());
            Write("INFO kipRender " + scene + " cameras=" + cams.Count);
        }

        // -portSweep: in the finale scenes cycle bloom variants (original, bloom off, dirt off, threshold as linear, intensity/3,
        // post-processing off), one shot each; look-dev tool for comparing against the reference video.
        bool m_sweep;
        float m_sweepScale = 1f, m_sweepCool;
        bool m_sweepDone, m_sweepApplied;
        string m_sweepScene;
        float m_sweepNext;
        int m_sweepI = -1;
        readonly Dictionary<UnityEngine.PostProcessing.PostProcessingProfile, bool[]> m_origOn = new Dictionary<UnityEngine.PostProcessing.PostProcessingProfile, bool[]>();
        readonly Dictionary<UnityEngine.PostProcessing.PostProcessingProfile, UnityEngine.PostProcessing.BloomModel.Settings> m_orig =
            new Dictionary<UnityEngine.PostProcessing.PostProcessingProfile, UnityEngine.PostProcessing.BloomModel.Settings>();

        void SweepTick()
        {
            if (!m_sweep || Time.unscaledTime < m_sweepNext) return;
            string sc = SceneManager.GetActiveScene().name;
            var behaviours = UnityEngine.Object.FindObjectsByType<UnityEngine.PostProcessing.PostProcessingBehaviour>(FindObjectsSortMode.None);
            var sel = new List<UnityEngine.PostProcessing.PostProcessingBehaviour>();
            foreach (var b in behaviours)
                if (b.profile != null)
                    foreach (string pre in m_sweepScene.Split(','))
                        if (b.profile.name.Contains(pre)) { sel.Add(b); break; }
            behaviours = sel.ToArray();
            if (behaviours.Length == 0) { m_sweepI = -1; return; }
            if (m_sweepI < 0) { if (Time.unscaledTime < m_sweepCool) return; m_sweepScale = Time.timeScale; Time.timeScale = 0f; }
            m_sweepNext = Time.unscaledTime + 0.4f;
            if (m_sweepI >= 0 && m_sweepApplied) { m_sweepApplied = false; Shot("sweep", "v" + m_sweepI); return; }
            m_sweepApplied = true;
            m_sweepI = (m_sweepI + 1) % 10;
            if (m_sweepI == 0 && m_sweepDone) { m_sweepDone = false; Time.timeScale = m_sweepScale; m_sweepCool = Time.unscaledTime + 45f; m_sweepI = -1; return; }
            if (m_sweepI == 9) m_sweepDone = true;
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("SunBurst")) r.enabled = m_sweepI != 9;
            foreach (var b in behaviours)
            {
                var prof = b.profile;
                if (prof == null) continue;
                if (!m_orig.ContainsKey(prof)) { m_orig[prof] = prof.bloom.settings; m_origOn[prof] = new[] { prof.ambientOcclusion.enabled, prof.screenSpaceReflection.enabled, prof.motionBlur.enabled, prof.antialiasing.enabled }; }
                var on = m_origOn[prof];
                prof.ambientOcclusion.enabled = on[0] && m_sweepI != 6 && m_sweepI != 8;
                prof.screenSpaceReflection.enabled = on[1] && m_sweepI != 6 && m_sweepI != 8;
                prof.motionBlur.enabled = on[2] && m_sweepI != 8;
                var st = m_orig[prof];
                prof.bloom.enabled = m_sweepI != 1 && m_sweepI != 8;
                b.enabled = true;
                switch (m_sweepI)
                {
                    case 2: st.lensDirt.intensity = 0f; break;
                    case 3: st.bloom.threshold = Mathf.LinearToGammaSpace(Mathf.GammaToLinearSpace(st.bloom.threshold) * 2f); break;
                    case 4: st.bloom.threshold = Mathf.LinearToGammaSpace(Mathf.GammaToLinearSpace(st.bloom.threshold) * 4f); break;
                    case 5: st.bloom.threshold = Mathf.LinearToGammaSpace(Mathf.GammaToLinearSpace(st.bloom.threshold) * 8f); break;
                    case 7: st.bloom.intensity /= 3f; break;
                }
                prof.bloom.settings = st;
            }
            if (m_sweepI == 0)
                foreach (var c in Camera.allCameras)
                    Write("INFO cam " + c.name + " fov=" + c.fieldOfView + " pos=" + c.transform.position + " rot=" + c.transform.eulerAngles + " rt=" + (c.targetTexture != null ? c.targetTexture.name : "screen") + " depth=" + c.depth + " hdr=" + c.allowHDR + " aspect=" + c.aspect + " pp=" + (c.GetComponent<UnityEngine.PostProcessing.PostProcessingBehaviour>() != null));
            Write("INFO sweep variant " + m_sweepI + " behaviours=" + behaviours.Length);
        }

        static string s_lastDots = "";
        static string DotInfo(UnityEngine.UI.Image im)
        {
            var cv = im.canvas; var rt = im.rectTransform; var cr = im.canvasRenderer;
            var cam = cv != null ? (cv.worldCamera != null ? cv.worldCamera : Camera.main) : null;
            Vector3 w = rt.TransformPoint(rt.rect.center);
            Vector3 sp = cam != null ? cam.WorldToScreenPoint(w) : w;
            return "[img=" + im.name + " path=" + im.transform.parent.parent.name + " sprite=" + (im.sprite != null ? im.sprite.name + "/" + im.sprite.texture.name : "null") + " mat=" + im.material.name + "/" + im.material.shader.name + " col=" + im.color + " crAlpha=" + cr.GetAlpha() + " cull=" + cr.cull + " canvas=" + (cv != null ? cv.name + ",mode=" + cv.renderMode + ",order=" + cv.sortingOrder + ",layer=" + LayerMask.LayerToName(cv.gameObject.layer) : "none") + " cam=" + (cam != null ? cam.name : "null") + " screen=" + sp + " size=" + rt.rect.size + " lossy=" + rt.lossyScale + " verts=" + im.mainTexture + "]";
        }
        static bool s_forced;
        static string DotProbe()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var q in Resources.FindObjectsOfTypeAll<AnimationQueue>())
            {
                if (!q.gameObject.scene.IsValid()) continue;
                var a = q.m_Animation;
                if (a == null) continue;
                float sum = 0; int n = 0, shown = 0;
                foreach (var im in a.GetComponentsInChildren<UnityEngine.UI.Image>(true)) { n++; sum += im.fillAmount; if (im.fillAmount > 0.01f && im.enabled && im.gameObject.activeInHierarchy) { shown++; if (shown == 1) sb.Append(DotInfo(im)); } }
                if (shown > 0)
                {
                    var rtq = q.GetComponent<RectTransform>();
                    var tmq = q.GetComponentInChildren<TMPro.TMP_Text>(true);
                    sb.Append("[layout " + (rtq != null ? rtq.rect.size.ToString("F1") + " scale=" + rtq.lossyScale.x.ToString("F3") : "?") + " tmp=" + (tmq != null ? "'" + tmq.text + "' rect=" + tmq.rectTransform.rect.size.ToString("F1") + " prefH=" + tmq.preferredHeight.ToString("F1") + " fs=" + tmq.fontSize.ToString("F1") + " lu=" + UnityEngine.UI.LayoutUtility.GetPreferredHeight(tmq.rectTransform).ToString("F1") + " min=" + tmq.minHeight + " flex=" + tmq.flexibleHeight + " minw=" + tmq.minWidth + " pw=" + tmq.preferredWidth.ToString("F1") + " fw=" + tmq.flexibleWidth + " isLE=" + (tmq is UnityEngine.UI.ILayoutElement) + " le.pref=" + ((UnityEngine.UI.ILayoutElement)tmq).preferredHeight + " le.prio=" + ((UnityEngine.UI.ILayoutElement)tmq).layoutPriority + " enabled=" + tmq.isActiveAndEnabled + " comps=" + tmq.GetComponents(typeof(UnityEngine.UI.ILayoutElement)).Length : "none") + "]");
                    if (tmq != null && !s_kwLogged) { s_kwLogged = true; var mm = tmq.fontSharedMaterial; s_instance.Write("DOTS material " + (mm != null ? mm.name + " shader=" + mm.shader.name + " kw=" + string.Join(",", mm.shaderKeywords) + " glowOuter=" + (mm.HasProperty("_GlowOuter") ? mm.GetFloat("_GlowOuter") : -1) : "none") + " font=" + (tmq.font != null ? tmq.font.name : "?") + " mesh-verts=" + (tmq.mesh != null ? tmq.mesh.vertexCount : -1)); }
                    if (tmq != null && !s_forced) { s_forced = true; UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(rtq); s_instance.Write("DOTS forced rebuild layout=" + rtq.rect.size.ToString("F1") + " tmp=" + tmq.rectTransform.rect.size.ToString("F1")); }
                }
                if (sum > 0.01f || a.isPlaying)
                    sb.Append(q.name + "/" + a.name + "(act=" + q.gameObject.activeInHierarchy + ",playing=" + a.isPlaying + ",imgs=" + n + ",fillsum=" + sum.ToString("F1") + ",shown=" + shown + "),");
            }
            return sb.ToString();
        }

        // KIP-DIAG: -portPowerShots. While the PowerPlay scene's PowerPlayAssets_Prefab is active (PowerPlayRevealFlow, trivia and finale) the
        // game runs at timeScale 1 and a shot is taken every 0.3 s; PPFX lines in events.log carry the FSM state, power play id, victim and
        // assailant, so shots can be matched to power plays. Restores the -portTimeScale value afterwards.
        bool m_powerShots, m_ppActive;
        float m_ppNext, m_ppSavedScale;
        int m_ppCount, m_ppIdle;
        void PowerPlayTick()
        {
            if (!m_powerShots || Time.unscaledTime < m_ppNext) return;
            m_ppNext = Time.unscaledTime + 0.3f;
            GameObject go = GameObject.Find("PowerPlayAssets_Prefab");
            if (go != null && go.activeInHierarchy)
            {
                if (!m_ppActive) { m_ppActive = true; m_ppSavedScale = Time.timeScale; Time.timeScale = 1f; m_ppCount = 0; Write("PPFX begin timeScale was " + m_ppSavedScale); }
                var fsm = go.GetComponent<PlayMakerFSM>();
                string st = "", id = "", vic = "", ass = "";
                if (fsm != null)
                {
                    st = fsm.ActiveStateName;
                    id = fsm.FsmVariables.GetFsmInt("_PowerplayID").Value.ToString();
                    vic = fsm.FsmVariables.GetFsmString("_VictimPlayerID").Value;
                    ass = fsm.FsmVariables.GetFsmString("_AssailantPlayerID").Value;
                }
                // State 10 is the FSM's idle start state (scene active during the selection phase): only log it now and then
                bool idle = st == "State 10";
                if (idle && (m_ppIdle++ % 10) != 0) return;
                if (!idle) m_ppIdle = 0;
                if (m_ppCount++ < 200)
                {
                    Write("PPFX " + Now.ToString("F2") + " state=" + st + " pp=" + id + " victim=" + vic + " assailant=" + ass);
                    Shot(SceneManager.GetActiveScene().name, "pp" + id + "_" + st.Replace(" ", "").Replace("/", "_"));
                }
            }
            else if (m_ppActive)
            {
                m_ppActive = false;
                Time.timeScale = m_ppSavedScale;
                Write("PPFX end");
            }
        }

        // THEME lines: the room colour globals (SetRoomColours) whenever they change, so runs can be compared (FZ pair themes, -portSeed)
        Color m_themeSeen = new Color(-1, -1, -1, -1);
        void ThemeTick()
        {
            Color c = Shader.GetGlobalColor("_BackgroundTint");
            if (c == m_themeSeen) return;
            m_themeSeen = c;
            Color p = Shader.GetGlobalColor("_PrimaryTint");
            Write(string.Format(System.Globalization.CultureInfo.InvariantCulture, "THEME {0:F2} {1} bg={2:F2},{3:F2},{4:F2} primary={5:F2},{6:F2},{7:F2}",
                Now, SceneManager.GetActiveScene().name, c.r, c.g, c.b, p.r, p.g, p.b));
        }

        string m_toggle;
        float m_toggleAt;
        int m_toggleFrame;
        bool m_toggleOff;

        void ToggleTick()
        {
            if (m_toggle == null || Time.realtimeSinceStartup < m_toggleAt + 10f) return;
            float fps = (Time.frameCount - m_toggleFrame) / (Time.realtimeSinceStartup - m_toggleAt);
            Write("TOGGLE " + Now.ToString("F1") + " " + m_toggle + (m_toggleOff ? " off " : " on ") + fps.ToString("F1") + " fps");
            m_toggleAt = Time.realtimeSinceStartup;
            m_toggleFrame = Time.frameCount;
            m_toggleOff = !m_toggleOff;
            foreach (MonoBehaviour b in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
                if (b.GetType().Name == m_toggle) b.enabled = !m_toggleOff;
        }

        void Update()
        {
            ThemeTick();
            ToggleTick();
            PowerPlayTick();
            SweepTick();
            KipSceneTick();
            if (m_keys.Count > 0)
                PortKeyScript.Tick(m_keys, Time.realtimeSinceStartup, OnKey);
            if (m_pendingShots.Count > 0)
            {
                ScreenCapture.CaptureScreenshot(m_pendingShots[0]);
                m_pendingShots.RemoveAt(0);
            }
            for (int i = 0; i < m_delayed.Count; i++)
                if (Time.unscaledTime >= m_delayed[i].Key)
                {
                    Shot(SceneManager.GetActiveScene().name, "state_" + m_delayed[i].Value);
                    m_delayed.RemoveAt(i);
                    break;
                }
            if (Time.unscaledTime >= m_next)
            {
                m_next = Time.unscaledTime + m_interval;
                Shot(SceneManager.GetActiveScene().name, "timer");
                Write("STATE " + Now.ToString("F2") + " " + Probe());
                Write("MENU " + Now.ToString("F2") + " " + MenuProbe());
                string dots = DotProbe();
                if (dots != s_lastDots) { s_lastDots = dots; Write("DOTS " + Now.ToString("F2") + " " + dots); if (dots.Contains("shown=9")) ShotLater(0.3f, "dots"); }
                string coros = Coroutines();
                if (coros != s_lastCoros)
                {
                    s_lastCoros = coros;
                    // flow state change: name it after the first game coroutine (Trivia..., Sorting..., Win...) and shoot 1.5 s later
                    string[] parts = coros.Split(','); string first = coros.Length > 0 ? parts[parts.Length - 1] : "none";
                    int colon = first.IndexOf(':');
                    if (colon > 0) first = first.Substring(0, colon);
                    if (first.EndsWith("d__1") || first.Length > 28) first = first.Substring(0, Math.Min(first.Length, 28));
                    first = first.Replace("<", "").Replace(">", "_").Replace("/", "_");
                    if (Time.unscaledTime - m_lastFlowShot > 2f) { m_lastFlowShot = Time.unscaledTime; ShotLater(1.5f, "flow_" + first); }
                    Write("COROS " + Now.ToString("F2") + " " + coros);
                }
            }
        }

        void OnDestroy()
        {
            if (s_instance == this)
                s_instance = null;
        }
    }
}
