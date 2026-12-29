// Port's own trigger component: fires when a collision ends.
public class AkTriggerCollisionExit : AkTriggerBase
{
    void OnCollisionExit(UnityEngine.Collision other) { Fire(other.gameObject); }
}
