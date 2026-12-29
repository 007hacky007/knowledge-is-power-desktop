// Port's own code: bends a TextMesh Pro text around an ellipse sized by its RectTransform.
using UnityEngine;

namespace TMPro.Examples
{
    public class WarpTextCircle : MonoBehaviour
    {
        [SerializeField] private float m_angleOffset;          // degrees, clockwise
        [SerializeField] private float m_characterSeperation;  // extra degrees between letters
        [SerializeField] private bool showGizmos;

        private TMP_Text _text;

        private void OnEnable()
        {
            _text = GetComponent<TMP_Text>();
            if (_text == null) return;
            _text.OnPreRenderText += Bend;
            Regenerate();
        }

        private void OnDisable()
        {
            if (_text == null) return;
            _text.OnPreRenderText -= Bend;
            Regenerate(); // back to flat
        }

        private void OnValidate()
        {
            if (isActiveAndEnabled) Regenerate();
        }

        private void Regenerate()
        {
            if (_text == null) return;
            _text.havePropertiesChanged = true;
            _text.SetVerticesDirty();
        }

        // The radii come from the rectangle, so a resize needs a new bend.
        private void OnRectTransformDimensionsChange()
        {
            if (isActiveAndEnabled) Regenerate();
        }

        // Runs after TMP has laid the text out flat and before it uploads the meshes.
        private void Bend(TMP_TextInfo info)
        {
            if (_text == null || info == null) return;
            // Ellipse around the object's origin: rect width and height are its two radii.
            Rect rect = _text.rectTransform.rect;
            if (rect.width < 1f) return;
            // Bottom-aligned text runs along the lower half, still left to right.
            float side = _text.verticalAlignment == VerticalAlignmentOptions.Bottom ? -1f : 1f;

            for (int i = 0; i < info.characterCount; i++)
            {
                TMP_CharacterInfo c = info.characterInfo[i];
                if (!c.isVisible) continue;

                Vector3[] vertices = info.meshInfo[c.materialReferenceIndex].vertices;
                int v = c.vertexIndex;
                Vector2 pivot = new Vector2((vertices[v].x + vertices[v + 2].x) * 0.5f, c.baseLine);

                TMP_LineInfo line = info.lineInfo[c.lineNumber];
                float fromMiddle = i - (line.firstVisibleCharacterIndex + line.lastVisibleCharacterIndex) * 0.5f;
                float angle = pivot.x / rect.width
                    + (fromMiddle * m_characterSeperation + m_angleOffset) * Mathf.Deg2Rad;

                // The baseline point goes on the ellipse and the letter turns with its tangent.
                Vector2 target = new Vector2(rect.width * Mathf.Sin(angle), side * rect.height * Mathf.Cos(angle));
                float tilt = Mathf.Atan2(side * rect.height * Mathf.Sin(angle), rect.width * Mathf.Cos(angle));
                float sin = Mathf.Sin(tilt), cos = Mathf.Cos(tilt);
                for (int k = v; k < v + 4; k++)
                {
                    float x = vertices[k].x - pivot.x, y = vertices[k].y - pivot.y;
                    vertices[k] = new Vector3(target.x + x * cos + y * sin, target.y - x * sin + y * cos, vertices[k].z);
                }
            }
        }

        private void OnDrawGizmos()
        {
            if (!showGizmos) return;
            RectTransform t = (RectTransform)transform;
            Gizmos.matrix = t.localToWorldMatrix * Matrix4x4.Scale(new Vector3(t.rect.width, t.rect.height, 0f));
            Gizmos.DrawWireSphere(Vector3.zero, 1f);
        }
    }
}
