// Port's own stand-in for the NGUI widget base: serialized rectangle, pivot, colour and depth, drawn as one quad.
using UnityEngine;

public class UIWidget : MonoBehaviour
{
    // Row by row from the top left, as the serialized mPivot numbers the nine points.
    public enum Pivot { TopLeft, Top, TopRight, Left, Center, Right, BottomLeft, Bottom, BottomRight }

    [SerializeField] protected Color mColor = Color.white;
    [SerializeField] protected Pivot mPivot = Pivot.Center;
    [SerializeField] protected int mWidth = 100;
    [SerializeField] protected int mHeight = 100;
    [SerializeField] protected int mDepth;

    Mesh m_mesh;
    Material m_material;

    public Color color { get { return mColor; } set { mColor = value; } }
    public float alpha { get { return mColor.a; } set { mColor.a = value; } }
    public int width { get { return mWidth; } set { mWidth = value; } }
    public int height { get { return mHeight; } set { mHeight = value; } }

    // What the quad shows; null draws nothing.
    protected virtual Texture DrawTexture { get { return null; } }
    protected virtual Rect DrawUv { get { return new Rect(0f, 0f, 1f, 1f); } }

    // A disabled component gets no LateUpdate, so disabled and inactive widgets are not drawn.
    protected virtual void LateUpdate()
    {
        Texture texture = DrawTexture;
        if (texture == null || mColor.a <= 0f)
            return;
        if (m_material == null)
        {
            m_material = new Material(Shader.Find("UI/Default")) { hideFlags = HideFlags.HideAndDontSave };
            m_material.renderQueue = 3000 + mDepth;
            m_mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
        }
        m_material.mainTexture = texture;

        float left = -((int)mPivot % 3) * 0.5f * mWidth;
        float bottom = (((int)mPivot / 3) * 0.5f - 1f) * mHeight;
        float right = left + mWidth, top = bottom + mHeight;
        Rect uv = DrawUv;
        Color32 c = mColor;
        m_mesh.vertices = new[] { new Vector3(left, bottom), new Vector3(left, top), new Vector3(right, top), new Vector3(right, bottom) };
        m_mesh.uv = new[] { new Vector2(uv.xMin, uv.yMin), new Vector2(uv.xMin, uv.yMax), new Vector2(uv.xMax, uv.yMax), new Vector2(uv.xMax, uv.yMin) };
        m_mesh.colors32 = new[] { c, c, c, c };
        m_mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        Graphics.DrawMesh(m_mesh, transform.localToWorldMatrix, m_material, gameObject.layer);
    }

    protected virtual void OnDestroy()
    {
        if (m_material != null)
            Destroy(m_material);
        if (m_mesh != null)
            Destroy(m_mesh);
    }
}
