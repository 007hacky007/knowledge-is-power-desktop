// Port's own stand-in for the save plugin's entry point: delivers the queued messages once per frame.
namespace Sony.PS4.SavedGame
{
    public class Main
    {
        public static event Messages.EventHandler OnLog;
        public static event Messages.EventHandler OnLogWarning;
        public static event Messages.EventHandler OnLogError;

        public static void Initialise()
        {
        }

        public static void Update()
        {
            while (Messages.Next(out Messages.PluginMessage msg))
            {
                switch (msg.type)
                {
                    case Messages.MessageType.kMemorySave_Log: OnLog?.Invoke(msg); break;
                    case Messages.MessageType.kMemorySave_LogWarning: OnLogWarning?.Invoke(msg); break;
                    case Messages.MessageType.kMemorySave_LogError: OnLogError?.Invoke(msg); break;
                    case Messages.MessageType.kMemorySave_Initialised: MemorySaveLoad.Initialised(msg); break;
                }
            }
        }
    }
}
