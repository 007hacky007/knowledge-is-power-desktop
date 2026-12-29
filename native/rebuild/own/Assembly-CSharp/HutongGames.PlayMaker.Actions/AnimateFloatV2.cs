// The port's own code: PlayMaker action that drives a float along a curve, stretched to a duration.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class AnimateFloatV2 : FsmStateAction
	{
		public enum Calculation
		{
			None, SetValue, AddToValue, SubtractFromValue, SubtractValueFromCurve, MultiplyValue, DivideValue, DivideCurveByValue
		}

		public FsmFloat floatVariable;
		public FsmAnimationCurve animCurve;
		public Calculation calculation;
		public FsmFloat time;
		public FsmFloat speed;
		public FsmFloat delay;
		public FsmBool ignoreCurveOffset;
		public FsmEvent finishEvent;
		public bool realTime;

		private float elapsed, offset, length, duration, from;
		private bool loops, running, lastValueSet;

		public override void OnEnter()
		{
			AnimationCurve curve = animCurve == null ? null : animCurve.curve;
			running = lastValueSet = false;
			if (curve == null || curve.length == 0)
			{
				Fsm.Event(finishEvent);
				Finish();
				return;
			}
			offset = ignoreCurveOffset.Value ? curve[0].time : 0;
			length = curve[curve.length - 1].time - offset;
			duration = time.IsNone ? length : time.Value;
			loops = curve.postWrapMode == WrapMode.Loop || curve.postWrapMode == WrapMode.PingPong;
			from = floatVariable.Value;
			elapsed = delay.IsNone ? 0 : -delay.Value;
		}

		private void Sample(float at)
		{
			float scale = duration > 0 ? length / duration : 0;
			float v = animCurve.curve.Evaluate(offset + (duration > 0 ? at * scale : length));
			switch (calculation)
			{
				case Calculation.None: floatVariable.Value = from; break;
				case Calculation.SetValue: floatVariable.Value = v; break;
				case Calculation.AddToValue: floatVariable.Value = from + v; break;
				case Calculation.SubtractFromValue: floatVariable.Value = from - v; break;
				case Calculation.SubtractValueFromCurve: floatVariable.Value = v - from; break;
				case Calculation.MultiplyValue: floatVariable.Value = from * v; break;
				case Calculation.DivideValue: if (v != 0) floatVariable.Value = from / v; break;
				case Calculation.DivideCurveByValue: if (from != 0) floatVariable.Value = v / from; break;
			}
		}

		public override void OnUpdate()
		{
			// the event goes out one update after the last value, so that others have seen it
			if (lastValueSet)
			{
				Fsm.Event(finishEvent);
				Finish();
				return;
			}
			float step = (realTime ? Time.unscaledDeltaTime : Time.deltaTime) * (speed.IsNone ? 1 : speed.Value);
			// the update that uses up the delay (also an empty one) writes nothing; time runs from the next
			if (!running)
			{
				elapsed += step;
				running = elapsed >= 0;
				if (running) elapsed = 0;
				return;
			}
			elapsed += step;
			lastValueSet = !loops && elapsed >= duration;
			Sample(lastValueSet ? duration : elapsed);
		}
	}
}
