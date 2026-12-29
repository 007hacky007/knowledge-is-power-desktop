// The port's own code: PlayMaker action that adds to a float.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class FloatAdd : FrameAction
	{
		public FsmFloat floatVariable;
		public FsmFloat add;
		public bool perSecond;

		protected override void Apply() { floatVariable.Value += add.Value * (perSecond ? Time.deltaTime : 1); }
	}
}
