// The port's own code: PlayMaker action that calls a method of a component by name.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class InvokeMethod : FsmStateAction
	{
		public FsmOwnerDefault gameObject;
		public FsmString behaviour;
		public FsmString methodName;
		public FsmFloat delay;
		public FsmBool repeating;
		public FsmFloat repeatDelay;
		public FsmBool cancelOnExit;
		private MonoBehaviour component;

		public override void OnEnter()
		{
			component = null;
			GameObject go = Fsm.GetOwnerDefaultTarget(gameObject);
			if (go != null)
				foreach (MonoBehaviour m in go.GetComponents<MonoBehaviour>())
					if (m != null && (m.GetType().FullName == behaviour.Value || m.GetType().Name == behaviour.Value)) component = m;
			if (component == null) LogError("no behaviour " + behaviour.Value);
			else if (repeating.Value) component.InvokeRepeating(methodName.Value, delay.Value, repeatDelay.Value);
			else component.Invoke(methodName.Value, delay.Value);
			Finish();
		}

		public override void OnExit()
		{
			if (cancelOnExit.Value && component != null) component.CancelInvoke(methodName.Value);
		}
	}
}
