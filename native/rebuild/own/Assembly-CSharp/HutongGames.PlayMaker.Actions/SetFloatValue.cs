// The port's own code: PlayMaker action that sets a float.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class SetFloatValue : FrameAction
	{
		public FsmFloat floatVariable;
		public FsmFloat floatValue;

		protected override void Apply() { floatVariable.Value = floatValue.Value; }
	}
}
