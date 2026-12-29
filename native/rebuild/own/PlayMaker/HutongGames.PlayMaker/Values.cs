// The port's own code: the composite action parameters (stand-in for PlayMaker's parameter types).
using System;
using UnityEngine;

namespace HutongGames.PlayMaker
{
	public enum OwnerDefaultOption { UseOwner, SpecifyGameObject }

	/// <summary>An action's target: the state machine's own object or another one.</summary>
	[Serializable]
	public class FsmOwnerDefault
	{
		[SerializeField] private OwnerDefaultOption ownerOption;
		[SerializeField] private FsmGameObject gameObject;
		public OwnerDefaultOption OwnerOption { get { return ownerOption; } set { ownerOption = value; } }
		public FsmGameObject GameObject { get { return gameObject; } set { gameObject = value; } }
	}

	/// <summary>Which state machines an event goes to.</summary>
	[Serializable]
	public class FsmEventTarget
	{
		public enum EventTarget { Self, GameObject, GameObjectFSM, FSMComponent, BroadcastAll, HostFSM, SubFSMs }

		public EventTarget target;
		public FsmBool excludeSelf;
		public FsmOwnerDefault gameObject;
		public FsmString fsmName;
		public FsmBool sendToChildren;
		public PlayMakerFSM fsmComponent;
	}

	[Serializable]
	public class FsmAnimationCurve
	{
		public AnimationCurve curve;
	}

	/// <summary>A property of a Unity object and the value to give it (SetProperty).</summary>
	[Serializable]
	public class FsmProperty
	{
		public FsmObject TargetObject;
		public string PropertyName;
		public FsmBool BoolParameter;
		public FsmFloat FloatParameter;
		public FsmInt IntParameter;
		public FsmGameObject GameObjectParameter;
		public FsmString StringParameter;
		public FsmVector2 Vector2Parameter;
		public FsmVector3 Vector3Parameter;
		public FsmRect RectParamater; // sic: the serialized name
		public FsmQuaternion QuaternionParameter;
		public FsmObject ObjectParameter;
		public FsmMaterial MaterialParameter;
		public FsmTexture TextureParameter;
		public FsmColor ColorParameter;
	}
}
