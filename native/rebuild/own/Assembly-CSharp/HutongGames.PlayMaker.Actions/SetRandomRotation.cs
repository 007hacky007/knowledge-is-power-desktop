// The port's own code: PlayMaker action that turns an object to a random angle on the chosen axes.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class SetRandomRotation : FsmStateAction
	{
		public FsmOwnerDefault gameObject;
		public FsmBool x;
		public FsmBool y;
		public FsmBool z;

		public override void OnEnter()
		{
			GameObject go = Fsm.GetOwnerDefaultTarget(gameObject);
			if (go != null)
			{
				Vector3 e = go.transform.localEulerAngles;
				if (x.Value) e.x = Random.Range(0, 360);
				if (y.Value) e.y = Random.Range(0, 360);
				if (z.Value) e.z = Random.Range(0, 360);
				go.transform.localEulerAngles = e;
			}
			Finish();
		}
	}
}
