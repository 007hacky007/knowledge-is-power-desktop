// Port's own stand-in for the NGUI texture widget.
using UnityEngine;

public class UITexture : UIWidget
{
    [SerializeField] Texture mTexture;
    [SerializeField] Rect mRect = new Rect(0f, 0f, 1f, 1f);

    public Texture mainTexture { get { return mTexture; } set { mTexture = value; } }
    protected override Texture DrawTexture { get { return mTexture; } }
    protected override Rect DrawUv { get { return mRect; } }
}
