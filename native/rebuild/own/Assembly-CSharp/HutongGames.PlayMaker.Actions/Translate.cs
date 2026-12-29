// The port's own code: PlayMaker action that moves an object by a vector.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class Translate : LateFrameAction
	{
		public FsmOwnerDefault gameObject;
		public FsmVector3 vector;
		public FsmFloat x;
		public FsmFloat y;
		public FsmFloat z;
		public Space space;
		public bool perSecond;
		public bool fixedUpdate;

		public override void OnEnter()
		{
			if (fixedUpdate) LogError("fixed update is not supported");
			base.OnEnter();
		}

		protected override void Apply()
		{
			GameObject go = Fsm.GetOwnerDefaultTarget(gameObject);
			if (go == null) return;
			Vector3 v = Override(vector.IsNone ? Vector3.zero : vector.Value, x, y, z);
			go.transform.Translate(perSecond ? v * Time.deltaTime : v, space);
		}
	}
}
