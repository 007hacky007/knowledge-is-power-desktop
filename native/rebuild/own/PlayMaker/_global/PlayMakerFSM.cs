// The port's own code: the component that carries and drives a state machine (stand-in for PlayMaker's PlayMakerFSM).
using System.Collections.Generic;
using HutongGames.PlayMaker;
using UnityEngine;

public class PlayMakerFSM : MonoBehaviour
{
	[HideInInspector]
	[SerializeField] private Fsm fsm;

	private static readonly List<PlayMakerFSM> list = new List<PlayMakerFSM>();
	private bool startedOnce;

	public static List<PlayMakerFSM> FsmList { get { return list; } }

	public Fsm Fsm
	{
		get
		{
			fsm.Load(this);
			return fsm;
		}
	}

	public string FsmName { get { return fsm.Name; } }
	public FsmVariables FsmVariables { get { return fsm.Variables; } }
	public string ActiveStateName { get { return fsm.ActiveStateName; } }

	public void SendEvent(string eventName) { Fsm.Event(eventName); }

	private void Awake() { fsm.Load(this); }

	private void OnEnable()
	{
		list.Add(this);
		if (startedOnce && fsm.RestartsOnEnable) fsm.Start();
	}

	private void Start()
	{
		startedOnce = true;
		fsm.Start();
	}

	private void Update() { fsm.Update(); }
	private void LateUpdate() { fsm.LateUpdate(); }

	private void OnDisable()
	{
		list.Remove(this);
		if (fsm.RestartsOnEnable) fsm.Stop();
	}
}
