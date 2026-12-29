// Audio-input entry points of the port's sound engine, forwarded to PaEngine (port's own code, for
// voice clips received from phones).

using PortAudio;

public static class PortAudioNull
{
    public static bool GetIsAudioInputPlayingSample()
    {
        return PaEngine.AudioInputIsPlaying();
    }

    public static bool PlayAudioInputSampleData(byte[] data, int dataSizeBytes)
    {
        return PaEngine.AudioInputPlay(data, dataSizeBytes);
    }

    public static int GetAudioInputSamplePosition()
    {
        return PaEngine.AudioInputPosition();
    }

    public static void StopAudioInputPlaying()
    {
        PaEngine.AudioInputStop();
    }
}
