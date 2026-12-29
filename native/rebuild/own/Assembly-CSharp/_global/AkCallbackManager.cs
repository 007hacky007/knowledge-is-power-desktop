// Port's own event and bank callbacks: registered per post, delivered on the main thread.
using System;
using System.Collections.Generic;
using PortAudio;

public static class AkCallbackManager
{
    public delegate void EventCallback(object in_cookie, AkCallbackType in_type, object in_info);
    public delegate void BankCallback(uint in_bankID, IntPtr in_InMemoryBankPtr, AKRESULT in_eLoadResult, uint in_memPoolId, object in_Cookie);

    public struct AkDurationCallbackInfo
    {
        public uint playingID;
        public uint eventID;
        public float fDuration;             // milliseconds
        public float fEstimatedDuration;
    }

    sealed class EventPackage
    {
        public EventCallback Callback;
        public object Cookie;
        public uint Flags;
    }

    sealed class BankPackage
    {
        public BankCallback Callback;
        public object Cookie;
    }

    static readonly Dictionary<IntPtr, EventPackage> s_events = new Dictionary<IntPtr, EventPackage>();
    static readonly Dictionary<IntPtr, BankPackage> s_banks = new Dictionary<IntPtr, BankPackage>();
    static int s_next;

    // The returned number stands for the package in the engine.
    public static IntPtr AddEvent(EventCallback callback, object cookie, uint flags)
    {
        IntPtr id = new IntPtr(++s_next);
        s_events[id] = new EventPackage { Callback = callback, Cookie = cookie, Flags = flags };
        return id;
    }

    // A post that failed never calls back.
    public static void Posted(IntPtr package, uint playingId)
    {
        if (playingId == 0)
            s_events.Remove(package);
    }

    public static IntPtr AddBank(BankCallback callback, object cookie)
    {
        IntPtr id = new IntPtr(++s_next);
        s_banks[id] = new BankPackage { Callback = callback, Cookie = cookie };
        return id;
    }

    public static void Clear()
    {
        s_events.Clear();
        s_banks.Clear();
        PaCallbacks.Clear();
    }

    // Once per frame, from AkInitializer.LateUpdate.
    public static void PostCallbacks()
    {
        foreach (PaNotification n in PaCallbacks.Take())
        {
            try
            {
                Deliver(n);
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogException(e);
            }
        }
    }

    static void Deliver(PaNotification n)
    {
        if (n.Kind == PaNotificationKind.Bank)
        {
            if (s_banks.TryGetValue(n.Cookie, out BankPackage bank))
            {
                s_banks.Remove(n.Cookie);
                bank.Callback?.Invoke(n.BankId, IntPtr.Zero, (AKRESULT)n.Result, uint.MaxValue, bank.Cookie);
            }
            return;
        }
        if (!s_events.TryGetValue(n.Cookie, out EventPackage package))
            return;
        if (n.Kind == PaNotificationKind.Duration)
        {
            package.Callback?.Invoke(package.Cookie, AkCallbackType.AK_Duration,
                new AkDurationCallbackInfo { playingID = n.PlayingId, eventID = n.EventId, fDuration = n.DurationMs, fEstimatedDuration = n.DurationMs });
            return;
        }
        s_events.Remove(n.Cookie);
        if ((package.Flags & (uint)AkCallbackType.AK_EndOfEvent) != 0)
            package.Callback?.Invoke(package.Cookie, AkCallbackType.AK_EndOfEvent, null);
    }
}
