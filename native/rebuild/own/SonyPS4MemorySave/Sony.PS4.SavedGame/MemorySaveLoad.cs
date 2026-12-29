// Port's own stand-in for the PS4 memory save calls: one save block kept in a file by PortSaveStore.
namespace Sony.PS4.SavedGame
{
    public class MemorySaveLoad
    {
        // What the game fills in; the file store uses fileName and dirName.
        public struct SavedGameSlotParams
        {
            public string titleId;
            public string dirName;
            public string fileName;
            public string title;
            public string subTitle;
            public string detail;
            public string iconPath;
            public long sizeKiB;
        }

        public static event Messages.EventHandler OnInitialised;

        public static bool MemorySaveInit(int memorySizeBytes, SavedGameSlotParams slotParams)
        {
            return PortSaveStore.Init(memorySizeBytes, slotParams.fileName, slotParams.dirName);
        }

        public static bool MemorySave(byte[] data)
        {
            return PortSaveStore.Save(data);
        }

        public static bool MemoryLoad(byte[] data)
        {
            return PortSaveStore.Load(data);
        }

        internal static void Initialised(Messages.PluginMessage msg)
        {
            OnInitialised?.Invoke(msg);
        }
    }
}
