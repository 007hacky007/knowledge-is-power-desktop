// The port's own code: PlayMaker action that finds an object by name and tag.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class FindGameObject : FsmStateAction
	{
		public FsmString objectName;
		public FsmString withTag;
		public FsmGameObject store;

		public override void OnEnter()
		{
			string name = objectName.Value, tag = withTag.Value;
			GameObject found = null;
			if (string.IsNullOrEmpty(tag) || tag == "Untagged") found = GameObject.Find(name);
			else
				foreach (GameObject go in GameObject.FindGameObjectsWithTag(tag))
					if (string.IsNullOrEmpty(name) || go.name == name)
					{
						found = go;
						break;
					}
			store.Value = found;
			Finish();
		}
	}
}
