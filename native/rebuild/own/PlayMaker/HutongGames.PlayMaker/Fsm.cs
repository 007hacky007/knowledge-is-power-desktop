// The port's own code: a small runtime for the state machines serialized in the game's PlayMakerFSM components.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace HutongGames.PlayMaker
{
	[Serializable]
	public class Fsm
	{
		private const int LoopLimit = 1000;

		[SerializeField] private int dataVersion;
		[SerializeField] private string name;
		[SerializeField] private string startState;
		[SerializeField] private FsmState[] states = new FsmState[0];
		[SerializeField] private FsmTransition[] globalTransitions = new FsmTransition[0];
		[SerializeField] private FsmVariables variables = new FsmVariables();
		[SerializeField] private int maxLoopCount;
		[SerializeField] private bool RestartOnEnable = true;

		[NonSerialized] private MonoBehaviour owner;
		[NonSerialized] private bool loaded, started, stopping;
		[NonSerialized] private int busy; // actions of this machine are on the stack: transitions wait
		[NonSerialized] private FsmState active, next;
		[NonSerialized] private List<DelayedEvent> delayed;

		public MonoBehaviour Owner { get { return owner; } set { owner = value; } }
		public GameObject GameObject { get { return owner == null ? null : owner.gameObject; } }
		public string Name { get { return name; } }
		public FsmVariables Variables { get { return variables; } }
		public string ActiveStateName { get { return active == null ? "" : active.Name; } }
		public bool Started { get { return started; } }
		internal bool RestartsOnEnable { get { return RestartOnEnable; } }
		internal int DataVersion { get { return dataVersion; } }

		private bool Active
		{
			get { return !stopping && owner != null && owner.enabled && owner.gameObject.activeInHierarchy; }
		}

		internal string Describe(FsmState state)
		{
			return "'" + name + "' on " + (owner == null ? "?" : owner.gameObject.name) + ", state '" + (state == null ? "" : state.Name) + "'";
		}

		internal bool Leaving(FsmState state) { return !started || active != state || next != null; }

		public void Load(MonoBehaviour component)
		{
			if (owner == null) owner = component;
			if (loaded) return;
			loaded = true;
			delayed = new List<DelayedEvent>();
			foreach (FsmState state in states) state.Load(this);
		}

		/// <summary>A variable reference in an action parameter: the machine's own variable, else the global one.</summary>
		internal NamedVariable Bind(NamedVariable reference, Type type)
		{
			NamedVariable found = variables.Find(reference.Name, type) ?? PlayMakerGlobals.Instance.Variables.Find(reference.Name, type);
			if (found != null) return found;
			Debug.LogError("FSM " + Describe(null) + ": no variable '" + reference.Name + "' of type " + type.Name);
			return reference;
		}

		public FsmState GetState(string stateName)
		{
			foreach (FsmState state in states)
				if (state.Name == stateName) return state;
			return null;
		}

		public GameObject GetOwnerDefaultTarget(FsmOwnerDefault target)
		{
			if (target == null) return null;
			if (target.OwnerOption == OwnerDefaultOption.UseOwner) return GameObject;
			return target.GameObject == null ? null : target.GameObject.Value;
		}

		public void Start()
		{
			if (started || stopping) return;
			started = true;
			next = GetState(startState);
			if (busy == 0) Switch();
		}

		public void Stop()
		{
			FsmState last = active;
			stopping = true;
			active = next = null;
			started = false;
			if (delayed != null) delayed.Clear();
			if (last != null) last.Exit();
			stopping = false;
		}

		public void Update()
		{
			if (!started) return;
			// only those waiting now: one asked for while another fires starts counting on the next frame
			if (delayed.Count > 0)
				foreach (DelayedEvent d in delayed.ToArray())
				{
					if (!delayed.Contains(d) || (d.Time -= Time.deltaTime) >= 0) continue;
					delayed.Remove(d);
					d.Sent = true;
					Event(d.Target, d.Event);
				}
			Run(false);
		}

		public void LateUpdate()
		{
			if (started) Run(true);
		}

		private void Run(bool late)
		{
			if (active == null) return;
			busy++;
			if (late) active.LateUpdate();
			else active.Update();
			if (--busy == 0) Switch();
		}

		/// <summary>Makes the pending transitions: leave the state, enter the next, until one stays.</summary>
		private void Switch()
		{
			busy++;
			for (int n = 0; next != null; n++)
			{
				if (n >= (maxLoopCount > 0 ? maxLoopCount : LoopLimit))
				{
					Debug.LogError("FSM " + Describe(next) + ": endless loop of transitions, stopped");
					next = null;
					break;
				}
				FsmState target = next;
				if (active != null)
				{
					active.Exit();
					delayed.Clear();
				}
				if (!started) break; // an exit action switched the object off
				active = target;
				next = null;
				target.Enter();
			}
			busy--;
		}

		public void Event(string eventName) { Event(FsmEvent.GetFsmEvent(eventName)); }

		/// <summary>An event for this machine. Global transitions come first, then the active state's.</summary>
		public void Event(FsmEvent fsmEvent)
		{
			if (fsmEvent == null || string.IsNullOrEmpty(fsmEvent.Name) || !Active) return;
			Load(owner);
			if (!started) Start();
			if (next != null) return; // already on its way out
			FsmTransition transition = null;
			foreach (FsmTransition t in globalTransitions)
				if (t.EventName == fsmEvent.Name) { transition = t; break; }
			if (transition == null && active != null) transition = active.Transition(fsmEvent.Name);
			if (transition == null) return;
			next = GetState(transition.ToState);
			if (busy == 0) Switch();
		}

		public void Event(FsmEventTarget target, string eventName) { Event(target, FsmEvent.GetFsmEvent(eventName)); }

		public void Event(FsmEventTarget target, FsmEvent fsmEvent)
		{
			if (fsmEvent == null) return;
			if (target == null)
			{
				Event(fsmEvent);
				return;
			}
			switch (target.target)
			{
				case FsmEventTarget.EventTarget.Self:
					Event(fsmEvent);
					break;
				case FsmEventTarget.EventTarget.GameObject:
				case FsmEventTarget.EventTarget.GameObjectFSM:
					GameObject go = GetOwnerDefaultTarget(target.gameObject);
					if (go == null) break;
					bool children = target.sendToChildren != null && target.sendToChildren.Value;
					bool named = target.target == FsmEventTarget.EventTarget.GameObjectFSM;
					foreach (PlayMakerFSM f in children ? go.GetComponentsInChildren<PlayMakerFSM>() : go.GetComponents<PlayMakerFSM>())
						if (!named || f.FsmName == target.fsmName.Value) f.Fsm.Event(fsmEvent);
					break;
				case FsmEventTarget.EventTarget.FSMComponent:
					if (target.fsmComponent != null) target.fsmComponent.Fsm.Event(fsmEvent);
					break;
				case FsmEventTarget.EventTarget.BroadcastAll:
					bool others = target.excludeSelf != null && target.excludeSelf.Value;
					foreach (PlayMakerFSM f in PlayMakerFSM.FsmList.ToArray())
						if (f != null && !(others && f.Fsm == this)) f.Fsm.Event(fsmEvent);
					break;
				default:
					Debug.LogError("FSM " + Describe(active) + ": unsupported event target " + target.target);
					break;
			}
		}

		/// <summary>Sends an event later, unless the machine changes state first.</summary>
		public DelayedEvent DelayedEvent(FsmEventTarget target, FsmEvent fsmEvent, float seconds)
		{
			var d = new DelayedEvent { Target = target, Event = fsmEvent, Time = seconds };
			delayed.Add(d);
			return d;
		}
	}
}
