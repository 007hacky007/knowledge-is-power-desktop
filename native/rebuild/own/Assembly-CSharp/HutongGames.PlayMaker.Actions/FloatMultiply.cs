// The port's own code: PlayMaker action that multiplies a float.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class FloatMultiply : FrameAction
	{
		public FsmFloat floatVariable;
		public FsmFloat multiplyBy;

		protected override void Apply() { floatVariable.Value *= multiplyBy.Value; }
	}
}
