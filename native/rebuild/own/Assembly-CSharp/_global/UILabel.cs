// Port's own stand-in for the NGUI label. It only holds its values: every label the game can show has no font
// serialized (NGUI draws nothing then), and the labels with a font sit under objects that are never activated.
using UnityEngine;

public class UILabel : UIWidget
{
    [SerializeField] string mText = string.Empty;
    [SerializeField] Color mEffectColor = Color.black;

    public string text { get { return mText; } set { mText = value; } }
    public Color effectColor { get { return mEffectColor; } set { mEffectColor = value; } }
}
