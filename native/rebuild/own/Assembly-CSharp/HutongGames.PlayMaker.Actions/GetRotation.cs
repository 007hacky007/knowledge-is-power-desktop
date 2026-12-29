// The port's own code: PlayMaker action that reads an object's rotation.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class GetRotation : FrameAction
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
			Quaternion q = space == Space.World ? go.transform.rotation : go.transform.localRotation;
			Vector3 e = q.eulerAngles;
			quaternion.Value = q;
			vector.Value = e;
			xAngle.Value = e.x;
			yAngle.Value = e.y;
			zAngle.Value = e.z;
		}
	}
}
