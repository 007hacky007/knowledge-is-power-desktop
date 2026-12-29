// The port's own code: PlayMaker action that sends an event by comparing floats.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class FloatCompare : FrameAction
	{
		public FsmFloat float1;
		public FsmFloat float2;
		public FsmFloat tolerance;
		public FsmEvent equal;
		public FsmEvent lessThan;
		public FsmEvent greaterThan;

		protected override void Apply()
		{
			float a = float1.Value, b = float2.Value;
			Fsm.Event(Mathf.Abs(a - b) <= tolerance.Value ? equal : a < b ? lessThan : greaterThan);
		}
	}
}
