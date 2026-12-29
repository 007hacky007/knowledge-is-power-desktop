// The port's own code: PlayMaker action that scrolls a material's main texture sideways.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class SetMaterialTextureOffset : FrameAction
	{
		public FsmMaterial m_Material;
		public FsmFloat m_SetVal;

		protected override void Apply()
		{
			Material material = m_Material.Value;
			if (material == null) return;
			material.mainTextureOffset = new Vector2(m_SetVal.Value, material.mainTextureOffset.y);
		}
	}
}
