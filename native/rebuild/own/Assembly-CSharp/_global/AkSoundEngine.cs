// Port's own sound engine calls of the game, forwarded to PaEngine.
using System;
using PortAudio;
using UnityEngine;

public static class AkSoundEngine
{
    // Game objects are known to the engine by their instance id; no object means the global scope.
    static ulong Id(GameObject go)
    {
        return go != null ? PaIds.FromRegisteredId(go.GetHashCode()) : PaIds.GlobalObject;
    }

    public static bool IsInitialized() { return PaEngine.IsInitialized(); }
    public static void SetCurrentLanguage(string language) { PaEngine.SetCurrentLanguage(language); }
    public static void SetRandomSeed(uint seed) { PaEngine.SetRandomSeed(seed); }
    public static void MuteBackgroundMusic(bool mute) { PaEngine.MuteBackgroundMusic(mute); }
    public static uint GetIDFromString(string name) { return PaEngine.GetIDFromString(name); }

    public static void RegisterGameObj(GameObject go, uint listenerMask = 1)
    {
        if (go != null)
            PaEngine.RegisterGameObject(go.GetHashCode(), go.name, listenerMask);
    }

    public static void UnregisterGameObj(GameObject go)
    {
        if (go != null)
            PaEngine.UnregisterGameObject(go.GetHashCode());
    }

    public static void SetObjectPosition(GameObject go, Vector3 position, Vector3 front)
    {
        PaEngine.SetObjectPosition(Id(go), position.x, position.y, position.z, front.x, front.y, front.z);
    }

    public static void SetListenerPosition(Vector3 front, Vector3 top, Vector3 position, uint listener)
    {
        PaEngine.SetListenerPosition(front.x, front.y, front.z, top.x, top.y, top.z, position.x, position.y, position.z, listener);
    }

    public static AKRESULT LoadBank(string name, int memPoolId, out uint bankId)
    {
        return (AKRESULT)PaEngine.LoadBank(name, out bankId);
    }

    public static uint PostEvent(uint eventId, GameObject go)
    {
        return PaEngine.PostEvent(eventId, Id(go), 0, IntPtr.Zero, IntPtr.Zero, null, 0);
    }

    public static uint PostEvent(string eventName, GameObject go)
    {
        return PaEngine.PostEvent(eventName, Id(go), 0, IntPtr.Zero, IntPtr.Zero, null, 0);
    }

    public static uint PostEvent(uint eventId, GameObject go, uint flags, AkCallbackManager.EventCallback callback, object cookie)
    {
        IntPtr package = AkCallbackManager.AddEvent(callback, cookie, flags);
        uint playing = PaEngine.PostEvent(eventId, Id(go), flags | (uint)AkCallbackType.AK_EndOfEvent, package, package, null, 0);
        AkCallbackManager.Posted(package, playing);
        return playing;
    }

    public static uint PostEvent(string eventName, GameObject go, uint flags, AkCallbackManager.EventCallback callback, object cookie,
        uint externalCount, AkExternalSourceInfo external)
    {
        IntPtr package = AkCallbackManager.AddEvent(callback, cookie, flags);
        PaExternal? source = null;
        if (externalCount > 0 && external != null)
            source = new PaExternal { Cookie = external.iExternalSrcCookie, File = external.szFile, Codec = external.idCodec };
        uint playing = PaEngine.PostEvent(eventName, Id(go), flags | (uint)AkCallbackType.AK_EndOfEvent, package, package, source, 0);
        AkCallbackManager.Posted(package, playing);
        return playing;
    }

    // position in milliseconds
    public static AKRESULT SeekOnEvent(string eventName, GameObject go, int position)
    {
        return (AKRESULT)PaEngine.SeekOnEvent(eventName, Id(go), position, false, false, 0);
    }

    // position as a fraction of the length
    public static AKRESULT SeekOnEvent(string eventName, GameObject go, float position)
    {
        return (AKRESULT)PaEngine.SeekOnEvent(eventName, Id(go), position, true, false, 0);
    }

    public static void StopPlayingID(uint playingId)
    {
        PaEngine.StopPlayingID(playingId, 0, (int)AkCurveInterpolation.AkCurveInterpolation_Linear);
    }

    public static void StopAll() { PaEngine.StopAll(PaIds.GlobalObject); }
    public static void PostTrigger(string trigger, GameObject go) { PaEngine.PostTrigger(trigger, Id(go)); }
    public static void PinEventInStreamCache(string eventName, int priority, int minPriority) { PaEngine.PinEventInStreamCache(eventName); }
    public static void UnpinEventInStreamCache(string eventName) { PaEngine.UnpinEventInStreamCache(eventName); }
    public static void SetState(uint group, uint state) { PaEngine.SetState(group, state); }
    public static void SetSwitch(uint group, uint value, GameObject go) { PaEngine.SetSwitch(group, value, Id(go)); }

    public static void SetRTPCValue(string rtpc, float value, GameObject go, int durationMs, AkCurveInterpolation curve, bool bypassInterpolation)
    {
        PaEngine.SetRTPCValue(rtpc, value, Id(go), durationMs, (int)curve, bypassInterpolation);
    }
}
