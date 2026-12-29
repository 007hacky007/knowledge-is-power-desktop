// Port's own trigger component: fires on collision.
public class AkTriggerCollisionEnter : AkTriggerBase
{
    void OnCollisionEnter(UnityEngine.Collision other) { Fire(other.gameObject); }
}
