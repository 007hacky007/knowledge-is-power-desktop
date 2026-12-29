// The port's own code: PlayMaker action that sets a bool.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class SetBoolValue : FrameAction
	{
		public FsmBool boolVariable;
		public FsmBool boolValue;

		protected override void Apply() { boolVariable.Value = boolValue.Value; }
	}
}
