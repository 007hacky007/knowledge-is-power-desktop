// The port's own code: PlayMaker action that counts an object's children.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class GetChildCount : FsmStateAction
	{
		public FsmOwnerDefault gameObject;
		public FsmInt storeResult;

		public override void OnEnter()
		{
			GameObject go = Fsm.GetOwnerDefaultTarget(gameObject);
			if (go != null) storeResult.Value = go.transform.childCount;
			Finish();
		}
	}
}
