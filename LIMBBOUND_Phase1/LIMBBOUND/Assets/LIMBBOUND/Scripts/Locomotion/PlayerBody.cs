using UnityEngine;

namespace Limbbound.Locomotion
{
    /// <summary>
    /// The physical player: one dynamic capsule that the hands push, pull and swing.
    /// It moves the XR Origin so the headset and controllers follow the body.
    /// Runs before ArmHand (execution order -50) so hands use this step's origin.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public class PlayerBody : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("The XR Origin (tracking space root). This script positions it every frame.")]
        public Transform xrOrigin;

        [Header("Body")]
        public float height = 1.8f;
        public float radius = 0.25f;
        public float mass = 75f;

        [Header("Limits")]
        public float maxBodySpeed = 14f;

        [Tooltip("Horizontal damping while on the ground and no hand is holding. Stops skating.")]
        public float groundDrag = 8f;

        [Header("Turning (right thumbstick, optional)")]
        public bool smoothTurn = true;
        public float smoothTurnDegPerSec = 120f;

        public event System.Action Teleported;

        public Rigidbody Rb { get; private set; }
        public bool IsGrounded { get; private set; }
        public float Yaw { get; private set; }

        /// <summary>Feet position in world space, computed in FixedUpdate for hand physics.</summary>
        public Vector3 OriginPosition { get; private set; }
        public Quaternion OriginRotation { get; private set; }

        /// <summary>Set by ArmHand while it is pulling. Read at the start of the next physics step.</summary>
        [HideInInspector] public bool HandHolding;

        private CapsuleCollider capsule;
        private LayerMask groundMask = ~0;

        private void Awake()
        {
            Rb = GetComponent<Rigidbody>();
            capsule = GetComponent<CapsuleCollider>();

            Rb.mass = mass;
            Rb.interpolation = RigidbodyInterpolation.Interpolate;
            Rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Rb.constraints = RigidbodyConstraints.FreezeRotation;

            capsule.height = height;
            capsule.radius = radius;
            capsule.center = Vector3.zero;
            capsule.direction = 1; // Y axis

            // Zero friction so the body slides along walls instead of sticking.
            capsule.sharedMaterial = new PhysicsMaterial("LimbboundBody")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };

            int bodyLayer = LayerMask.NameToLayer("PlayerBody");
            int handLayer = LayerMask.NameToLayer("Hand");
            if (bodyLayer < 0 || handLayer < 0)
            {
                Debug.LogError("LIMBBOUND: layers 'PlayerBody' and 'Hand' are missing. " +
                               "Run LIMBBOUND > Build Locomotion Test Arena, or add them in Tags and Layers.", this);
                return;
            }

            gameObject.layer = bodyLayer;
            Physics.IgnoreLayerCollision(handLayer, handLayer);   // hands never hit each other
            Physics.IgnoreLayerCollision(handLayer, bodyLayer);   // hands never hit their own body
            groundMask = ~((1 << bodyLayer) | (1 << handLayer));  // ground probe ignores the player
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            var input = VRInputSource.Instance;

            if (smoothTurn && input != null)
            {
                float x = input.GetStick(HandSide.Right).x;
                if (Mathf.Abs(x) > 0.2f)
                    Yaw = Mathf.Repeat(Yaw + x * smoothTurnDegPerSec * dt, 360f);
            }

            // Publish the feet pose for this physics step (hands read it).
            OriginRotation = Quaternion.Euler(0f, Yaw, 0f);
            OriginPosition = Rb.position - Vector3.up * (height * 0.5f);

            IsGrounded = ProbeGround(out _);

            // Read last step's hand state, then reset it. Hands set it again this step.
            bool anyHandHolding = HandHolding;
            HandHolding = false;

            Vector3 v = Rb.linearVelocity;
            if (IsGrounded && !anyHandHolding)
            {
                float k = Mathf.Exp(-groundDrag * dt);
                v.x *= k;
                v.z *= k;
            }

            float speed = v.magnitude;
            if (speed > maxBodySpeed) v *= maxBodySpeed / speed;
            Rb.linearVelocity = v;
        }

        private void LateUpdate()
        {
            // Visual placement uses the interpolated transform so motion stays smooth.
            if (xrOrigin == null) return;
            Vector3 feet = transform.position - Vector3.up * (height * 0.5f);
            xrOrigin.SetPositionAndRotation(feet, Quaternion.Euler(0f, Yaw, 0f));
        }

        private bool ProbeGround(out Vector3 normal)
        {
            normal = Vector3.up;
            float r = radius * 0.9f;
            float distance = height * 0.5f - r + 0.1f;
            if (Physics.SphereCast(Rb.position, r, Vector3.down, out RaycastHit hit, distance,
                                   groundMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.normal.y > 0.5f)
                {
                    normal = hit.normal;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Moves the body and feet to a new spot and releases all grabs.</summary>
        public void Teleport(Vector3 feetPosition, float yaw)
        {
            Vector3 center = feetPosition + Vector3.up * (height * 0.5f);
            Rb.position = center;
            transform.position = center;
            Rb.linearVelocity = Vector3.zero;
            Yaw = yaw;
            Teleported?.Invoke();
        }
    }
}
