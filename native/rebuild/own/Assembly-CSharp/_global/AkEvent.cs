// Port's own component that posts an event when one of its triggers fires.
using UnityEngine;

public class AkEvent : AkUnityEventHandler
{
    public int eventID;
    public GameObject soundEmitterObject;
    public uint playingId;

    public override void HandleEvent(GameObject in_gameObject)
    {
        soundEmitterObject = useOtherObject && in_gameObject != null ? in_gameObject : gameObject;
        playingId = AkSoundEngine.PostEvent((uint)eventID, soundEmitterObject);
    }
}
