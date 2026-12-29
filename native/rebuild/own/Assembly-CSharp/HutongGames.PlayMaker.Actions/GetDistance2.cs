// The port's own code: PlayMaker action that measures the distance between two points.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class GetDistance2 : FrameAction
	{
		public FsmVector3 orVector3;
		public FsmVector3 orVector3Target;
		public FsmFloat storeResult;

		protected override void Apply() { storeResult.Value = Vector3.Distance(orVector3.Value, orVector3Target.Value); }
	}
}
