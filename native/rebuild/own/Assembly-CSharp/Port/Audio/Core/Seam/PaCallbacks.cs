// The engine's notification queue (port's own code). Notifications are queued from any thread; once
// per frame on the main thread (AkInitializer.LateUpdate -> AkCallbackManager.PostCallbacks) the game
// side takes everything queued so far, in queue order. What is queued while those are being handled
// comes with the next take.

using System;
using System.Collections.Generic;

namespace PortAudio
{
    public enum PaNotificationKind { EndOfEvent, Duration, Bank }

    public struct PaNotification
    {
        public PaNotificationKind Kind;
        public IntPtr Cookie;
        public uint PlayingId;
        public uint EventId;
        public uint BankId;
        public int Result;
        public float DurationMs;
        public ulong GameObject;
    }

    public static class PaCallbacks
    {
        static readonly object sync = new object();
        static readonly List<PaNotification> pending = new List<PaNotification>();

        public static void Clear()
        {
            lock (sync)
                pending.Clear();
        }

        public static void QueueEndOfEvent(IntPtr cookie, ulong gameObject, uint playingId, uint eventId)
        {
            lock (sync)
                pending.Add(new PaNotification { Kind = PaNotificationKind.EndOfEvent, Cookie = cookie, GameObject = gameObject, PlayingId = playingId, EventId = eventId });
        }

        // AK_Duration: the game (CommentaryManager) waits for it before it times a comment, so it must
        // come before the EndOfEvent of the same instance.
        public static void QueueDuration(IntPtr cookie, ulong gameObject, uint playingId, uint eventId, float durationMs)
        {
            lock (sync)
                pending.Add(new PaNotification { Kind = PaNotificationKind.Duration, Cookie = cookie, GameObject = gameObject, PlayingId = playingId, EventId = eventId, DurationMs = durationMs });
        }

        public static void QueueBank(IntPtr cookie, uint bankId, int result)
        {
            lock (sync)
                pending.Add(new PaNotification { Kind = PaNotificationKind.Bank, Cookie = cookie, BankId = bankId, Result = result });
        }

        // Drops every queued record for that cookie. In-flight instances that would queue later are
        // the engine's business (it forgets their cookie).
        public static void CancelCookie(IntPtr cookie)
        {
            if (cookie == IntPtr.Zero)
                return;
            lock (sync)
                pending.RemoveAll(n => n.Cookie == cookie);
        }

        public static int PendingCount
        {
            get { lock (sync) return pending.Count; }
        }

        // Removes and returns everything queued.
        public static PaNotification[] Take()
        {
            lock (sync)
            {
                PaNotification[] taken = pending.ToArray();
                pending.Clear();
                return taken;
            }
        }
    }
}
