// Port's own names for the Wwise state groups and states the game sets; a Wwise id is the hash of the name.
using PortAudio;

public static class AK
{
    public static class STATES
    {
        public static class CHARACTERS_VOICE_SELECT
        {
            public static readonly uint GROUP = PaIds.Hash("CHARACTERS_VOICE_SELECT");

            public static class STATE
            {
                public static readonly uint _GLOBAL = PaIds.Hash("_GLOBAL");
            }
        }

        public static class GAME_STATE
        {
            public static readonly uint GROUP = PaIds.Hash("GAME_STATE");

            public static class STATE
            {
                public static readonly uint LOADING = PaIds.Hash("LOADING");
                public static readonly uint MAIN = PaIds.Hash("MAIN");
            }
        }
    }
}
