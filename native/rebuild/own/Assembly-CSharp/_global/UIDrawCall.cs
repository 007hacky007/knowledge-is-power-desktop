// Port's own stand-in for NGUI's draw call registry. The stand-in widgets create no draw call objects.
public class UIDrawCall : UnityEngine.MonoBehaviour
{
    public static BetterList<UIDrawCall> activeList { get; } = new BetterList<UIDrawCall>();
    public static BetterList<UIDrawCall> inactiveList { get; } = new BetterList<UIDrawCall>();
}
