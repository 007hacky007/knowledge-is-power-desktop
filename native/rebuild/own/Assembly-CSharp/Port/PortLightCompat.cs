// KIP-COMPAT: the scenes were lit with Enlighten realtime GI (Unity 5.6). The export keeps no usable GI data (LightingData
// assets are stubs, light probe sets and static flags are stripped, the Enlighten precompute in Media/GI is not readable
// by Unity 6), so the indirect/bounce part of the light is missing and surfaces that live on it (podium deck, board
// frames, plates, clouds) come out dark. This scales the scene ambient to stand in for it: RenderSettings.ambientIntensity
// is multiplied by KipAmbientScale whenever a scene (re)sets it. -kipAmbient <f> overrides the factor (1 = off).
using System;
using UnityEngine;

namespace KipPort
{
    public sealed class PortLightCompat : MonoBehaviour
    {
        public static float KipAmbientScale = 1.6f;
        // the finale sets (cloud cards at the sides, podium deck) live on bounce light the most; the video look is pastel there
        public static float KipFinaleScale = 2.6f;
        static bool s_override;
        // per scene-name prefix ambient scale replacing KipAmbientScale (longest prefix wins); tried Room_01 0.6 for FZ-09 (floor L89 vs 74): the floor is lit by the direct light, L only 89 -> 87.6, so no entry
        static readonly System.Collections.Generic.Dictionary<string, float> s_ambientScene = new System.Collections.Generic.Dictionary<string, float>
        {
        };
        // KIP-COMPAT: albedo-proportional emission fill ("_KipGIFill", see KipSF.cginc) per scene-name prefix, longest prefix wins.
        // The scalar above cannot light surfaces that lived on Enlighten GI only (front end wall: no reaction to ambient at all).
        static readonly System.Collections.Generic.Dictionary<string, float> s_fill = new System.Collections.Generic.Dictionary<string, float>
        {
            { "FrontEnd", 0.22f },
            { "Room_", 0.10f },
            { "Room_01", 0f },      // door select: the floor is already too bright (FZ-09)
            { "Final", 0.13f },
            { "Finale", 0.02f },    // podium deck is already near the video at 0.02, 0.16 made it L70 vs 41 (FZ-12)
        };
        // KIP-COMPAT: per material multiplier of the fill ("_KipGIFillMul" in the shaders, default 1), by material name (instances: " (Instance)" is stripped).
        // The scene fill cannot fit every material (frame glitter takes 0.10 on the floor boards but not on the hanging placard, the finale cardboard clouds
        // are far paler in the video), so single materials are scaled here. Applied after every scene load.
        static readonly System.Collections.Generic.Dictionary<string, float> s_matFill = new System.Collections.Generic.Dictionary<string, float>
        {
            { "PhonePrompt_Glitter", 0f },  // the hanging "Answer Now" placard frame stays at its pre-fill look (P06a passed 3.7 before the Room_ fill, 8.2 with it)
            { "PhonePrompt_Main", 0f },
            // tried and rejected (run fz2-a vs fz2-base, same seed): AnswerRollerFrame/Glitter x4 turned P07a 6.0 -> 12.6 (chroma b 39 vs 13), Cloud x2.5 gave L 72-75 against 58-63 (P13c/d, P14b worse),
            // Finale_BackgroundSet x3 overshot the yellow arch (L 71 vs 56); with the forced themes these materials are already close in L at x1
        };
        float m_matScan = -1f;
        string m_matScene = "";
        void ApplyMaterialFill()
        {
            if (s_matFill.Count == 0) return;
            string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (m == null || !m.HasProperty("_KipGIFillMul")) continue;
                string n = m.name;
                int i = n.IndexOf(" (Instance)", StringComparison.Ordinal);
                if (i > 0) n = n.Substring(0, i);
                float v;
                if (s_matFill.TryGetValue(scene + "/" + n, out v) || s_matFill.TryGetValue(n, out v)) m.SetFloat("_KipGIFillMul", v);
            }
        }
        // KIP-COMPAT (Lighting pass 1): data-derived ambient. The scene's main reflection probe (a baked capture of the lit room, so it
        // carries the Enlighten bounce light) is projected to SH by Unity itself: the probe cubemap is put on a temporary skybox, the
        // ambient probe is read back, then restored and used as a Custom ambient probe. -kipAmbProbe <k> scales it (1 = raw),
        // 'match' scales it to the luminance of the scalar-compensated skybox ambient (shape and colour from the probe only), 'off' (default) keeps the scalar.
        public static string AmbProbeMode = "off";
        static string s_ambProbeScene = "";
        // 'tri[=g]': Trilight ambient from the colours the scene file still stores (m_AmbientSkyColor/Equator/Ground, authored in the editor, ignored by
        // 5.6 in Skybox mode but their level matches the scalar-compensated skybox ambient in most scenes), scene intensity x g, no scalar.
        System.Collections.IEnumerator TriAmbient(string scene)
        {
            yield return null; yield return null;
            if (scene != UnityEngine.SceneManagement.SceneManager.GetActiveScene().name) yield break;
            float g = 1f;
            if (AmbProbeMode.StartsWith("tri=")) float.TryParse(AmbProbeMode.Substring(4), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out g);
            float baseInt = m_base > 0f ? m_base : RenderSettings.ambientIntensity;
            s_ambProbeScene = scene;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientIntensity = baseInt * g;
            Debug.Log("[KipAmb] " + scene + " trilight sky=" + RenderSettings.ambientSkyColor + " eq=" + RenderSettings.ambientEquatorColor + " ground=" + RenderSettings.ambientGroundColor + " intensity=" + RenderSettings.ambientIntensity);
        }
        System.Collections.IEnumerator ProbeAmbient(string scene)
        {
            if (AmbProbeMode.StartsWith("tri")) { yield return TriAmbient(scene); yield break; }
            yield return new WaitForSecondsRealtime(2f);
            if (RenderSettings.skybox == null || scene != UnityEngine.SceneManagement.SceneManager.GetActiveScene().name) yield break;
            ReflectionProbe best = null; float bestVol = -1f;
            foreach (var pr in UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
            {
                if (!pr.isActiveAndEnabled) continue;
                var tex = pr.customBakedTexture != null ? pr.customBakedTexture : pr.bakedTexture;
                if (!(tex is Cubemap)) continue;
                float v = pr.size.x * pr.size.y * pr.size.z;
                if (v > bestVol) { bestVol = v; best = pr; }
            }
            if (best == null) { Debug.Log("[KipAmb] " + scene + " no cubemap probe, scalar kept"); yield break; }
            var cube = best.customBakedTexture != null ? best.customBakedTexture : best.bakedTexture;
            var skyOld = RenderSettings.skybox; float intOld = RenderSettings.ambientIntensity;
            var modeOld = RenderSettings.ambientMode;
            if (modeOld != UnityEngine.Rendering.AmbientMode.Skybox) { Debug.Log("[KipAmb] " + scene + " ambient mode " + modeOld + ", scalar kept"); yield break; }
            s_ambProbeScene = scene; // keeps LateUpdate from rescaling while the intensity is 1
            RenderSettings.ambientIntensity = 1f; DynamicGI.UpdateEnvironment();
            yield return null; yield return null;
            var shBase = RenderSettings.ambientProbe;
            var mat = new Material(skyOld);
            mat.SetTexture("_Tex", cube); mat.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 0.5f)); mat.SetFloat("_Exposure", 1f); mat.SetFloat("_Rotation", 0f);
            RenderSettings.skybox = mat; DynamicGI.UpdateEnvironment();
            yield return null; yield return null; yield return null;
            var shProbe = RenderSettings.ambientProbe;
            RenderSettings.skybox = skyOld; Destroy(mat);
            float lB = Lum0(shBase), lP = Lum0(shProbe);
            float k;
            if (AmbProbeMode == "match")
            {
                k = lP > 1e-5f ? lB * intOld / lP : 1f; // intOld already carries the scalar compensation
            }
            else if (AmbProbeMode == "log") k = 1f;
            else if (!float.TryParse(AmbProbeMode, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out k)) k = 1f;
            Debug.Log("[KipAmb] " + scene + " probe=" + best.name + "/" + cube.name + " skyL0=" + lB.ToString("F3") + " (x" + intOld + ") probeL0=" + lP.ToString("F3")
                + " k=" + k.ToString("F3") + " skyDC=" + shBase[0, 0].ToString("F3") + "," + shBase[1, 0].ToString("F3") + "," + shBase[2, 0].ToString("F3")
                + " probeDC=" + shProbe[0, 0].ToString("F3") + "," + shProbe[1, 0].ToString("F3") + "," + shProbe[2, 0].ToString("F3")
                + " probeY1=" + shProbe[0, 1].ToString("F3") + "," + shProbe[1, 1].ToString("F3") + "," + shProbe[2, 1].ToString("F3"));
            if (AmbProbeMode == "log") { RenderSettings.ambientIntensity = intOld; s_ambProbeScene = ""; m_applied = intOld; yield break; }
            RenderSettings.ambientProbe = shProbe * k;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Custom;
        }
        static float Lum0(UnityEngine.Rendering.SphericalHarmonicsL2 sh) { return 0.2126f * sh[0, 0] + 0.7152f * sh[1, 0] + 0.0722f * sh[2, 0]; }
        float m_applied = -1f, m_base = -1f;
        Color m_skyApplied;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            string[] a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
                if (string.Equals(a[i], "-kipAmbient", StringComparison.OrdinalIgnoreCase) && float.TryParse(a[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float f))
                { KipAmbientScale = f; KipFinaleScale = f; s_override = true; }
            for (int i = 0; i < a.Length - 1; i++)
                if (string.Equals(a[i], "-kipAmbProbe", StringComparison.OrdinalIgnoreCase)) AmbProbeMode = a[i + 1];
            for (int i = 0; i < a.Length - 1; i++)
                if (string.Equals(a[i], "-kipFill", StringComparison.OrdinalIgnoreCase))
                    foreach (string kv in a[i + 1].Split(','))
                    {
                        string[] p = kv.Split('=');
                        if (p.Length == 2 && float.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float fv)) s_fill[p[0]] = fv;
                    }
            for (int i = 0; i < a.Length - 1; i++)
                if (string.Equals(a[i], "-kipMat", StringComparison.OrdinalIgnoreCase)) // -kipMat Name=value,Scene/Name=value (experiments; the table above is the source of truth)
                    foreach (string kv in a[i + 1].Split(','))
                    {
                        string[] p = kv.Split('=');
                        if (p.Length == 2 && float.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float mv)) s_matFill[p[0]] = mv;
                    }
            var go = new GameObject("PortLightCompat") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<PortLightCompat>();
        }

        static float FillFor(string scene)
        {
            string best = null;
            foreach (var kv in s_fill)
                if (scene.StartsWith(kv.Key, StringComparison.Ordinal) && (best == null || kv.Key.Length > best.Length)) best = kv.Key;
            return best == null ? 0f : s_fill[best];
        }

        void OnEnable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (sc, mode) =>
            {
                m_matScan = Time.unscaledTime + 1.5f;
            };
        }

        void LateUpdate()
        {
            string sceneNow = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (sceneNow != m_matScene)
            {
                m_matScene = sceneNow; m_matScan = Time.unscaledTime + 1.5f;
                if (AmbProbeMode != "off") { s_ambProbeScene = ""; StartCoroutine(ProbeAmbient(sceneNow)); } // rooms load additively, so follow the active scene
            }
            if (m_matScan >= 0f && Time.unscaledTime >= m_matScan) { m_matScan = -1f; ApplyMaterialFill(); }
            Shader.SetGlobalFloat("_KipGIFill", FillFor(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name));
            float cur = RenderSettings.ambientIntensity;
            if (s_ambProbeScene == sceneNow) { m_applied = cur; }
            else if (Mathf.Abs(cur - m_applied) > 1e-4f)
            {
                m_base = cur; // a scene set a new value
                string sn = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                bool finale = sn.StartsWith("Final") || sn.StartsWith("Finale");
                float scale = finale ? KipFinaleScale : KipAmbientScale;
                if (!s_override)
                    foreach (var kv in s_ambientScene)
                        if (sn.StartsWith(kv.Key, StringComparison.Ordinal)) scale = kv.Value;
                m_applied = cur * scale;
                RenderSettings.ambientIntensity = m_applied;
                DynamicGI.UpdateEnvironment();
            }
        }
    }
}
