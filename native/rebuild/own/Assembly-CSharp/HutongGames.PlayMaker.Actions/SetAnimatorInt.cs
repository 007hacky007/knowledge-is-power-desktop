// The port's own code: PlayMaker action that sets an Animator int parameter.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class SetAnimatorInt : FrameAction
	{
		public FsmOwnerDefault gameObject;
		public FsmString parameter;
		public FsmInt Value;

		protected override void Apply()
		{
			Animator animator = Target<Animator>(gameObject);
			if (animator != null) animator.SetInteger(parameter.Value, Value.Value);
		}
	}
}
