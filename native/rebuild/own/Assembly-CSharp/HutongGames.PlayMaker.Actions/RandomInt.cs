// The port's own code: PlayMaker action that picks a random int.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class RandomInt : FsmStateAction
	{
		public FsmInt min;
		public FsmInt max;
		public FsmInt storeResult;
		public bool inclusiveMax;

		public override void OnEnter()
		{
			storeResult.Value = Random.Range(min.Value, inclusiveMax ? max.Value + 1 : max.Value);
			Finish();
		}
	}
}
