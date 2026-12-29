// The port's own code: PlayMaker action that sets a light's intensity.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class SetLightIntensity : FrameAction
	{
		public FsmOwnerDefault gameObject;
		public FsmFloat lightIntensity;

		protected override void Apply()
		{
			Light light = Target<Light>(gameObject);
			if (light != null) light.intensity = lightIntensity.Value;
		}
	}
}
