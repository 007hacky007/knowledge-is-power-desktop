// Port's own tilt shift effect, driving native/rebuild/own-shaders/Hidden_Dof_TiltShiftHdrLensBlur.shader.
using UnityEngine;

namespace UnityStandardAssets.ImageEffects
{
	[RequireComponent(typeof(Camera))]
	public class TiltShift : MonoBehaviour
	{
		public int mode;    // 0 horizontal band, 1 iris
		public int quality; // 0 to 2
		public float blurArea, maxBlurSize;
		public int downsample;
		public Shader tiltShiftShader;

		Material m_material;

		void OnRenderImage(RenderTexture source, RenderTexture destination)
		{
			if (m_material == null && tiltShiftShader != null && tiltShiftShader.isSupported)
				m_material = new Material(tiltShiftShader) { hideFlags = HideFlags.HideAndDontSave };
			if (m_material == null)
			{
				Graphics.Blit(source, destination);
				return;
			}
			m_material.SetFloat("_BlurSize", Mathf.Max(0f, maxBlurSize));
			m_material.SetFloat("_BlurArea", blurArea);
			m_material.SetFloat("_IrisMode", mode);
			int pass = Mathf.Clamp(quality, 0, 2) * 2 + Mathf.Clamp(mode, 0, 1);
			if (downsample <= 0)
			{
				Graphics.Blit(source, destination, m_material, pass);
				return;
			}
			var small = RenderTexture.GetTemporary(source.width >> downsample, source.height >> downsample, 0, source.format);
			Graphics.Blit(source, small, m_material, pass);
			m_material.SetTexture("_Blurred", small);
			Graphics.Blit(source, destination, m_material, 6);
			RenderTexture.ReleaseTemporary(small);
		}

		void OnDestroy()
		{
			Destroy(m_material);
		}
	}
}
