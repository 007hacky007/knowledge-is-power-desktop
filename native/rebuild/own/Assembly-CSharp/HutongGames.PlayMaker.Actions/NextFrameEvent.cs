// The port's own code: PlayMaker action that sends an event on the next update.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class NextFrameEvent : FsmStateAction
	{
		public FsmEvent sendEvent;

		public override void OnUpdate()
		{
			Fsm.Event(sendEvent);
			Finish();
		}
	}
}
