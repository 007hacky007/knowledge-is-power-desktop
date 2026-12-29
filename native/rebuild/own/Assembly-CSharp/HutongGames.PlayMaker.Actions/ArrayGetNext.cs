// The port's own code: PlayMaker action that walks an array, one element per visit.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class ArrayGetNext : FsmStateAction
	{
		public FsmArray array;
		public FsmInt startIndex;
		public FsmInt endIndex;
		public FsmEvent loopEvent;
		public FsmEvent finishedEvent;
		public FsmVar result;
		public FsmInt currentIndex;
		private int next;

		public override void OnEnter()
		{
			if (next == 0) next = Mathf.Max(0, startIndex.Value);
			if (next >= array.Length || (endIndex.Value > 0 && next >= endIndex.Value))
			{
				next = 0;
				currentIndex.Value = 0;
				Fsm.Event(finishedEvent);
			}
			else
			{
				result.SetValue(array.Get(next));
				currentIndex.Value = ++next; // the game's machines expect the index after the item
				Fsm.Event(loopEvent);
			}
			Finish();
		}
	}
}
