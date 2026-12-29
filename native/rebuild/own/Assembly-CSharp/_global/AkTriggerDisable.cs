// Port's own trigger component: fires when disabled.
public class AkTriggerDisable : AkTriggerBase
{
    void OnDisable() { Fire(null); }
}
