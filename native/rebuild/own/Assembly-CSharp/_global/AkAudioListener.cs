// Port's own gives the engine the listener's position.
using UnityEngine;

[DefaultExecutionOrder(-50)]
public class AkAudioListener : MonoBehaviour
{
    public int listenerId;

    Vector3 m_position, m_top, m_front;

    void Update()
    {
        Transform t = transform;
        if (t.position == m_position && t.up == m_top && t.forward == m_front)
            return;
        m_position = t.position;
        m_top = t.up;
        m_front = t.forward;
        AkSoundEngine.SetListenerPosition(m_front, m_top, m_position, (uint)listenerId);
    }
}
