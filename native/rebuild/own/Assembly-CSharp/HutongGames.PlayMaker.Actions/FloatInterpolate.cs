// The port's own code: PlayMaker action that moves a float from one value to another over time.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class FloatInterpolate : FsmStateAction
	{
		public enum Mode { Linear, EaseInOut }

		public Mode mode;
		public FsmFloat fromFloat;
		public FsmFloat toFloat;
		public FsmFloat time;
		public FsmFloat storeResult;
		public FsmEvent finishEvent;
		public bool realTime;
		private float elapsed;

		public override void OnEnter()
		{
			elapsed = 0;
			storeResult.Value = fromFloat.Value;
		}

		public override void OnUpdate()
		{
			elapsed += realTime ? Time.unscaledDeltaTime : Time.deltaTime;
			float t = time.Value > 0 ? Mathf.Clamp01(elapsed / time.Value) : 1;
			storeResult.Value = mode == Mode.Linear ? Mathf.Lerp(fromFloat.Value, toFloat.Value, t)
				: Mathf.SmoothStep(fromFloat.Value, toFloat.Value, t);
			if (t < 1) return;
			Fsm.Event(finishEvent);
			Finish();
		}
	}
}
