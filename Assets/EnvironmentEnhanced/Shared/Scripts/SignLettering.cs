using UnityEngine;

namespace EcoClean.Environment.Enhanced
{
    // Keeps words of the game inside the field of a sign, on the side the camera looks at. Without a sign the words face the camera.
    public sealed class SignLettering : MonoBehaviour
    {
        private TextMesh words;
        private Renderer drawn;
        private Transform board, viewer;
        private float width, height, depth;
        private bool flat;
        private string shown;

        public void Bind(Material lettering, Transform sign, float fieldWidth, float fieldHeight, float inFront, bool liesFlat)
        {
            words = GetComponent<TextMesh>();
            drawn = GetComponent<Renderer>();
            board = sign;
            width = fieldWidth;
            height = fieldHeight;
            depth = inFront;
            flat = liesFlat;
            var font = Resources.Load<Font>("LilitaOne-Regular"); // the lettering of all other signs
            if (font != null) words.font = font;
            words.fontSize = 72;
            words.characterSize = 0.1f;
            words.anchor = TextAnchor.MiddleCenter;
            words.alignment = TextAlignment.Center;
            words.color = Color.white;
            if (sign != null) transform.SetParent(sign, false);
            SolidSignText.Paint(words, lettering);
        }

        private void LateUpdate()
        {
            if (words.text != shown) Fit();
            if (viewer == null)
            {
                if (Camera.main == null) return;
                viewer = Camera.main.transform;
            }
            if (board == null)
            {
                Vector3 away = transform.position - viewer.position;
                away.y = 0f;
                if (away.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(away);
            }
            else if (flat) transform.SetLocalPositionAndRotation(Vector3.up * depth, Quaternion.Euler(90f, 0f, 0f));
            else
            {
                bool front = board.InverseTransformPoint(viewer.position).z > 0f;
                transform.SetLocalPositionAndRotation(Vector3.forward * (front ? depth : -depth), Quaternion.Euler(0f, front ? 180f : 0f, 0f));
            }
        }

        private void Fit()
        {
            words.text = words.text.Replace("  ", "\n"); // zone name above, score below
            shown = words.text;
            Vector3 b = drawn.localBounds.size;
            if (b.x < 0.001f || b.y < 0.001f) { shown = null; return; }
            float size = Mathf.Min(width / b.x, height / b.y);
            float parent = transform.parent != null ? transform.parent.lossyScale.x : 1f;
            // Reserve an inset inside the Beach boards' lettering fields, including after a count update.
            if (board != null && gameObject.scene.name == "Beach" &&
                (words.name == "Zone Label" || words.name == "Worker Challenge Sign"))
                size *= 0.85f;
            transform.localScale = Vector3.one * (size / parent);
        }
    }
}
