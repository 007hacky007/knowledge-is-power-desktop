// The port's own code: PlayMaker action that stores a component of an object.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class GetComponent : FrameAction
	{
		public FsmOwnerDefault gameObject;
		public FsmObject storeComponent;

		protected override void Apply()
		{
			GameObject go = Fsm.GetOwnerDefaultTarget(gameObject);
			if (go == null) return;
			// by name: the serialized type name has no assembly
			foreach (Component c in go.GetComponents<Component>())
				for (System.Type t = c == null ? null : c.GetType(); t != null; t = t.BaseType)
					if (t.FullName == storeComponent.TypeName)
					{
						storeComponent.Value = c;
						return;
					}
			storeComponent.Value = null;
		}
	}
}
