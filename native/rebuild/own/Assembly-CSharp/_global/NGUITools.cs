// Port's own stand-in for the one NGUI helper the game calls.
using UnityEngine;

public static class NGUITools
{
    public static void SetLayer(GameObject go, int layer)
    {
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = layer;
    }
}
