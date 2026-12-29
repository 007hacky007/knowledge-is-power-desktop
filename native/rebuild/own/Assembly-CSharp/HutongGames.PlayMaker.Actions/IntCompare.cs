// The port's own code: PlayMaker action that sends an event by comparing ints.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class IntCompare : FrameAction
	{
		public FsmInt integer1;
		public FsmInt integer2;
		public FsmEvent equal;
		public FsmEvent lessThan;
		public FsmEvent greaterThan;

		protected override void Apply()
		{
			int a = integer1.Value, b = integer2.Value;
			Fsm.Event(a == b ? equal : a < b ? lessThan : greaterThan);
		}
	}
}
