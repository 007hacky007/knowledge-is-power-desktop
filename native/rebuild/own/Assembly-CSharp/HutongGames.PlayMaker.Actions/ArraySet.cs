// The port's own code: PlayMaker action that writes an array element.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class ArraySet : FrameAction
	{
		public FsmArray array;
		public FsmInt index;
		public FsmVar value;
		public FsmEvent indexOutOfRange;

		protected override void Apply()
		{
			if (index.Value >= 0 && index.Value < array.Length) array.Set(index.Value, value.GetValue());
			else Fsm.Event(indexOutOfRange);
		}
	}
}
