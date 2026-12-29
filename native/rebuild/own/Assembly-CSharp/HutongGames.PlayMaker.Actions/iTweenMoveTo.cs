// The port's own code: PlayMaker action that glides an object to a target at constant speed, turned towards another.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class iTweenMoveTo : FsmStateAction
	{
		// iTween's numbering; only what the game uses is supported
		private const int Linear = 21, NoLoop = 0, AxisY = 2;

		public FsmOwnerDefault gameObject;
		public FsmString id;
		public FsmGameObject transformPosition;
		public FsmVector3 vectorPosition;
		public FsmFloat time;
		public FsmFloat delay;
		public FsmFloat speed;
		public Space space;
		public int easeType;
		public int loopType;
		public FsmBool orientToPath;
		public FsmGameObject lookAtObject;
		public FsmVector3 lookAtVector;
		public FsmFloat lookTime;
		public int axis;
		public FsmBool moveToPath;
		public FsmFloat lookAhead;
		public FsmGameObject[] transforms;
		public FsmVector3[] vectors;
		public FsmBool reverse;
		public FsmEvent startEvent;
		public FsmEvent finishEvent;
		public FsmBool realTime;
		public FsmBool stopOnExit;
		public FsmBool loopDontFinish;

		private Transform moved;
		private Vector3 from, to, lookPoint;
		private float elapsed, duration;
		private bool looks, started, arrived;

		// where to go and what to face are read once, on entry
		public override void OnEnter()
		{
			moved = null;
			GameObject go = Fsm.GetOwnerDefaultTarget(gameObject);
			if (go == null)
			{
				Finish();
				return;
			}
			if (easeType != Linear || loopType != NoLoop || (transforms != null && transforms.Length > 0)
				|| (vectors != null && vectors.Length > 0))
				LogError("only a straight linear move without loops is supported");
			moved = go.transform;
			started = arrived = false;
			elapsed = delay.IsNone ? 0 : -delay.Value;
			from = space == Space.World ? moved.position : moved.localPosition;
			Vector3 offset = vectorPosition.IsNone ? Vector3.zero : vectorPosition.Value;
			GameObject target = transformPosition.Value;
			to = target == null ? (vectorPosition.IsNone ? from : offset)
				: (space == Space.World ? target.transform.position : target.transform.localPosition) + offset;
			if (!speed.IsNone && speed.Value > 0) duration = Vector3.Distance(from, to) / speed.Value;
			else duration = time.IsNone ? 1 : time.Value;
			GameObject looked = lookAtObject.Value;
			looks = looked != null || !lookAtVector.IsNone;
			if (looks) lookPoint = looked != null ? looked.transform.position : lookAtVector.Value;
		}

		public override void OnUpdate()
		{
			elapsed += realTime.Value ? Time.unscaledDeltaTime : Time.deltaTime;
			if (elapsed < 0 || moved == null || arrived) return;
			if (!started)
			{
				started = true;
				Fsm.Event(startEvent);
			}
			float t = duration > 0 ? Mathf.Clamp01(elapsed / duration) : 1;
			Vector3 p = Vector3.Lerp(from, to, t);
			if (space == Space.World) moved.position = p;
			else moved.localPosition = p;
			arrived = t >= 1;
		}

		// turned after animation, so that an animator cannot undo it
		public override void OnLateUpdate()
		{
			if (!started || moved == null) return;
			if (looks)
			{
				Vector3 before = moved.eulerAngles;
				moved.LookAt(lookPoint);
				if (axis == AxisY) moved.eulerAngles = new Vector3(before.x, moved.eulerAngles.y, before.z);
			}
			if (!arrived) return;
			Fsm.Event(finishEvent);
			Finish();
		}
	}
}
