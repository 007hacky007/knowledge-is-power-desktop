// The port's own code: PlayMaker action that places an object.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class SetPosition : LateFrameAction
	{
		public FsmOwnerDefault gameObject;
		public FsmVector3 vector;
		public FsmFloat x;
		public FsmFloat y;
		public FsmFloat z;
		public Space space;

		protected override void Apply()
		{
			GameObject go = Fsm.GetOwnerDefaultTarget(gameObject);
			if (go == null) return;
			Transform t = go.transform;
			Vector3 p = !vector.IsNone ? vector.Value : space == Space.World ? t.position : t.localPosition;
			p = Override(p, x, y, z);
			if (space == Space.World) t.position = p;
			else t.localPosition = p;
		}
	}
}
