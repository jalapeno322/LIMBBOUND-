using Limbbound.Debugging;
using Limbbound.Locomotion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Limbbound.EditorTools
{
    /// <summary>
    /// Menu: LIMBBOUND > Build Locomotion Test Arena.
    /// Creates the PlayerBody layer and the Hand layer if missing, builds a test arena,
    /// and creates the player with both hands wired up. Re-running replaces the previous build.
    /// Requires an XR Origin root in the scene.
    /// </summary>
    public static class LocomotionTestArenaBuilder
    {
        private const string ArenaName = "LIMBBOUND_TestArena";
        private const string PlayerName = "LIMBBOUND_Player";
        private const string LeftName = "LIMBBOUND_LeftHand";
        private const string RightName = "LIMBBOUND_RightHand";

        [MenuItem("LIMBBOUND/Build Locomotion Test Arena")]
        public static void Build()
        {
            EnsureLayer("PlayerBody");
            EnsureLayer("Hand");

            DestroyIfExists(ArenaName);
            DestroyIfExists(PlayerName);
            DestroyIfExists(LeftName);
            DestroyIfExists(RightName);

            var arena = new GameObject(ArenaName).transform;
            BuildArena(arena);

            PlayerBody body = BuildPlayer();

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Selection.activeGameObject = body.gameObject;
            Debug.Log("LIMBBOUND: test arena built. Enter Play mode, or build to Quest 3S.");
        }

        private static void BuildArena(Transform parent)
        {
            // Shell
            Box(parent, "Floor", new Vector3(0f, -0.5f, 0f), new Vector3(60f, 1f, 60f));
            Box(parent, "Ceiling", new Vector3(0f, 7f, 0f), new Vector3(60f, 1f, 60f));
            Box(parent, "Wall_N", new Vector3(0f, 3.5f, 30f), new Vector3(60f, 7f, 1f));
            Box(parent, "Wall_S", new Vector3(0f, 3.5f, -30f), new Vector3(60f, 7f, 1f));
            Box(parent, "Wall_E", new Vector3(30f, 3.5f, 0f), new Vector3(1f, 7f, 60f));
            Box(parent, "Wall_W", new Vector3(-30f, 3.5f, 0f), new Vector3(1f, 7f, 60f));

            // Climbable wall: grippable, slightly stronger pull
            Box(parent, "Climbable_Wall", new Vector3(8f, 3f, 0f), new Vector3(1f, 6f, 10f))
                .AddComponent<SurfaceProfile>().grabStrength = 1.2f;

            // Pillar to grab and orbit
            Box(parent, "Pillar", new Vector3(4f, 2f, -6f), new Vector3(1f, 4f, 1f));

            // Swing bar hanging from the ceiling area
            Box(parent, "Swing_Bar", new Vector3(0f, 4f, 10f), new Vector3(8f, 0.3f, 0.3f));

            // Ice pad: cannot be gripped, so you can only stand and slide
            Box(parent, "Ice_Pad", new Vector3(-8f, 1.2f, 4f), new Vector3(4f, 0.4f, 4f))
                .AddComponent<SurfaceProfile>().grippable = false;

            // Bounce pad: releasing a grip here launches you away
            Box(parent, "Bounce_Pad", new Vector3(0f, 1.0f, -12f), new Vector3(3f, 0.4f, 3f))
                .AddComponent<SurfaceProfile>().releaseBoost = 6f;

            // Ramp
            Box(parent, "Ramp", new Vector3(-8f, 0.6f, -6f), new Vector3(5f, 0.4f, 8f), new Vector3(-12f, 0f, 0f));
        }

        private static PlayerBody BuildPlayer()
        {
            var go = new GameObject(PlayerName);
            go.transform.position = new Vector3(0f, 0.9f, 0f);

            go.AddComponent<Rigidbody>();
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.height = 1.8f;
            capsule.radius = 0.25f;
            capsule.center = Vector3.zero;

            var body = go.AddComponent<PlayerBody>();
            body.xrOrigin = FindXROrigin();

            go.AddComponent<VRInputSource>();

            var left = CreateHand(LeftName, HandSide.Left, body);
            var right = CreateHand(RightName, HandSide.Right, body);

            var hud = go.AddComponent<LocomotionDebugHUD>();
            hud.body = body;
            hud.leftHand = left;
            hud.rightHand = right;

            return body;
        }

        private static ArmHand CreateHand(string name, HandSide side, PlayerBody body)
        {
            var go = new GameObject(name);
            float x = side == HandSide.Left ? -0.3f : 0.3f;
            go.transform.position = new Vector3(x, 1.2f, 0.3f);

            go.AddComponent<Rigidbody>();
            go.AddComponent<SphereCollider>();

            var hand = go.AddComponent<ArmHand>();
            hand.side = side;
            hand.body = body;

            // Visual only: the physics collider lives on the parent.
            var visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            visual.name = "Visual";
            visual.transform.SetParent(go.transform, false);
            visual.transform.localScale = Vector3.one * 0.12f;
            Object.DestroyImmediate(visual.GetComponent<Collider>());

            var stretchGo = new GameObject(name + "_StretchLine");
            var stretch = stretchGo.AddComponent<ArmStretchVisual>();
            stretch.hand = hand;

            return hand;
        }

        private static GameObject Box(Transform parent, string name, Vector3 position, Vector3 scale, Vector3 eulerAngles = default)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = scale;
            go.transform.eulerAngles = eulerAngles;
            return go;
        }

        private static Transform FindXROrigin()
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (t.parent != null) continue;
                if (t.name.Contains("XR Origin") || t.name.Contains("OVRCameraRig"))
                    return t;
            }

            Debug.LogWarning("LIMBBOUND: no XR Origin root found in the scene. Add one, " +
                             "then drag it into PlayerBody > Xr Origin.");
            return null;
        }

        private static void DestroyIfExists(string name)
        {
            var existing = GameObject.Find(name);
            if (existing != null) Object.DestroyImmediate(existing);
        }

        private static void EnsureLayer(string layerName)
        {
            if (LayerMask.NameToLayer(layerName) != -1) return;

            var tagManager = new SerializedObject(
                AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");

            // Layers 0-7 are built in. User layers start at 8.
            for (int i = 8; i < layers.arraySize; i++)
            {
                SerializedProperty element = layers.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(element.stringValue))
                {
                    element.stringValue = layerName;
                    tagManager.ApplyModifiedProperties();
                    Debug.Log($"LIMBBOUND: created layer '{layerName}' at slot {i}.");
                    return;
                }
            }

            Debug.LogError($"LIMBBOUND: no free layer slot for '{layerName}'. Add it manually in Tags and Layers.");
        }
    }
}
