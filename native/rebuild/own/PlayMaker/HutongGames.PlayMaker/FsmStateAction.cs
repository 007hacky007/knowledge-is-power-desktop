// The port's own code: the base class of actions and their editor attributes.
using System;
using UnityEngine;

namespace HutongGames.PlayMaker
{
	public abstract class FsmStateAction
	{
		public Fsm Fsm { get; internal set; }
		public FsmState State { get; internal set; }
		public GameObject Owner { get { return Fsm.GameObject; } }
		public bool Enabled { get; internal set; }
		public bool Finished { get; private set; }
		internal bool Entered;

		public virtual void Reset() { }
		public virtual void Awake() { }
		public virtual void OnEnter() { }
		public virtual void OnUpdate() { }
		public virtual void OnLateUpdate() { }
		public virtual void OnExit() { }

		/// <summary>The component on the action's target object, or null.</summary>
		protected T Target<T>(FsmOwnerDefault target) where T : Component
		{
			GameObject go = Fsm.GetOwnerDefaultTarget(target);
			return go == null ? null : go.GetComponent<T>();
		}

		/// <summary>v with the components that are not "None" replaced.</summary>
		protected static Vector3 Override(Vector3 v, FsmFloat x, FsmFloat y, FsmFloat z)
		{
			return new Vector3(x.IsNone ? v.x : x.Value, y.IsNone ? v.y : y.Value, z.IsNone ? v.z : z.Value);
		}

		protected void LogError(string message) { Debug.LogError("FSM " + Fsm.Describe(State) + ": " + GetType().Name + ": " + message); }

		public void Finish()
		{
			Finished = true;
			if (State != null) State.ActionFinished();
		}

		internal void Begin()
		{
			Entered = true;
			Finished = false;
		}
	}

	/// <summary>An action that does its work on entry and, with "every frame" ticked, on every update.</summary>
	public abstract class FrameAction : FsmStateAction
	{
		public bool everyFrame;

		protected abstract void Apply();

		public override void OnEnter()
		{
			Apply();
			if (!everyFrame) Finish();
		}

		public override void OnUpdate() { Apply(); }
	}

	/// <summary>
	/// A FrameAction that can run in LateUpdate instead, after animation. Only the one-shot form in Update works on entry.
	/// </summary>
	public abstract class LateFrameAction : FrameAction
	{
		public bool lateUpdate;

		public override void OnEnter()
		{
			if (!everyFrame && !lateUpdate) base.OnEnter();
		}

		public override void OnUpdate()
		{
			if (!lateUpdate) Apply();
		}

		public override void OnLateUpdate()
		{
			if (!lateUpdate) return;
			Apply();
			if (!everyFrame) Finish();
		}
	}

	public sealed class RequiredFieldAttribute : Attribute { }
}
