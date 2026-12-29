// The port's own code: PlayMaker action that sends the event named like an int's value.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class IntEvent : FrameAction
	{
		public FsmInt intVariable;

		protected override void Apply() { Fsm.Event(intVariable.Value.ToString()); }
	}
}
