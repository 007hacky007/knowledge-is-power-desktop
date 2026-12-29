// The port's own code: one state of a PlayMaker state machine and the running of its actions.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace HutongGames.PlayMaker
{
	[Serializable]
	public class FsmState
	{
		[SerializeField] private string name;
		[SerializeField] private FsmTransition[] transitions;
		[SerializeField] private ActionData actionData;

		[NonSerialized] private Fsm fsm;
		[NonSerialized] private FsmStateAction[] actions;
		[NonSerialized] private List<FsmStateAction> running;
		[NonSerialized] private bool looping, finishedSent;

		public string Name { get { return name; } }
		public FsmStateAction[] Actions { get { return actions; } }

		internal FsmTransition Transition(string eventName)
		{
			if (transitions != null)
				foreach (FsmTransition t in transitions)
					if (t.EventName == eventName) return t;
			return null;
		}

		internal void Load(Fsm owner)
		{
			fsm = owner;
			running = new List<FsmStateAction>();
			var list = new List<FsmStateAction>();
			for (int a = 0; actionData != null && a < actionData.ActionCount; a++)
			{
				string actionName = actionData.ActionName(a);
				try
				{
					FsmStateAction action = Create(a, actionName);
					action.Fsm = fsm;
					action.State = this;
					list.Add(action);
				}
				catch (Exception e)
				{
					Debug.LogError("FSM " + fsm.Describe(this) + ": cannot load action " + actionName + ": " + e.Message);
				}
			}
			actions = list.ToArray();
			foreach (FsmStateAction action in actions) Call(action, x => x.Awake());
		}

		private FsmStateAction Create(int a, string actionName)
		{
			Type type = null;
			foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
				if ((type = assembly.GetType(actionName)) != null) break;
			if (type == null) throw new NotSupportedException("unknown action type");
			var action = (FsmStateAction)Activator.CreateInstance(type);
			action.Enabled = actionData.ActionEnabled(a);
			for (int i = actionData.FirstParam(a); i < actionData.EndParam(a);)
			{
				var field = type.GetField(actionData.ParamName(i));
				// data saved before a field was renamed: PlayMaker leaves such a parameter out, so does this
				if (field == null) Debug.LogWarning("FSM " + fsm.Describe(this) + ": " + type.Name + " has no field " + actionData.ParamName(i));
				object value;
				i = actionData.Decode(i, fsm.DataVersion, field == null ? null : field.FieldType, fsm.Bind, out value);
				if (field != null) field.SetValue(action, ActionData.Fit(value, field.FieldType));
			}
			// a variable field without data is "None", so that the action can still read and write it
			foreach (var field in type.GetFields())
				if (field.FieldType.IsSubclassOf(typeof(NamedVariable)) && field.GetValue(action) == null)
				{
					var none = (NamedVariable)Activator.CreateInstance(field.FieldType);
					none.UseVariable = true;
					field.SetValue(action, none);
				}
			return action;
		}

		private void Call(FsmStateAction action, Action<FsmStateAction> what)
		{
			try
			{
				what(action);
			}
			catch (Exception e)
			{
				Debug.LogError("FSM " + fsm.Describe(this) + ": " + action.GetType().Name + " failed: " + e);
			}
		}

		internal void Enter()
		{
			running.Clear();
			finishedSent = false;
			looping = true;
			foreach (FsmStateAction action in actions)
			{
				action.Entered = false;
				if (!action.Enabled) continue;
				action.Begin();
				Call(action, x => x.OnEnter());
				if (fsm.Leaving(this)) break;
				if (!action.Finished) running.Add(action);
			}
			looping = false;
			CheckFinished();
		}

		private static readonly Action<FsmStateAction> Update_ = a => a.OnUpdate(), LateUpdate_ = a => a.OnLateUpdate();

		internal void Update() { Tick(Update_); }
		internal void LateUpdate() { Tick(LateUpdate_); }

		private void Tick(Action<FsmStateAction> what)
		{
			looping = true;
			for (int i = 0; i < running.Count && !fsm.Leaving(this); i++)
				if (!running[i].Finished) Call(running[i], what);
			looping = false;
			CheckFinished();
		}

		internal void ActionFinished()
		{
			if (!looping) CheckFinished();
		}

		/// <summary>FINISHED is sent once per visit, when no action is left running.</summary>
		private void CheckFinished()
		{
			if (fsm.Leaving(this)) return;
			running.RemoveAll(a => a.Finished);
			if (running.Count > 0 || finishedSent) return;
			finishedSent = true;
			fsm.Event(FsmEvent.Finished);
		}

		internal void Exit()
		{
			looping = true;
			foreach (FsmStateAction action in actions)
				if (action.Entered)
				{
					action.Entered = false;
					Call(action, x => x.OnExit());
				}
			running.Clear();
			looping = false;
		}
	}
}
