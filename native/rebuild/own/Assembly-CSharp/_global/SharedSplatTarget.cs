// The port's own code: one paint texture shared by every renderer below this object that uses sharedBaseTexture.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

public class SharedSplatTarget : MonoBehaviour
{
    public Texture sharedBaseTexture;
    public string Shader_Property_Name;
    public int rtWidth = 1024;
    public int rtHeight = 1024;
    public Material fadeEffectMaterial;
    public int fadeWaitFrames = 100;
    public int fadeIterationFrames = 250;

    RenderTexture m_paint;
    Coroutine m_fade;

    // the empty paint colour is an sRGB texture, the empty relief a linear one
    public bool IsNormalMap => !GraphicsFormatUtility.IsSRGBFormat(sharedBaseTexture.graphicsFormat);

    struct Slot
    {
        public Renderer renderer;
        public int index;
    }

    // material slots below this object that show the base texture or our painted copy of it
    List<Slot> FindSlots()
    {
        var slots = new List<Slot>();
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            if (r.GetComponent<SplatIgnoreUVPaint>() != null) continue;
            var materials = r.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] == null || !materials[i].HasProperty(Shader_Property_Name)) continue;
                var texture = materials[i].GetTexture(Shader_Property_Name);
                if (texture == sharedBaseTexture || (m_paint != null && texture == m_paint)) slots.Add(new Slot { renderer = r, index = i });
            }
        }
        return slots;
    }

    void Show(List<Slot> slots, Texture texture)
    {
        foreach (var slot in slots) slot.renderer.materials[slot.index].SetTexture(Shader_Property_Name, texture);
    }

    void CreatePaint()
    {
        bool normal = IsNormalMap;
        m_paint = new RenderTexture(rtWidth, rtHeight, 0, RenderTextureFormat.ARGB32,
            normal ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
        m_paint.wrapMode = TextureWrapMode.Repeat;
        var previous = RenderTexture.active;
        bool srgbWrite = GL.sRGBWrite;
        GL.sRGBWrite = !normal;
        if (normal)
        {
            // flat, with x in alpha and red left at 1 (the game's normal map layout)
            RenderTexture.active = m_paint;
            GL.Clear(false, true, new Color(1f, 0.5f, 0.5f, 0.5f));
        }
        else
            Graphics.Blit(sharedBaseTexture, m_paint);
        GL.sRGBWrite = srgbWrite;
        RenderTexture.active = previous;
    }

    /// <summary>Draws the stamp over the renderers as they are posed now, laid out by their second UV set.
    /// The renderers draw themselves: a player keeps no CPU copy of these meshes to bake a pose from.</summary>
    /// <returns>Material slots drawn.</returns>
    public int Draw(Material stamp, bool readsCurrent)
    {
        if (sharedBaseTexture == null) return 0;
        var slots = FindSlots();
        if (slots.Count == 0) return 0;
        if (m_paint == null) CreatePaint();
        Show(slots, m_paint);

        RenderTexture current = null;
        if (readsCurrent)
        {
            current = RenderTexture.GetTemporary(m_paint.descriptor);
            Graphics.CopyTexture(m_paint, current);
            stamp.SetTexture("_OrigN", current);
        }
        int drawn = 0;
        var commands = new CommandBuffer();
        commands.SetRenderTarget(m_paint);
        commands.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(0f, 1f, 0f, 1f, -1f, 100f));
        foreach (var slot in slots)
        {
            var r = slot.renderer;
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            commands.DrawRenderer(r, stamp, slot.index, 0);
            drawn++;
        }
        var previous = RenderTexture.active;
        bool srgbWrite = GL.sRGBWrite;
        GL.sRGBWrite = m_paint.sRGB;
        Graphics.ExecuteCommandBuffer(commands);
        commands.Release();
        GL.sRGBWrite = srgbWrite;
        RenderTexture.active = previous;
        if (current != null) RenderTexture.ReleaseTemporary(current);
        return drawn;
    }

    public void TriggerFade()
    {
        StopFade();
        if (fadeEffectMaterial != null && m_paint != null && isActiveAndEnabled) m_fade = StartCoroutine(Fade());
    }

    public void StopFade()
    {
        if (m_fade != null) StopCoroutine(m_fade);
        m_fade = null;
    }

    IEnumerator Fade()
    {
        for (int i = 0; i < fadeWaitFrames; i++) yield return null;
        for (int i = 0; i < fadeIterationFrames; i++)
        {
            var faded = RenderTexture.GetTemporary(m_paint.descriptor);
            bool srgbWrite = GL.sRGBWrite;
            GL.sRGBWrite = m_paint.sRGB;
            Graphics.Blit(m_paint, faded, fadeEffectMaterial);
            GL.sRGBWrite = srgbWrite;
            Graphics.CopyTexture(faded, m_paint);
            RenderTexture.ReleaseTemporary(faded);
            yield return null;
        }
        m_fade = null;
    }

    /// <summary>Puts the original texture back and frees the painted copy.</summary>
    public void Restore()
    {
        StopFade();
        if (m_paint == null) return;
        Show(FindSlots(), sharedBaseTexture);
        Release();
    }

    void Release()
    {
        if (m_paint == null) return;
        m_paint.Release();
        Destroy(m_paint);
        m_paint = null;
    }

    void OnDestroy() => Release();
}
