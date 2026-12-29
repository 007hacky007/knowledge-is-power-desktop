// The port's own code: PlayMaker action that combines two floats.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class FloatOperator : FrameAction
	{
		public enum Operation { Add, Subtract, Multiply, Divide, Min, Max }

		public FsmFloat float1;
		public FsmFloat float2;
		public Operation operation;
		public FsmFloat storeResult;

		protected override void Apply()
		{
			float a = float1.Value, b = float2.Value;
			switch (operation)
			{
				case Operation.Add: storeResult.Value = a + b; break;
				case Operation.Subtract: storeResult.Value = a - b; break;
				case Operation.Multiply: storeResult.Value = a * b; break;
				case Operation.Divide: storeResult.Value = a / b; break;
				case Operation.Min: storeResult.Value = Mathf.Min(a, b); break;
				case Operation.Max: storeResult.Value = Mathf.Max(a, b); break;
			}
		}
	}
}
