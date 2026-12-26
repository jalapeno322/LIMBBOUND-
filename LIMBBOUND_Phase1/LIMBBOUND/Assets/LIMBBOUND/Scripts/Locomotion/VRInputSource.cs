using UnityEngine;
using UnityEngine.XR;

namespace Limbbound.Locomotion
{
    public enum HandSide { Left = 0, Right = 1 }

    /// <summary>
    /// Polls head and controller poses and buttons through Unity XR (OpenXR on Quest 3S).
    /// All poses are in TRACKING space: relative to the XR Origin's floor-level root.
    /// Hand tracking (XR Hands package) can later replace the internals of this class
    /// without touching ArmHand or PlayerBody.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class VRInputSource : MonoBehaviour
    {
        public static VRInputSource Instance { get; private set; }

        [Tooltip("Grip value above which a hand counts as gripping.")]
        public float gripPressThreshold = 0.7f;

        [Tooltip("Grip value below which the grip counts as released (hysteresis prevents flicker).")]
        public float gripReleaseThreshold = 0.4f;

        public Vector3 HeadLocalPosition { get; private set; }
        public bool HeadTracked { get; private set; }

        private class HandState
        {
            public XRNode node;
            public InputDevice device;
            public bool tracked;
            public Vector3 localPosition;
            public Quaternion localRotation = Quaternion.identity;
            public float grip;
            public bool gripping;
            public Vector2 stick;
        }

        private readonly HandState[] hands =
        {
            new HandState { node = XRNode.LeftHand },
            new HandState { node = XRNode.RightHand }
        };

        private InputDevice headDevice;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            PollHead();
            PollHand(hands[0]);
            PollHand(hands[1]);
        }

        public bool IsTracked(HandSide side) => hands[(int)side].tracked;
        public Vector3 GetHandLocalPosition(HandSide side) => hands[(int)side].localPosition;
        public Quaternion GetHandLocalRotation(HandSide side) => hands[(int)side].localRotation;
        public bool IsGripping(HandSide side) => hands[(int)side].gripping;
        public Vector2 GetStick(HandSide side) => hands[(int)side].stick;

        private static InputDevice EnsureDevice(InputDevice device, XRNode node)
        {
            if (!device.isValid)
                device = InputDevices.GetDeviceAtXRNode(node);
            return device;
        }

        private void PollHead()
        {
            headDevice = EnsureDevice(headDevice, XRNode.Head);
            if (headDevice.isValid && headDevice.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 p))
            {
                HeadLocalPosition = p;
                HeadTracked = true;
            }
            else
            {
                HeadTracked = false;
            }
        }

        private void PollHand(HandState h)
        {
            h.device = EnsureDevice(h.device, h.node);
            h.tracked = false;
            if (!h.device.isValid) return;

            if (h.device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 pos))
            {
                h.localPosition = pos;
                h.tracked = true;
            }
            if (h.device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rot))
                h.localRotation = rot;

            if (h.device.TryGetFeatureValue(CommonUsages.grip, out float g))
                h.grip = g;

            // Hysteresis: press above one threshold, release below a lower one.
            if (h.gripping)
            {
                if (h.grip < gripReleaseThreshold) h.gripping = false;
            }
            else if (h.grip > gripPressThreshold)
            {
                h.gripping = true;
            }

            if (h.device.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 stick))
                h.stick = stick;
        }
    }
}
