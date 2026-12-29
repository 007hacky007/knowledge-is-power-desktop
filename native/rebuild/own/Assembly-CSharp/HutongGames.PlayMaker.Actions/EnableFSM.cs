// The port's own code: PlayMaker action that enables or disables another state machine.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class EnableFSM : FsmStateAction
	{
		public FsmOwnerDefault gameObject;
		public FsmString fsmName;
		public FsmBool enable;
		public FsmBool resetOnExit;
		private PlayMakerFSM target;

		public override void OnEnter()
		{
			target = null;
			GameObject go = Fsm.GetOwnerDefaultTarget(gameObject);
			if (go != null)
				foreach (PlayMakerFSM f in go.GetComponents<PlayMakerFSM>())
					if (string.IsNullOrEmpty(fsmName.Value) || f.FsmName == fsmName.Value)
					{
						target = f;
						break;
					}
			if (target != null) target.enabled = enable.Value;
			else LogError("no state machine '" + fsmName.Value + "'");
			Finish();
		}

		public override void OnExit()
		{
			if (resetOnExit.Value && target != null) target.enabled = !enable.Value;
		}
	}
}
