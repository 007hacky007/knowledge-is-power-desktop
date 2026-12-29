// Port's own base of the components that make an event play.
using UnityEngine;

public abstract class AkTriggerBase : MonoBehaviour
{
    public delegate void Trigger(GameObject in_gameObject);
    public Trigger triggerDelegate;

    protected void Fire(GameObject other)
    {
        triggerDelegate?.Invoke(other);
    }
}
