// The port's own code: PlayMaker action that activates or deactivates an object.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class ActivateGameObject : FrameAction
	{
		public FsmOwnerDefault gameObject;
		public FsmBool activate;
		public FsmBool recursive;
		public bool resetOnExit;
		private GameObject activated;

		protected override void Apply()
		{
			activated = Fsm.GetOwnerDefaultTarget(gameObject);
			if (activated != null) Set(activated, activate.Value);
		}

		public override void OnExit()
		{
			if (resetOnExit && activated != null) Set(activated, !activate.Value);
		}

		private void Set(GameObject go, bool state)
		{
			if (recursive.Value)
				foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.SetActive(state);
			else go.SetActive(state);
		}
	}
}
