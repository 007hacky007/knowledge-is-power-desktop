// The port's own code: PlayMaker action that sets up a clip of a legacy Animation.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class AnimationSettings : FsmStateAction
	{
		public FsmOwnerDefault gameObject;
		public FsmString animName;
		public WrapMode wrapMode;
		public AnimationBlendMode blendMode;
		public FsmFloat speed;
		public FsmInt layer;

		public override void OnEnter()
		{
			Animation animation = Target<Animation>(gameObject);
			AnimationState clip = animation == null ? null : animation[animName.Value];
			if (clip != null)
			{
				clip.wrapMode = wrapMode;
				clip.blendMode = blendMode;
				if (!speed.IsNone) clip.speed = speed.Value;
				if (!layer.IsNone) clip.layer = layer.Value;
			}
			Finish();
		}
	}
}
