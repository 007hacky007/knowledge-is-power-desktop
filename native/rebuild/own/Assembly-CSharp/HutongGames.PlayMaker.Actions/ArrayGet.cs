// The port's own code: PlayMaker action that reads an array element.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class ArrayGet : FrameAction
	{
		public FsmArray array;
		public FsmInt index;
		public FsmVar storeValue;
		public FsmEvent indexOutOfRange;

		protected override void Apply()
		{
			if (index.Value >= 0 && index.Value < array.Length) storeValue.SetValue(array.Get(index.Value));
			else Fsm.Event(indexOutOfRange);
		}
	}
}
