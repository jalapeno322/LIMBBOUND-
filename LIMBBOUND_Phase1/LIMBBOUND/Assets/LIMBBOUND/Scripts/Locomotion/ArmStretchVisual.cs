using UnityEngine;

namespace Limbbound.Locomotion
{
    /// <summary>
    /// Draws the arm from shoulder to hand. It thickens and shifts color as the arm stretches,
    /// so the player can read how far they are reaching.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class ArmStretchVisual : MonoBehaviour
    {
        public ArmHand hand;
        public Color relaxedColor = new Color(0.85f, 0.85f, 0.80f);
        public Color stretchedColor = new Color(1f, 0.35f, 0.15f);
        public float baseWidth = 0.02f;
        public float maxWidth = 0.05f;

        private LineRenderer line;

        private void Awake()
        {
            line = GetComponent<LineRenderer>();
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.numCapVertices = 4;
            line.material = new Material(Shader.Find("Sprites/Default"));
        }

        private void LateUpdate()
        {
            if (hand == null) return;

            line.SetPosition(0, hand.ShoulderPosition);
            line.SetPosition(1, hand.transform.position);

            float t = Mathf.InverseLerp(1f, 2f, hand.StretchRatio);
            float width = Mathf.Lerp(baseWidth, maxWidth, t);
            line.startWidth = width;
            line.endWidth = width;

            Color c = Color.Lerp(relaxedColor, stretchedColor, t);
            line.startColor = c;
            line.endColor = c;
        }
    }
}
