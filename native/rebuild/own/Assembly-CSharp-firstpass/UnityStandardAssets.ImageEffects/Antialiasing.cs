// Port's own edge smoothing for the ident camera; the shader is own-shaders/Hidden_FXAA III (Console).shader.
using UnityEngine;

namespace UnityStandardAssets.ImageEffects
{
	[RequireComponent(typeof(Camera))]
	public class Antialiasing : MonoBehaviour
	{
		public Shader shaderFXAAIII;

		Material m_material;

		void OnRenderImage(RenderTexture source, RenderTexture destination)
		{
			if (m_material == null && shaderFXAAIII != null && shaderFXAAIII.isSupported)
				m_material = new Material(shaderFXAAIII) { hideFlags = HideFlags.HideAndDontSave };
			if (m_material != null) Graphics.Blit(source, destination, m_material);
			else Graphics.Blit(source, destination);
		}

		void OnDestroy()
		{
			Destroy(m_material);
		}
	}
}
