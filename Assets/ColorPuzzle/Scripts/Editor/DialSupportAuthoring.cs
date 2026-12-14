#if UNITY_EDITOR
using ColorPuzzle.Rendering;
using UnityEditor;
using UnityEngine;

namespace ColorPuzzle.Editor
{
    /// <summary>Authors supports into stage prefabs without regenerating their puzzle layout.</summary>
    public static class DialSupportAuthoring
    {
        private const string Folder = "Assets/ColorPuzzle/Prefabs/Level/CampaignStages/";
        private const float Diameter = 1.4f;
        private const float NumberRadius = 0.60f;

        [MenuItem("Color Puzzle/Author Dial Supports")]
        private static void Apply()
        {
            if (EditorApplication.isPlaying) return;
            GameObject third = PrefabUtility.LoadPrefabContents(Folder + "OceanStage03.prefab");
            Vector3 referenceScale;
            try
            {
                NumberDial[] dials = third.GetComponentsInChildren<NumberDial>(true);
                if (dials.Length != 4) throw new System.InvalidOperationException("Puzzle 3 must contain four dials.");
                referenceScale = dials[0].transform.lossyScale;
                foreach (NumberDial dial in dials) AddSupport(dial);
                PrefabUtility.SaveAsPrefabAsset(third, Folder + "OceanStage03.prefab");
            }
            finally { PrefabUtility.UnloadPrefabContents(third); }

            GameObject fourth = PrefabUtility.LoadPrefabContents(Folder + "OceanStage04.prefab");
            try
            {
                NumberDial[] dials = fourth.GetComponentsInChildren<NumberDial>(true);
                if (dials.Length != 4) throw new System.InvalidOperationException("Puzzle 4 must contain four dials.");
                foreach (NumberDial dial in dials)
                {
                    FinalDialKeySlot[] slots = dial.GetComponentsInChildren<FinalDialKeySlot>(true);
                    Vector3[] positions = new Vector3[slots.Length], scales = new Vector3[slots.Length];
                    Quaternion[] rotations = new Quaternion[slots.Length];
                    for (int i = 0; i < slots.Length; i++)
                    {
                        positions[i] = slots[i].transform.position;
                        rotations[i] = slots[i].transform.rotation;
                        scales[i] = slots[i].transform.lossyScale;
                    }
                    Vector3 current = dial.transform.lossyScale;
                    dial.transform.localScale = Vector3.Scale(dial.transform.localScale,
                        new Vector3(referenceScale.x / current.x, referenceScale.y / current.y, referenceScale.z / current.z));
                    for (int i = 0; i < slots.Length; i++)
                    {
                        Transform slot = slots[i].transform;
                        slot.SetPositionAndRotation(positions[i], rotations[i]);
                        Vector3 parentScale = slot.parent.lossyScale;
                        slot.localScale = new Vector3(scales[i].x / parentScale.x, scales[i].y / parentScale.y, scales[i].z / parentScale.z);
                    }
                    AddSupport(dial);
                }
                PrefabUtility.SaveAsPrefabAsset(fourth, Folder + "OceanStage04.prefab");
            }
            finally { PrefabUtility.UnloadPrefabContents(fourth); }
            AssetDatabase.SaveAssets();
            Debug.Log("DIAL SUPPORTS COMPLETE: eight tilted cylinder bases; number radius 0.60; Puzzle 4 dial scale matches Puzzle 3; slot world transforms retained.");
        }

        private static void AddSupport(NumberDial dial)
        {
            Transform root = dial.transform;
            foreach (TextMesh label in dial.GetComponentsInChildren<TextMesh>(true))
            {
                if (label.transform.parent != root || !label.name.StartsWith("Number ")) continue;
                Vector3 p = label.transform.localPosition;
                Vector2 xy = new Vector2(p.x, p.y).normalized * NumberRadius;
                label.transform.localPosition = new Vector3(xy.x, xy.y, p.z);
            }
            Transform ring = root.Find("Number Ring");
            if (ring == null) throw new System.InvalidOperationException("Missing Number Ring on " + dial.name);
            Transform previous = root.Find("Grounded Cylinder Base");
            if (previous != null) Object.DestroyImmediate(previous.gameObject);
            GameObject support = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            support.name = "Grounded Cylinder Base";
            support.transform.SetParent(root, false);
            // Imported dial assemblies can reverse the local Z axis. Extend
            // along whichever side of that same tilted axis points downward.
            float scale = Mathf.Abs(root.lossyScale.z);
            float extensionSign = root.forward.y > 0f ? -1f : 1f;
            float down = Mathf.Abs(root.forward.y);
            float radialVerticalExtent = Diameter * Mathf.Abs(root.lossyScale.x) * 0.5f *
                Mathf.Sqrt(Mathf.Max(0f, 1f - down * down));
            float worldDepth = down > 0.05f
                ? Mathf.Max(2f, (root.position.y + radialVerticalExtent + 0.3f) / down) : 4f;
            float depth = worldDepth / Mathf.Max(0.001f, scale);
            support.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            float faceZ = extensionSign < 0f ? -0.18f : -0.145f;
            support.transform.localPosition = new Vector3(0f, 0f, faceZ + extensionSign * depth * 0.5f);
            support.transform.localScale = new Vector3(Diameter, depth * 0.5f, Diameter);
            Object.DestroyImmediate(support.GetComponent<Collider>());
            support.AddComponent<MeshCollider>().sharedMesh = support.GetComponent<MeshFilter>().sharedMesh;
            Renderer source = ring.GetComponent<Renderer>();
            Renderer target = support.GetComponent<Renderer>();
            Material[] mono = source.sharedMaterials, color = mono;
            DualViewMaterial sourceView = ring.GetComponent<DualViewMaterial>();
            if (sourceView != null)
            {
                SerializedProperty colors = new SerializedObject(sourceView).FindProperty("colorMaterials");
                if (colors.arraySize > 0)
                {
                    color = new Material[colors.arraySize];
                    for (int i = 0; i < color.Length; i++) color[i] = (Material)colors.GetArrayElementAtIndex(i).objectReferenceValue;
                }
            }
            target.sharedMaterials = mono;
            support.AddComponent<DualViewMaterial>().ConfigureMaterialSets(mono, color);
            Debug.Log($"DIAL SUPPORT {dial.name}: position={root.position:F3}, axis={root.forward:F3}, world diameter={Diameter * Mathf.Abs(root.lossyScale.x):F3}, bottom={target.bounds.min.y:F3}");
        }
    }
}
#endif
