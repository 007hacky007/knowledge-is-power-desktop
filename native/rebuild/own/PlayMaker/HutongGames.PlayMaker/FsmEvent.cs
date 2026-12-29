// The port's own code: events and transitions (stand-in for PlayMaker's FsmEvent, FsmTransition, DelayedEvent).
using System;
using UnityEngine;

namespace HutongGames.PlayMaker
{
	[Serializable]
	public class FsmEvent
	{
		[SerializeField] private string name = "";

		public static readonly FsmEvent Finished = new FsmEvent("FINISHED");

		public FsmEvent() { }
		public FsmEvent(string name) { this.name = name; }
		public string Name { get { return name; } }

		/// <summary>The event of that name, null for no name.</summary>
		public static FsmEvent GetFsmEvent(string name) { return string.IsNullOrEmpty(name) ? null : new FsmEvent(name); }
	}

	[Serializable]
	public class FsmTransition
	{
		[SerializeField] private FsmEvent fsmEvent;
		[SerializeField] private string toState;

		public string EventName { get { return fsmEvent == null ? "" : fsmEvent.Name; } }
		public string ToState { get { return toState; } }
	}

	public class DelayedEvent
	{
		internal FsmEventTarget Target;
		internal FsmEvent Event;
		internal float Time;
		public bool Sent { get; internal set; }
	}
}
