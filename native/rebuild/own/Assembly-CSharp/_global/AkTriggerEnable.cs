// Port's own trigger component: fires when enabled.
public class AkTriggerEnable : AkTriggerBase
{
    void OnEnable() { Fire(null); }
}
