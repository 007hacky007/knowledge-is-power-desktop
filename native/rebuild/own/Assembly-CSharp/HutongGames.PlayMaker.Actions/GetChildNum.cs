// The port's own code: PlayMaker action that takes the nth child of an object.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class GetChildNum : FsmStateAction
	{
		public FsmOwnerDefault gameObject;
		public FsmInt childIndex;
		public FsmGameObject store;

		public override void OnEnter()
		{
			GameObject go = Fsm.GetOwnerDefaultTarget(gameObject);
			if (go != null && go.transform.childCount > 0)
				store.Value = go.transform.GetChild(childIndex.Value % go.transform.childCount).gameObject;
			Finish();
		}
	}
}
