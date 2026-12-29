// The port's own code: PlayMaker action that sets a particle system's emission rate.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class ParticleSystemEmissionSetRate : FrameAction
	{
		public FsmOwnerDefault gameObject;
		public FsmFloat emissionRate;

		protected override void Apply()
		{
			ParticleSystem particles = Target<ParticleSystem>(gameObject);
			if (particles == null) return;
			ParticleSystem.EmissionModule emission = particles.emission;
			emission.rateOverTime = emissionRate.Value;
		}
	}
}
