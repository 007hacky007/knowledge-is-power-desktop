// The port's own code: PlayMaker action that plays a legacy Animation clip and waits for its end.
using UnityEngine;

namespace HutongGames.PlayMaker.Actions
{
	public class PlayAnimation : FsmStateAction
	{
		public FsmOwnerDefault gameObject;
		public FsmString animName;
		public PlayMode playMode;
		public FsmFloat blendTime;
		public FsmEvent finishEvent;
		public FsmEvent loopEvent;
		public bool stopOnExit;
		private Animation animation;
		private AnimationState clip;
		private float previous;

		public override void OnEnter()
		{
			animation = Target<Animation>(gameObject);
			clip = animation == null ? null : animation[animName.Value];
			if (clip == null)
			{
				Debug.LogWarning("FSM state " + State.Name + " of " + Owner.name + ": no animation " + animName.Value);
				Finish();
				return;
			}
			if (blendTime.Value < 0.001f) animation.Play(animName.Value, playMode);
			else animation.CrossFade(animName.Value, blendTime.Value, playMode);
			previous = clip.time;
		}

		public override void OnUpdate()
		{
			if (clip == null) return;
			// a clip played once disables itself at its end
			if (!clip.enabled || (clip.wrapMode == WrapMode.ClampForever && clip.time > clip.length))
			{
				Fsm.Event(finishEvent);
				Finish();
				return;
			}
			if (clip.wrapMode != WrapMode.ClampForever && clip.time > clip.length && previous < clip.length) Fsm.Event(loopEvent);
			previous = clip.time;
		}

		public override void OnExit()
		{
			if (stopOnExit && animation != null) animation.Stop(animName.Value);
		}
	}
}
