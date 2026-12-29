// The port's own code: PlayMaker action that builds a vector.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class SetVector3XYZ : FrameAction
	{
		public FsmVector3 vector3Variable;
		public FsmVector3 vector3Value;
		public FsmFloat x;
		public FsmFloat y;
		public FsmFloat z;

		protected override void Apply()
		{
			vector3Variable.Value = Override(vector3Value.IsNone ? vector3Variable.Value : vector3Value.Value, x, y, z);
		}
	}
}
