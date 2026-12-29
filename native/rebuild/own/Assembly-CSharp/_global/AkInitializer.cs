// Port's own component that starts the sound engine and runs its per frame work.
using PortAudio;
using UnityEngine;

[DefaultExecutionOrder(-100)]
public class AkInitializer : MonoBehaviour
{
    public string basePath = "Audio\\GeneratedSoundBanks";
    public string language = "English(US)";

    static AkInitializer s_instance;

    void Awake()
    {
        if (s_instance != null)
            return;
        PaEngine.Init();
        PaEngine.SetBasePath(basePath);
        AkSoundEngine.SetCurrentLanguage(language);
        s_instance = this;
        DontDestroyOnLoad(this);
    }

    void OnEnable()
    {
        if (s_instance == null && AkSoundEngine.IsInitialized())
            s_instance = this;
    }

    void OnDestroy()
    {
        if (s_instance == this)
            s_instance = null;
    }

    // Game callbacks first, then the engine's frame: the order the game was written for.
    void LateUpdate()
    {
        if (s_instance != this)
            return;
        AkCallbackManager.PostCallbacks();
        AkBankManager.DoUnloadBanks();
        PaEngine.RenderAudio();
    }

    void OnApplicationPause(bool paused)
    {
        Suspend(paused);
    }

    void OnApplicationFocus(bool focused)
    {
        Suspend(!focused);
    }

    void Suspend(bool suspend)
    {
        if (s_instance != this)
            return;
        if (suspend)
            PaEngine.Suspend(true);
        else
            PaEngine.WakeupFromSuspend();
        PaEngine.RenderAudio();
    }
}
