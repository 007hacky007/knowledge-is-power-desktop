// Port's own trigger component: fires when something enters the trigger collider.
public class AkTriggerEnter : AkTriggerBase
{
    void OnTriggerEnter(UnityEngine.Collider other) { Fire(other.gameObject); }
}
