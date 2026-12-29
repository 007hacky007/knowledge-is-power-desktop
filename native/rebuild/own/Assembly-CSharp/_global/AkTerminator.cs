// Port's own component that shuts the sound engine down when the game quits.
using PortAudio;
using UnityEngine;

[DefaultExecutionOrder(100)]
public class AkTerminator : MonoBehaviour
{
    static AkTerminator s_instance;

    void Awake()
    {
        if (s_instance != null)
            return;
        s_instance = this;
        DontDestroyOnLoad(this);
    }

    void OnDestroy()
    {
        if (s_instance == this)
            s_instance = null;
    }

    void OnApplicationQuit()
    {
        if (s_instance != this || !AkSoundEngine.IsInitialized())
            return;
        AkSoundEngine.StopAll();
        PaEngine.ClearBanks();
        PaEngine.RenderAudio();
        PaEngine.Term();
        AkCallbackManager.Clear();
        AkBankManager.Reset();
        s_instance = null;
    }
}
