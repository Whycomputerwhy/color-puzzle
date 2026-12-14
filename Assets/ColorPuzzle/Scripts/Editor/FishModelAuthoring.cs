#if UNITY_EDITOR
using ColorPuzzle.Rendering;
using UnityEditor;
using UnityEngine;

namespace ColorPuzzle.Editor
{
    /// <summary>Updates only the shared fish visual, retaining school and variant authoring.</summary>
    public static class FishModelAuthoring
    {
        private const string ModelPath = "Assets/ColorPuzzle/Models/Ocean/Fish.fbx";
        private const string PrefabPath = "Assets/ColorPuzzle/Prefabs/Gameplay/Fish/Underwater Fish.prefab";

        [MenuItem("Color Puzzle/Replace Fish Visual With FBX")]
        private static void Apply()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("Exit Play mode before replacing the shared fish visual.");
                return;
            }

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null) throw new System.InvalidOperationException("Fish.fbx has not imported successfully.");
            GameObject sample = Object.Instantiate(model);
            GameObject fish = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                MeshFilter[] meshes = sample.GetComponentsInChildren<MeshFilter>(true);
                if (meshes.Length != 1 || meshes[0].sharedMesh == null)
                    throw new System.InvalidOperationException("Expected one mesh in Fish.fbx; no prefab changes saved.");

                Transform body = fish.transform.Find("Body");
                if (body == null) throw new System.InvalidOperationException("The shared fish prefab needs its Body visual.");
                MeshFilter source = meshes[0];
                Mesh mesh = source.sharedMesh;
                body.GetComponent<MeshFilter>().sharedMesh = mesh;
                // The FBX carries its export-axis conversion on the mesh transform.
                // Keep that rotation, but normalize its size and remove its exported offset.
                body.localRotation = source.transform.rotation;
                body.localEulerAngles = body.localRotation.eulerAngles;
                body.localScale = source.transform.lossyScale;
                Renderer renderer = body.GetComponent<Renderer>();
                Bounds bounds = renderer.bounds;
                float longestSide = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                if (longestSide <= 0f) throw new System.InvalidOperationException("Fish mesh has empty bounds.");
                body.localScale *= 1.1f / longestSide;
                body.localPosition = Vector3.zero;
                body.localPosition = -fish.transform.InverseTransformVector(renderer.bounds.center - fish.transform.position);
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                renderer.receiveShadows = true;
                if (body.GetComponent<DualViewMaterial>() == null)
                    throw new System.InvalidOperationException("Fish Body must retain its dual-view material setup.");

                foreach (string oldPart in new[] { "Tail", "Top Fin" })
                {
                    Transform part = fish.transform.Find(oldPart);
                    if (part != null) Object.DestroyImmediate(part.gameObject);
                }

                PrefabUtility.SaveAsPrefabAsset(fish, PrefabPath);
                Debug.Log($"FISH FBX REPLACED: mesh={mesh.name}, vertices={mesh.vertexCount}, " +
                          $"size={renderer.bounds.size:F3}, rotation={body.localEulerAngles:F1}. " +
                          "Retained Body material bindings, all four color variants, and school settings.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(fish);
                Object.DestroyImmediate(sample);
            }
            ValidateVariants();
            foreach (FishSchoolController school in Object.FindObjectsByType<FishSchoolController>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
                school.SendMessage("OnValidate", SendMessageOptions.DontRequireReceiver);
        }

        private static void ValidateVariants()
        {
            foreach (string color in new[] { "Blue", "Yellow", "Red", "Green" })
            {
                string path = $"Assets/ColorPuzzle/Prefabs/Gameplay/Fish/Fish {color}.prefab";
                GameObject variant = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    // Discard overrides that belonged to the removed primitive fins.
                    PropertyModification[] overrides = PrefabUtility.GetPropertyModifications(variant);
                    if (overrides != null)
                    {
                        var retained = System.Array.FindAll(overrides, modification => modification.target != null);
                        if (retained.Length != overrides.Length)
                        {
                            PrefabUtility.SetPropertyModifications(variant, retained);
                            PrefabUtility.SaveAsPrefabAsset(variant, path);
                        }
                    }
                    MeshFilter[] filters = variant.GetComponentsInChildren<MeshFilter>(true);
                    if (filters.Length != 1 || AssetDatabase.GetAssetPath(filters[0].sharedMesh) != ModelPath)
                        throw new System.InvalidOperationException($"Fish {color} did not inherit Fish.fbx.");
                    DualViewMaterial visual = filters[0].GetComponent<DualViewMaterial>();
                    Material material = (Material)new SerializedObject(visual).FindProperty("colorMaterials")
                        .GetArrayElementAtIndex(0).objectReferenceValue;
                    if (material == null) throw new System.InvalidOperationException($"Fish {color} lost its color material.");
                    Debug.Log($"FISH FBX VERIFIED: {color}, submeshes={filters[0].sharedMesh.subMeshCount}, color={material.name}");
                }
                finally { PrefabUtility.UnloadPrefabContents(variant); }
            }
        }
    }
}
#endif
