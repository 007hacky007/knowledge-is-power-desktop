// The port's own code: PlayMaker action that sends an event, at once or later.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class SendEvent : FsmStateAction
	{
		public FsmEventTarget eventTarget;
		public FsmEvent sendEvent;
		public FsmFloat delay;
		public bool everyFrame;
		private DelayedEvent delayed;

		public override void OnEnter()
		{
			delayed = null;
			if (delay.Value < 0.001f)
			{
				Fsm.Event(eventTarget, sendEvent);
				if (!everyFrame) Finish();
			}
			else delayed = Fsm.DelayedEvent(eventTarget, sendEvent, delay.Value);
		}

		public override void OnUpdate()
		{
			if (delayed == null) Fsm.Event(eventTarget, sendEvent);
			else if (delayed.Sent) Finish();
		}
	}
}
