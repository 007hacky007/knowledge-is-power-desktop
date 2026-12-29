// The port's own code: the paint calls the game makes, stamping a decal into the SharedSplatTarget textures of a character.
using UnityEngine;
using UnityEngine.Rendering;

public static class NewSplat
{
    public class UVPaint_Options { }

    struct Options
    {
        public string property, normalProperty;
        public float size, angle, deepAlpha, bias, scale;
        public Color color;
        public int mask;
    }

    static readonly Options s_defaults = new Options
    {
        property = "_MainTex", normalProperty = "_BumpMap", size = 1f, angle = 0f, deepAlpha = 0.5f, bias = 0.65f, scale = 1f,
        color = Color.white, mask = (int)ColorWriteMask.All
    };

    static Options s_options = s_defaults;
    static Material s_colour, s_normal;
    static Transform s_quad, s_service;

    // the options hold until the next Create, Restore or Reset
    public static UVPaint_Options ShaderPropertyName(string value) { s_options.property = value; return null; }
    public static UVPaint_Options ShaderNormalPropertyName(string value) { s_options.normalProperty = value; return null; }
    public static UVPaint_Options DecalSize(float value) { s_options.size = value; return null; }
    public static UVPaint_Options AngleInDegrees(float value) { s_options.angle = value; return null; }
    public static UVPaint_Options Normalized_DeepAlpha(float value) { s_options.deepAlpha = value; return null; }
    public static UVPaint_Options DecalColor(Color value) { s_options.color = value; return null; }
    public static UVPaint_Options SplatNormalStrength(float bias, float scale) { s_options.bias = bias; s_options.scale = scale; return null; }
    /// <summary>Channels the paint writes, as ColorWriteMask bits (8 is red only).</summary>
    public static UVPaint_Options _SplatColourMask(int mask) { s_options.mask = mask; return null; }

    // BootFlow moves these two under an object that outlives the scenes; nothing else uses them
    public static Transform UVPaintQuadRenderer => s_quad;
    public static Transform UVPaintDecalService => s_service;

    public static void Pepare()
    {
        if (s_quad == null) s_quad = new GameObject("UVPaintQuadRenderer").transform;
        if (s_service == null) s_service = new GameObject("UVPaintDecalService").transform;
        LoadMaterials();
    }

    static void LoadMaterials()
    {
        if (s_colour != null) return;
        var shaders = Resources.Load<GameObject>("NewSplatShaders").GetComponent<NewSplatShaders>();
        s_colour = new Material(shaders.SplatOneSide2);
        s_normal = new Material(shaders.SplatOneSideNormal2);
    }

    public static void Create(GameObject target, GameObject sharedSplatRoot, Vector3 position, Quaternion rotation, Texture2D decal,
        params UVPaint_Options[] options)
    {
        Stamp(sharedSplatRoot != null ? sharedSplatRoot : target, position, rotation, decal, null);
    }

    public static void Create(GameObject target, GameObject sharedSplatRoot, Vector3 position, Quaternion rotation, Texture2D decal,
        Texture2D decalNormal, params UVPaint_Options[] options)
    {
        Stamp(sharedSplatRoot != null ? sharedSplatRoot : target, position, rotation, decal, decalNormal);
    }

    static void Stamp(GameObject root, Vector3 position, Quaternion rotation, Texture2D decal, Texture2D decalNormal)
    {
        var o = s_options;
        s_options = s_defaults;
        if (root == null || decal == null) return;
        LoadMaterials();

        // the decal is 0.6 times the given size wide, around the contact point, and goes right through along the orientation
        rotation *= Quaternion.Euler(0f, 0f, o.angle);
        Matrix4x4 toDecal = Matrix4x4.TRS(position, rotation, new Vector3(o.size * 0.6f, o.size * 0.6f, 20f)).inverse;
        foreach (var material in new[] { s_colour, s_normal })
        {
            material.SetMatrix("_KipDecal", toDecal);
            material.SetVector("_KipForward", rotation * Vector3.forward);
            material.SetTexture("_Dec", decal);
            material.SetFloat("_DeepAngle", o.deepAlpha);
        }
        s_colour.SetColor("_Color", o.color);
        s_colour.SetFloat("_ColorMask", o.mask);
        s_normal.SetTexture("_DecN", decalNormal);
        s_normal.SetFloat("_splatBias", o.bias);
        s_normal.SetFloat("_splatScale", o.scale);

        int drawn = 0;
        foreach (var shared in root.GetComponentsInChildren<SharedSplatTarget>(true))
        {
            if (shared.Shader_Property_Name == o.property)
            {
                drawn += shared.Draw(s_colour, false);
                // red alone in a normal map is the soot or frost mask, which wears off
                if (shared.IsNormalMap && o.mask == (int)ColorWriteMask.Red) shared.TriggerFade();
            }
            else if (decalNormal != null && shared.Shader_Property_Name == o.normalProperty)
            {
                shared.StopFade();
                drawn += shared.Draw(s_normal, true);
            }
        }
        // one line per throw, so a run's log tells whether paint was asked for and landed on anything
        Debug.Log("[Splat] " + o.property + (decalNormal != null ? "+" + o.normalProperty : "") + " on " + root.name + ": "
            + drawn + " slots, " + decal.name + " at " + position.ToString("F2") + " size " + o.size);
    }

    /// <summary>Takes the paint off the property's texture (all of it, not only under the decal).</summary>
    public static void Restore(GameObject target, Vector3 position, Quaternion rotation, Texture2D decal, params UVPaint_Options[] options)
    {
        var o = s_options;
        s_options = s_defaults;
        if (target == null) return;
        foreach (var shared in target.GetComponentsInChildren<SharedSplatTarget>(true))
            if (shared.Shader_Property_Name == o.property) shared.Restore();
    }

    public static void Reset(GameObject target)
    {
        var o = s_options;
        s_options = s_defaults;
        if (target == null) return;
        foreach (var shared in target.GetComponentsInChildren<SharedSplatTarget>(true))
            if (shared.Shader_Property_Name == o.property || shared.Shader_Property_Name == o.normalProperty) shared.Restore();
    }
}
