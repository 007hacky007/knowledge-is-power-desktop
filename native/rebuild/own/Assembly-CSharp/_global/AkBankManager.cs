// Port's own reference counted sound bank loading; unloads happen in AkInitializer.LateUpdate.
using System;
using System.Collections.Generic;
using PortAudio;

public static class AkBankManager
{
    static readonly Dictionary<string, AkBankHandle> s_handles = new Dictionary<string, AkBankHandle>();
    static readonly List<AkBankHandle> s_unload = new List<AkBankHandle>();

    public static void LoadBank(string name, bool decodeBank, bool saveDecodedBank)
    {
        if (Acquire(name, out AkBankHandle handle))
            AkSoundEngine.LoadBank(name, -1, out handle.m_BankID);
    }

    public static void LoadBankAsync(string name, AkCallbackManager.BankCallback callback)
    {
        if (!Acquire(name, out AkBankHandle handle))
            return;
        IntPtr package = AkCallbackManager.AddBank((bankId, memory, result, pool, cookie) =>
        {
            if (result != AKRESULT.AK_Success)
                s_handles.Remove(name);
            callback?.Invoke(bankId, memory, result, pool, cookie);
        }, handle);
        PaEngine.LoadBankAsync(name, package, out handle.m_BankID);
    }

    public static void UnloadBank(string name)
    {
        if (s_handles.TryGetValue(name, out AkBankHandle handle) && --handle.RefCount == 0)
            s_unload.Add(handle);
    }

    public static void DoUnloadBanks()
    {
        foreach (AkBankHandle handle in s_unload)
        {
            if (handle.RefCount != 0)
                continue;
            PaEngine.UnloadBank(handle.m_BankID);
            s_handles.Remove(handle.bankName);
        }
        s_unload.Clear();
    }

    public static void Reset()
    {
        s_handles.Clear();
        s_unload.Clear();
    }

    // True when the bank still has to be loaded.
    static bool Acquire(string name, out AkBankHandle handle)
    {
        if (!s_handles.TryGetValue(name, out handle))
            s_handles[name] = handle = new AkBankHandle(name);
        return handle.RefCount++ == 0;
    }
}
