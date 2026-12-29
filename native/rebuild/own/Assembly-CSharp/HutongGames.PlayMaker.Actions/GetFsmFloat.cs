// The port's own code: PlayMaker action that reads a float of another state machine.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class GetFsmFloat : FrameAction
	{
		public FsmOwnerDefault gameObject;
		public FsmString fsmName;
		public FsmString variableName;
		public FsmFloat storeValue;

		protected override void Apply()
		{
			GameObject go = Fsm.GetOwnerDefaultTarget(gameObject);
			if (go == null) return;
			foreach (PlayMakerFSM f in go.GetComponents<PlayMakerFSM>())
				if (string.IsNullOrEmpty(fsmName.Value) || f.FsmName == fsmName.Value)
				{
					FsmFloat v = f.FsmVariables.FindFsmFloat(variableName.Value);
					if (v != null) storeValue.Value = v.Value;
					return;
				}
		}
	}
}
