// Fresh ids for things whose value carries no meaning here (port's own code). Thread safe.

namespace PortAudio
{
    public static class PaHandles
    {
        static readonly object sync = new object();
        static uint nextId = 1000;

        public static uint NewId()
        {
            lock (sync)
            {
                nextId++;
                if (nextId == 0)
                    nextId = 1;
                return nextId;
            }
        }
    }
}
