// The port's own code: PlayMaker action that sets a material float.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class SetMaterialFloat : FrameAction
	{
		public FsmOwnerDefault gameObject;
		public FsmInt materialIndex;
		public FsmMaterial material;
		public FsmString namedFloat;
		public FsmFloat floatValue;

		protected override void Apply()
		{
			Material target = material.Value;
			if (target == null)
			{
				// no material given: this renderer's own copy
				Renderer renderer = Target<Renderer>(gameObject);
				if (renderer == null) return;
				Material[] materials = renderer.materials;
				if (materialIndex.Value < 0 || materialIndex.Value >= materials.Length) return;
				target = materials[materialIndex.Value];
			}
			target.SetFloat(namedFloat.Value, floatValue.Value);
		}
	}
}
