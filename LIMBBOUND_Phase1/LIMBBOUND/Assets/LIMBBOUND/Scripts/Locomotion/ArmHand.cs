using System.Collections.Generic;
using UnityEngine;

namespace Limbbound.Locomotion
{
    /// <summary>
    /// One physical hand. Three behaviours:
    ///
    /// FREE: the hand is driven toward the stretched controller target with velocity,
    ///       so it collides with the world and cannot pass through walls.
    ///
    /// GRAB: grip held while touching a grippable surface anchors the hand to that point.
    ///       The body is then pulled toward the anchor, so:
    ///         - pushing the controller into a wall pushes you away from it (push-off),
    ///         - pulling the controller back pulls you toward the wall (climb, slingshot),
    ///         - swinging from a bar emerges from gravity plus the same pull.
    ///
    /// RELEASE: letting go keeps the body's current velocity, which gives momentum jumps.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public class ArmHand : MonoBehaviour
    {
        [Header("Setup")]
        public HandSide side = HandSide.Left;
        public PlayerBody body;

        [Header("Stretchable arm")]
        [Tooltip("Real arm length (shoulder to wrist) in meters before stretching starts.")]
        public float comfortReach = 0.55f;

        [Tooltip("Extra hand travel per meter of real arm movement beyond comfortReach. " +
                 "5 gives about 2x reach at full real extension; 8 gives about 3x.")]
        public float stretchFactor = 5f;

        [Tooltip("Hard cap on reach from the shoulder, in meters.")]
        public float maxReach = 2.5f;

        [Tooltip("Shoulder offset from the head, meters.")]
        public float shoulderLateral = 0.2f;
        public float shoulderDrop = 0.25f;

        [Header("Hand body")]
        public float handRadius = 0.06f;
        public float maxHandSpeed = 40f;

        [Tooltip("Beyond this distance the hand snaps instead of driving (tracking jumps, teleports).")]
        public float snapDistance = 3f;

        [Header("Grab and pull")]
        [Tooltip("Body target speed (m/s) per meter of controller offset from the anchor.")]
        public float pullGain = 6f;

        public float maxPullSpeed = 12f;

        [Tooltip("How quickly the body reaches its target velocity (1/s). Higher is stiffer.")]
        public float pullResponse = 8f;

        [Tooltip("How long a grab survives losing contact (smooths over jitter).")]
        public float releaseGraceTime = 0.08f;

        public bool IsGrabbing { get; private set; }
        public bool IsTouching => contacts.Count > 0;

        /// <summary>Where the controller asks the hand to be (stretched, world space).</summary>
        public Vector3 TargetPosition { get; private set; }

        /// <summary>Shoulder anchor in world space, used by the arm visual.</summary>
        public Vector3 ShoulderPosition { get; private set; }

        /// <summary>Effective reach divided by real reach. 1 means no stretch.</summary>
        public float StretchRatio { get; private set; } = 1f;

        private Rigidbody rb;
        private readonly HashSet<Collider> contacts = new HashSet<Collider>();
        private Vector3 lastContactNormal = Vector3.up;

        private Collider anchorCollider;
        private Vector3 anchorLocal;
        private Vector3 anchorWorld;
        private SurfaceProfile anchorSurface;

        private float noContactTimer;
        private bool forceSnap;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();

            var sphere = GetComponent<SphereCollider>();
            sphere.radius = handRadius;
            sphere.sharedMaterial = new PhysicsMaterial("LimbboundHand")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };

            rb.useGravity = false;
            rb.mass = 0.5f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.constraints = RigidbodyConstraints.FreezeRotation;

            int handLayer = LayerMask.NameToLayer("Hand");
            if (handLayer >= 0) gameObject.layer = handLayer;
            else Debug.LogError("LIMBBOUND: layer 'Hand' is missing. Run LIMBBOUND > Build Locomotion Test Arena.", this);
        }

        private void OnEnable()
        {
            if (body != null) body.Teleported += OnTeleported;
        }

        private void OnDisable()
        {
            if (body != null) body.Teleported -= OnTeleported;
        }

        private void OnTeleported()
        {
            EndGrab();
            forceSnap = true;
        }

        private void OnCollisionEnter(Collision c) => Track(c);
        private void OnCollisionStay(Collision c) => Track(c);
        private void OnCollisionExit(Collision c) => contacts.Remove(c.collider);

        private void Track(Collision c)
        {
            contacts.Add(c.collider);
            if (c.contactCount > 0)
                lastContactNormal = c.GetContact(0).normal; // points from the surface toward this hand
        }

        private void FixedUpdate()
        {
            if (body == null) return;
            float dt = Time.fixedDeltaTime;
            contacts.RemoveWhere(c => c == null);

            var input = VRInputSource.Instance;
            if (input == null || !input.IsTracked(side))
            {
                EndGrab();
                rb.linearVelocity = Vector3.zero;
                return;
            }

            ComputeTargets(input);

            // Grab logic: grip held while touching a surface starts a grab; releasing the grip ends it.
            if (!input.IsGripping(side))
            {
                EndGrab();
            }
            else if (!IsGrabbing && IsTouching)
            {
                TryBeginGrab();
            }

            if (IsGrabbing)
            {
                if (anchorCollider == null)
                {
                    EndGrab();
                }
                else
                {
                    // Follow the surface, so moving platforms carry the grab.
                    anchorWorld = anchorCollider.transform.TransformPoint(anchorLocal);

                    if (IsTouching) noContactTimer = 0f;
                    else
                    {
                        noContactTimer += dt;
                        if (noContactTimer > releaseGraceTime) EndGrab();
                    }
                }
            }

            MoveHand(IsGrabbing ? anchorWorld : TargetPosition);

            if (IsGrabbing) PullBody();
        }

        private void ComputeTargets(VRInputSource input)
        {
            float sign = side == HandSide.Left ? -1f : 1f;
            Vector3 head = input.HeadLocalPosition;

            // Shoulder in tracking space (origin-local). Follows head position, not rotation.
            Vector3 shoulderLocal = new Vector3(head.x + sign * shoulderLateral, head.y - shoulderDrop, head.z);
            Vector3 arm = input.GetHandLocalPosition(side) - shoulderLocal;
            float real = arm.magnitude;

            float effective = real;
            if (real > comfortReach)
                effective = Mathf.Min(comfortReach + (real - comfortReach) * stretchFactor, maxReach);

            StretchRatio = real > 0.0001f ? effective / real : 1f;

            Vector3 localTarget = shoulderLocal + arm * StretchRatio;
            ShoulderPosition = body.OriginPosition + body.OriginRotation * shoulderLocal;
            TargetPosition = body.OriginPosition + body.OriginRotation * localTarget;
        }

        private void TryBeginGrab()
        {
            Collider best = null;
            SurfaceProfile bestSurface = null;

            foreach (var c in contacts)
            {
                if (c == null || c.isTrigger) continue;
                var surface = c.GetComponentInParent<SurfaceProfile>();
                if (surface != null && !surface.grippable) continue;
                best = c;
                bestSurface = surface;
                break;
            }

            if (best == null) return;

            IsGrabbing = true;
            anchorCollider = best;
            anchorLocal = best.transform.InverseTransformPoint(rb.position);
            anchorWorld = rb.position;
            anchorSurface = bestSurface;
            noContactTimer = 0f;
        }

        private void EndGrab()
        {
            if (!IsGrabbing) return;
            IsGrabbing = false;

            // Bouncy surfaces push you off on release.
            if (anchorSurface != null && anchorSurface.releaseBoost > 0f)
                body.Rb.AddForce(lastContactNormal * anchorSurface.releaseBoost, ForceMode.VelocityChange);

            anchorCollider = null;
            anchorSurface = null;
        }

        private void MoveHand(Vector3 target)
        {
            Vector3 pos = rb.position;

            if (forceSnap || Vector3.Distance(pos, target) > snapDistance)
            {
                forceSnap = false;
                rb.position = target;
                rb.linearVelocity = Vector3.zero;
                return;
            }

            Vector3 v = (target - pos) / Time.fixedDeltaTime;
            if (v.sqrMagnitude > maxHandSpeed * maxHandSpeed)
                v = v.normalized * maxHandSpeed;
            rb.linearVelocity = v;
        }

        private void PullBody()
        {
            body.HandHolding = true;

            // How far the controller has moved past (or short of) its anchor.
            // Push past the wall: error points away from it, so the body moves away.
            // Pull back toward you: error points at the wall, so the body moves toward it.
            Vector3 error = anchorWorld - TargetPosition;

            float strength = anchorSurface != null ? anchorSurface.grabStrength : 1f;
            Vector3 desiredVelocity = Vector3.ClampMagnitude(error * (pullGain * strength), maxPullSpeed);
            Vector3 accel = (desiredVelocity - body.Rb.linearVelocity) * pullResponse;
            body.Rb.AddForce(accel, ForceMode.Acceleration);
        }
    }
}
