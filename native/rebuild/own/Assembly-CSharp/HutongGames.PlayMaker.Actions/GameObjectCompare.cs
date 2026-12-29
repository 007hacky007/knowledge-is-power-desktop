// The port's own code: PlayMaker action that sends an event by comparing objects.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class GameObjectCompare : FrameAction
	{
		public FsmOwnerDefault gameObjectVariable;
		public FsmGameObject compareTo;
		public FsmEvent equalEvent;
		public FsmEvent notEqualEvent;
		public FsmBool storeResult;

		protected override void Apply()
		{
			bool same = Fsm.GetOwnerDefaultTarget(gameObjectVariable) == compareTo.Value;
			storeResult.Value = same;
			Fsm.Event(same ? equalEvent : notEqualEvent);
		}
	}
}
