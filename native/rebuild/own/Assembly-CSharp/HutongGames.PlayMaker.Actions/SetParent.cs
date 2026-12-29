// The port's own code: PlayMaker action that moves an object under another.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class SetParent : FsmStateAction
	{
		public FsmOwnerDefault gameObject;
		public FsmGameObject parent;
		public FsmBool resetLocalPosition;
		public FsmBool resetLocalRotation;

		public override void OnEnter()
		{
			GameObject go = Fsm.GetOwnerDefaultTarget(gameObject);
			if (go != null)
			{
				go.transform.parent = parent.Value == null ? null : parent.Value.transform;
				if (resetLocalPosition.Value) go.transform.localPosition = Vector3.zero;
				if (resetLocalRotation.Value) go.transform.localRotation = Quaternion.identity;
			}
			Finish();
		}
	}
}
