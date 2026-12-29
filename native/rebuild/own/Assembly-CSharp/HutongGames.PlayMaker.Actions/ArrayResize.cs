// The port's own code: PlayMaker action that changes the length of an array.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class ArrayResize : FsmStateAction
	{
		public FsmArray array;
		public FsmInt newSize;
		public FsmEvent sizeOutOfRangeEvent;

		public override void OnEnter()
		{
			if (newSize.Value >= 0) array.Resize(newSize.Value);
			else Fsm.Event(sizeOutOfRangeEvent);
			Finish();
		}
	}
}
