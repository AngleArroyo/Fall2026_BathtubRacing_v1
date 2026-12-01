#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.IO;

/// Builds a ready-to-use Rubber Duck prefab (glossy materials, collider, rigidbody-ready)
/// from RubberDuck.obj. Works in Built-in, URP and HDRP projects.
/// Menu: Tools > Rubber Duck > Build Prefab
public static class RubberDuckBuilder
{
    const string Dir = "Assets/RubberDuck";

    [MenuItem("Tools/Rubber Duck/Build Prefab")]
    public static void Build()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "/RubberDuck.obj");
        if (model == null)
        {
            Debug.LogError("RubberDuck.obj not found in " + Dir);
            return;
        }

        Directory.CreateDirectory(Dir + "/Materials");
        var yellow = MakeMat("Duck_Yellow", new Color(1f, 0.82f, 0.05f), 0.80f);
        var orange = MakeMat("Duck_Orange", new Color(1f, 0.38f, 0.04f), 0.70f);
        var black  = MakeMat("Duck_Black",  new Color(0.02f, 0.02f, 0.02f), 0.95f);

        var root = new GameObject("RubberDuck");
        var visual = (GameObject)PrefabUtility.InstantiatePrefab(model);
        visual.name = "Mesh";
        visual.transform.SetParent(root.transform, false);

        foreach (var r in visual.GetComponentsInChildren<MeshRenderer>())
        {
            switch (r.gameObject.name)
            {
                case "Beak":  r.sharedMaterial = orange; break;
                case "EyeL":
                case "EyeR":  r.sharedMaterial = black;  break;
                default:      r.sharedMaterial = yellow; break;
            }
        }

        // Simple physics-friendly collider around the body.
        var col = root.AddComponent<SphereCollider>();
        col.center = new Vector3(0f, 0.55f, 0f);
        col.radius = 0.62f;

        var path = Dir + "/RubberDuck.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Debug.Log("Rubber Duck prefab created at " + path);
    }

    static Material MakeMat(string name, Color c, float smoothness)
    {
        var path = Dir + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit")
                  ?? Shader.Find("HDRP/Lit")
                  ?? Shader.Find("Standard");
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color"))     m.SetColor("_Color", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
        EditorUtility.SetDirty(m);
        return m;
    }
}

/// Auto-build the prefab the first time the duck model is imported.
public class RubberDuckPostprocessor : AssetPostprocessor
{
    static void OnPostprocessAllAssets(string[] imported, string[] d, string[] m, string[] f)
    {
        foreach (var p in imported)
            if (p == "Assets/RubberDuck/RubberDuck.obj" &&
                !File.Exists("Assets/RubberDuck/RubberDuck.prefab"))
                EditorApplication.delayCall += RubberDuckBuilder.Build;
    }
}
#endif
