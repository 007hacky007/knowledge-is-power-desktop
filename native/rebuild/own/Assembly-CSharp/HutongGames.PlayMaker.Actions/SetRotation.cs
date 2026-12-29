// The port's own code: PlayMaker action that turns an object.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class SetRotation : LateFrameAction
	{
		public FsmOwnerDefault gameObject;
		public FsmQuaternion quaternion;
		public FsmVector3 vector;
		public FsmFloat xAngle;
		public FsmFloat yAngle;
		public FsmFloat zAngle;
		public Space space;

		protected override void Apply()
		{
			GameObject go = Fsm.GetOwnerDefaultTarget(gameObject);
			if (go == null) return;
			Transform t = go.transform;
			Vector3 e = !quaternion.IsNone ? quaternion.Value.eulerAngles : !vector.IsNone ? vector.Value
				: space == Space.World ? t.eulerAngles : t.localEulerAngles;
			e = Override(e, xAngle, yAngle, zAngle);
			if (space == Space.World) t.eulerAngles = e;
			else t.localEulerAngles = e;
		}
	}
}
