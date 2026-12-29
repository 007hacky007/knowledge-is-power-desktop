// Port's own gives the engine a game object's position and listeners.
using UnityEngine;

[DefaultExecutionOrder(-25)]
public class AkGameObj : MonoBehaviour
{
    public int listenerMask = 1;
    [SerializeField] bool isStaticObject;

    Vector3 m_position, m_front;

    void Awake()
    {
        AkSoundEngine.RegisterGameObj(gameObject, (uint)listenerMask);
        SendPosition();
    }

    void Update()
    {
        if (!isStaticObject && (transform.position != m_position || transform.forward != m_front))
            SendPosition();
    }

    void OnDestroy()
    {
        AkSoundEngine.UnregisterGameObj(gameObject);
    }

    void SendPosition()
    {
        m_position = transform.position;
        m_front = transform.forward;
        AkSoundEngine.SetObjectPosition(gameObject, m_position, m_front);
    }
}
