// The port's own code: PlayMaker action that splits a vector.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class GetVector3XYZ : FrameAction
	{
		public FsmVector3 vector3Variable;
		public FsmFloat storeX;
		public FsmFloat storeY;
		public FsmFloat storeZ;

		protected override void Apply()
		{
			Vector3 v = vector3Variable.Value;
			storeX.Value = v.x;
			storeY.Value = v.y;
			storeZ.Value = v.z;
		}
	}
}
