// The port's own code: PlayMaker action that drives a float along a curve.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class AnimateFloat : FsmStateAction
	{
		public FsmAnimationCurve animCurve;
		public FsmFloat floatVariable;
		public FsmEvent finishEvent;
		public bool realTime;
		private float time, length;
		private bool loops;

		public override void OnEnter()
		{
			AnimationCurve curve = animCurve == null ? null : animCurve.curve;
			if (curve == null || curve.length == 0)
			{
				Finish();
				return;
			}
			time = 0;
			length = curve[curve.length - 1].time;
			loops = curve.postWrapMode == WrapMode.Loop || curve.postWrapMode == WrapMode.PingPong;
			floatVariable.Value = curve.Evaluate(0);
		}

		public override void OnUpdate()
		{
			time += realTime ? Time.unscaledDeltaTime : Time.deltaTime;
			bool done = !loops && time >= length;
			floatVariable.Value = animCurve.curve.Evaluate(done ? length : time);
			if (!done) return;
			Fsm.Event(finishEvent);
			Finish();
		}
	}
}
