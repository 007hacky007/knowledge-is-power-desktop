// The port's own code: PlayMaker action that picks a random float.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class RandomFloat : FsmStateAction
	{
		public FsmFloat min;
		public FsmFloat max;
		public FsmFloat storeResult;

		public override void OnEnter()
		{
			storeResult.Value = Random.Range(min.Value, max.Value);
			Finish();
		}
	}
}
