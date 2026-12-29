// The port's own code: PlayMaker action that adds to an int.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class IntAdd : FrameAction
	{
		public FsmInt intVariable;
		public FsmInt add;

		protected override void Apply() { intVariable.Value += add.Value; }
	}
}
