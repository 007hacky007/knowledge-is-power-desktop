// The port's own code: finds an action of a type in a state (the game waits on InvokeEventAction with it).
using HutongGames.PlayMaker;

public static class PlayMakerExtensions
{
	public static T GetAction<T>(FsmState state) where T : FsmStateAction
	{
		if (state != null)
			foreach (FsmStateAction action in state.Actions)
				if (action is T) return (T)action;
		return null;
	}
}
