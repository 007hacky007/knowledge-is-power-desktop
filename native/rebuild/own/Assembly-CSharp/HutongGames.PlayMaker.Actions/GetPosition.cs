// The port's own code: PlayMaker action that reads an object's position.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class GetPosition : FrameAction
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
			Vector3 p = space == Space.World ? go.transform.position : go.transform.localPosition;
			vector.Value = p;
			x.Value = p.x;
			y.Value = p.y;
			z.Value = p.z;
		}
	}
}
