// The port's own code: PlayMaker action that waits, then sends an event.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class Wait : FsmStateAction
	{
		public FsmFloat time;
		public FsmEvent finishEvent;
		public bool realTime;
		private float elapsed;

		public override void OnEnter()
		{
			elapsed = 0;
			if (time.Value <= 0) Done();
		}

		public override void OnUpdate()
		{
			elapsed += realTime ? Time.unscaledDeltaTime : Time.deltaTime;
			if (elapsed >= time.Value) Done();
		}

		private void Done()
		{
			Fsm.Event(finishEvent);
			Finish();
		}
	}
}
