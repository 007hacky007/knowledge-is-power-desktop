// The port's own code: PlayMaker action that scales an object.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class SetScale : LateFrameAction
	{
		public FsmOwnerDefault gameObject;
		public FsmVector3 vector;
		public FsmFloat x;
		public FsmFloat y;
		public FsmFloat z;

		// unlike the other transform actions, this one always works on entry too
		public override void OnEnter()
		{
			Apply();
			if (!everyFrame && !lateUpdate) Finish();
		}

		protected override void Apply()
		{
			GameObject go = Fsm.GetOwnerDefaultTarget(gameObject);
			if (go == null) return;
			go.transform.localScale = Override(vector.IsNone ? go.transform.localScale : vector.Value, x, y, z);
		}
	}
}
