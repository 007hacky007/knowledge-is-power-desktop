// The port's own code: PlayMaker action that sends an event by a bool.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class BoolTest : FrameAction
	{
		public FsmBool boolVariable;
		public FsmEvent isTrue;
		public FsmEvent isFalse;

		protected override void Apply() { Fsm.Event(boolVariable.Value ? isTrue : isFalse); }
	}
}
