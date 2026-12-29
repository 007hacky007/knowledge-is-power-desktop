// The port's own code: the global variables, read from Resources/PlayMakerGlobals.
using HutongGames.PlayMaker;
using UnityEngine;

public class PlayMakerGlobals : ScriptableObject
{
	private static PlayMakerGlobals instance;

	[SerializeField] private FsmVariables variables = new FsmVariables();

	public static PlayMakerGlobals Instance
	{
		get
		{
			if (instance == null)
				instance = Resources.Load<PlayMakerGlobals>("PlayMakerGlobals") ?? CreateInstance<PlayMakerGlobals>();
			return instance;
		}
	}

	public FsmVariables Variables { get { return variables; } }
}
