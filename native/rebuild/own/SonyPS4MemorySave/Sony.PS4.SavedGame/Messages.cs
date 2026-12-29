// Port's own stand-in for the save plugin's message queue: posted by the file store, handed out by Main.Update.
using System.Collections.Generic;

namespace Sony.PS4.SavedGame
{
    public class Messages
    {
        public enum MessageType
        {
            kMemorySave_Log = 1,
            kMemorySave_LogWarning = 2,
            kMemorySave_LogError = 3,
            kMemorySave_Initialised = 4,
            kMemorySave_InitialiseFailed = 5,
        }

        public struct PluginMessage
        {
            public MessageType type;
            public string text;
        }

        public delegate void EventHandler(PluginMessage msg);

        static readonly Queue<PluginMessage> s_queue = new Queue<PluginMessage>();

        internal static void Post(MessageType type, string text = null)
        {
            if (type == MessageType.kMemorySave_LogError)
                UnityEngine.Debug.LogWarning(text);
            s_queue.Enqueue(new PluginMessage { type = type, text = text });
        }

        internal static bool Next(out PluginMessage msg)
        {
            msg = default(PluginMessage);
            if (s_queue.Count == 0)
                return false;
            msg = s_queue.Dequeue();
            return true;
        }
    }
}
