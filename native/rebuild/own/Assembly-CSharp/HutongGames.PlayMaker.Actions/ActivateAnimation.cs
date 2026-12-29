// The port's own code: PlayMaker action that switches an Animation component on or off.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class ActivateAnimation : FsmStateAction
	{
		public Animation animationComponent;
		public FsmBool toggle;

		public override void OnEnter()
		{
			if (animationComponent != null) animationComponent.enabled = toggle.Value;
			Finish();
		}
	}
}
