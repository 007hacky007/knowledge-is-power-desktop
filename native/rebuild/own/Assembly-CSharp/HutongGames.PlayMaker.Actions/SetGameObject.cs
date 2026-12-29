// The port's own code: PlayMaker action that sets an object variable.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class SetGameObject : FrameAction
	{
		public FsmGameObject variable;
		public FsmGameObject gameObject;

		protected override void Apply() { variable.Value = gameObject.Value; }
	}
}
