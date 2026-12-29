// The port's own code: PlayMaker action that moves a legacy Animation clip to a time.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class SetAnimationTime : FrameAction
	{
		public FsmOwnerDefault gameObject;
		public FsmString animName;
		public FsmFloat time;
		public bool normalized;

		protected override void Apply()
		{
			Animation animation = Target<Animation>(gameObject);
			AnimationState clip = animation == null ? null : animation[animName.Value];
			if (clip == null) return;
			animation.Play(animName.Value); // a clip that does not play is not sampled
			if (normalized) clip.normalizedTime = time.Value;
			else clip.time = time.Value;
			if (everyFrame) clip.speed = 0; // held at that time
		}
	}
}
