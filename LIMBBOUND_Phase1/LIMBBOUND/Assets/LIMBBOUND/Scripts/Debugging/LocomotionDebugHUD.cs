using System.Text;
using UnityEngine;
using Limbbound.Locomotion;

namespace Limbbound.Debugging
{
    /// <summary>
    /// Text readout for the Game view or Quest Link mirror on the desktop.
    /// OnGUI does NOT draw inside the headset.
    /// </summary>
    public class LocomotionDebugHUD : MonoBehaviour
    {
        public PlayerBody body;
        public ArmHand leftHand;
        public ArmHand rightHand;
        public bool visible = true;

        private GUIStyle style;

        private void OnGUI()
        {
            if (!visible || body == null) return;

            if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = 16 };

            var sb = new StringBuilder();
            sb.AppendLine($"Body speed: {body.Rb.linearVelocity.magnitude:F2} m/s");
            sb.AppendLine($"Grounded: {body.IsGrounded}");
            AppendHand(sb, "L", leftHand);
            AppendHand(sb, "R", rightHand);

            GUI.Label(new Rect(12, 12, 800, 300), sb.ToString(), style);
        }

        private static void AppendHand(StringBuilder sb, string tag, ArmHand hand)
        {
            if (hand == null) return;
            sb.AppendLine($"{tag} touching: {hand.IsTouching}   grabbing: {hand.IsGrabbing}   stretch: x{hand.StretchRatio:F2}");
        }
    }
}
