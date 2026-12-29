// Port's own light shafts: a spot light's square frustum, ray-marched in one additive pass and shadowed by a depth map
// seen from the light. The shader is native/rebuild/own-shaders/Hidden_Raymarch.shader, reached through the scenes'
// m_RaymarchShader field.
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Light))]
public class LightShafts : MonoBehaviour
{
	public List<Camera> m_Cameras;
	public float m_SpotNear, m_SpotFar;
	public float m_Brightness, m_BrightnessColored;
	public float m_Extinction;
	public bool m_Colored;
	public float m_ColorBalance = 1f; // divides the coloured brightness
	public bool m_AttenuationCurveOn;
	public AnimationCurve m_AttenuationCurve;
	public Shader m_RaymarchShader;
	public LayerMask m_CullingMask = ~0; // layers that block the light
	public int m_ShadowmapRes = 1024;

	Light m_light;
	Material m_material;
	Mesh m_mesh;
	Texture2D m_curve;
	RenderTexture m_depth;
	Camera m_eye; // hidden, at the light; only rendered by hand
	float m_near, m_far, m_tan;
	Vector3[] m_corners; // of the frustum, local
	readonly List<Camera> m_viewers = new List<Camera>(); // who sees the shaft this frame
	static readonly Plane[] s_planes = new Plane[6];

	void LateUpdate()
	{
		if (m_light == null) m_light = GetComponent<Light>();
		if (m_RaymarchShader == null || m_light.type != LightType.Spot) return;
		if (m_material == null)
		{
			m_material = new Material(m_RaymarchShader) { hideFlags = HideFlags.HideAndDontSave };
			m_curve = new Texture2D(64, 1, TextureFormat.RFloat, false, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
			for (int i = 0; i < 64; i++)
				m_curve.SetPixel(i, 0, new Color(m_AttenuationCurveOn ? m_AttenuationCurve.Evaluate(i / 63f) : 1f, 0f, 0f));
			m_curve.Apply();
		}

		// m_Colored selects which of the two brightness values is in use (the finale animates the coloured one)
		float brightness = (m_Colored ? m_BrightnessColored / m_ColorBalance : m_Brightness) * m_light.intensity;
		if (brightness <= 0f) return;

		float far = m_light.range * m_SpotFar;
		float near = Mathf.Max(0.01f, m_light.range * m_SpotNear);
		float tan = Mathf.Tan(m_light.spotAngle * 0.5f * Mathf.Deg2Rad);
		if (m_mesh == null || near != m_near || far != m_far || tan != m_tan) Build(near, far, tan);

		Color color = QualitySettings.activeColorSpace == ColorSpace.Linear ? m_light.color.linear : m_light.color;
		m_material.SetVector("_ShaftColor", (Vector4)color * brightness);
		m_material.SetVector("_Frustum", new Vector4(near, far, tan, m_Extinction));
		m_material.SetTexture("_Curve", m_curve);

		// Only the listed cameras see the shaft, and the one tagged MainCamera. The power play scene lists none and its
		// camera has no tag: the game shows just the pool of light on the floor there.
		Bounds bounds = new Bounds(transform.position + transform.rotation * m_corners[0], Vector3.zero);
		for (int i = 1; i < 8; i++) bounds.Encapsulate(transform.position + transform.rotation * m_corners[i]);
		m_viewers.Clear();
		if (m_Cameras != null)
			foreach (Camera c in m_Cameras)
				if (Sees(c, bounds)) m_viewers.Add(c);
		Camera tagged = Camera.main;
		if (Sees(tagged, bounds) && !m_viewers.Contains(tagged)) m_viewers.Add(tagged);
		if (m_viewers.Count == 0) return; // nobody looks: no depth render, no draw

		RenderDepth(near, far);
		foreach (Camera c in m_viewers) Draw(c);
	}

	static bool Sees(Camera camera, Bounds bounds)
	{
		if (camera == null || !camera.isActiveAndEnabled) return false;
		GeometryUtility.CalculateFrustumPlanes(camera, s_planes);
		return GeometryUtility.TestPlanesAABB(s_planes, bounds);
	}

	// what blocks the light, redrawn with every drawn frame because the occluders move
	void RenderDepth(float near, float far)
	{
		if (m_depth == null)
			m_depth = new RenderTexture(m_ShadowmapRes, m_ShadowmapRes, 24, RenderTextureFormat.Depth) { filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
		if (m_eye == null)
		{
			m_eye = new GameObject("LightShafts depth") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
			m_eye.enabled = false;
			m_eye.clearFlags = CameraClearFlags.Depth;
			m_eye.renderingPath = RenderingPath.Forward;
			m_eye.allowHDR = m_eye.allowMSAA = m_eye.useOcclusionCulling = false;
		}
		m_eye.transform.SetPositionAndRotation(transform.position, transform.rotation);
		m_eye.fieldOfView = m_light.spotAngle;
		m_eye.aspect = 1f;
		m_eye.nearClipPlane = near;
		m_eye.farClipPlane = far;
		m_eye.cullingMask = m_CullingMask;
		m_eye.targetTexture = m_depth;
		ShadowQuality shadows = QualitySettings.shadows;
		QualitySettings.shadows = ShadowQuality.Disable; // only depth is wanted
		m_eye.RenderWithShader(m_RaymarchShader, "RenderType"); // solid things only, as depth
		QualitySettings.shadows = shadows;
		m_material.SetTexture("_ShaftDepth", m_depth);
	}

	void Draw(Camera camera)
	{
		camera.depthTextureMode |= DepthTextureMode.Depth;
		Graphics.DrawMesh(m_mesh, Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one), m_material, gameObject.layer, camera);
	}

	void Build(float near, float far, float tan)
	{
		m_near = near;
		m_far = far;
		m_tan = tan;
		if (m_mesh == null) m_mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
		var v = m_corners = new Vector3[8];
		for (int i = 0; i < 8; i++)
		{
			float z = i < 4 ? near : far;
			int k = i & 3;
			v[i] = new Vector3(k == 1 || k == 2 ? z * tan : -z * tan, k >= 2 ? z * tan : -z * tan, z);
		}
		m_mesh.vertices = v;
		m_mesh.triangles = new[]
		{
			0, 3, 2, 0, 2, 1, 4, 5, 6, 4, 6, 7, 0, 1, 5, 0, 5, 4,
			1, 2, 6, 1, 6, 5, 2, 3, 7, 2, 7, 6, 3, 0, 4, 3, 4, 7
		};
		m_mesh.RecalculateBounds();
	}

	void OnDestroy()
	{
		Destroy(m_material);
		Destroy(m_mesh);
		Destroy(m_curve);
		Destroy(m_depth);
		if (m_eye != null) Destroy(m_eye.gameObject);
	}
}
