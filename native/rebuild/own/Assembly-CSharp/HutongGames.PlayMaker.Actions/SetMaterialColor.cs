// The port's own code: PlayMaker action that sets a material colour.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class SetMaterialColor : FrameAction
	{
		public FsmOwnerDefault gameObject;
		public FsmInt materialIndex;
		public FsmMaterial material;
		public FsmString namedColor;
		public FsmColor color;

		protected override void Apply()
		{
			if (color.IsNone) return;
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
			target.SetColor(string.IsNullOrEmpty(namedColor.Value) ? "_Color" : namedColor.Value, color.Value);
		}
	}
}
