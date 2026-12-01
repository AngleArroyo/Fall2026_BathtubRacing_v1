
#if UNITY_EDITOR

using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds the FireTrail prefab with:
/// - Flames
/// - Embers
/// - Glow light
/// - KartFireTrail controller
///
/// Tools > Fire Trail > Build Prefab
/// Tools > Fire Trail > Add To Selected Kart
///
/// The kart faces +Z.
/// Fire particles shoot backward along -Z.
/// </summary>

public static class FireTrailBuilder
{
    // ==========================================
    // FILE PATHS
    // ==========================================

    // Updated to match your actual Unity folders.
    const string Dir =
        "Assets/boostfolder/FireTrail_UnityAsset/Assets/FireTrail";

    const string SheetPath =
        Dir + "/Textures/FireSheet.png";

    const string PrefabPath =
        Dir + "/FireTrail.prefab";

    const string MaterialPath =
        Dir + "/Materials/FireParticle.mat";

    // ==========================================
    // FIND FIRE TEXTURE AUTOMATICALLY
    // ==========================================

    static string FindFireSheetPath()
    {
        // First try the expected location.
        Texture2D texture =
            AssetDatabase.LoadAssetAtPath<Texture2D>(
                SheetPath
            );

        if (texture != null)
        {
            return SheetPath;
        }

        // Search inside the imported texture folder.
        string textureFolder = Dir + "/Textures";

        if (AssetDatabase.IsValidFolder(textureFolder))
        {
            string[] localGuids =
                AssetDatabase.FindAssets(
                    "t:Texture2D",
                    new[] { textureFolder }
                );

            foreach (string guid in localGuids)
            {
                string path =
                    AssetDatabase.GUIDToAssetPath(guid);

                if (IsFireSheet(path))
                {
                    Debug.Log(
                        "Found FireSheet texture at: " + path
                    );

                    return path;
                }
            }
        }

        // Fallback: search the entire project.
        string[] allGuids =
            AssetDatabase.FindAssets("FireSheet t:Texture2D");

        foreach (string guid in allGuids)
        {
            string path =
                AssetDatabase.GUIDToAssetPath(guid);

            if (IsFireSheet(path))
            {
                Debug.Log(
                    "Found FireSheet texture at: " + path
                );

                return path;
            }
        }

        return null;
    }

    static bool IsFireSheet(string path)
    {
        string filename =
            Path.GetFileNameWithoutExtension(path);

        // Accept FireSheet, Fire Sheet,
        // Fire_Sheet, and Fire-Sheet.
        filename = filename
            .Replace(" ", "")
            .Replace("_", "")
            .Replace("-", "")
            .ToLowerInvariant();

        return filename == "firesheet";
    }

    // ==========================================
    // AUTOMATIC PREFAB BUILD
    // ==========================================

    [InitializeOnLoadMethod]
    static void AutoBuild()
    {
        EditorApplication.delayCall += () =>
        {
            string key =
                "FireTrail_AutoBuilt_" +
                Application.dataPath;

            if (EditorPrefs.GetBool(key, false))
                return;

            if (AssetDatabase.LoadAssetAtPath<GameObject>(
                PrefabPath) != null)
            {
                return;
            }

            string texturePath = FindFireSheetPath();

            if (string.IsNullOrEmpty(texturePath))
                return;

            Build();

            // Only mark as built if creation succeeded.
            if (AssetDatabase.LoadAssetAtPath<GameObject>(
                PrefabPath) != null)
            {
                EditorPrefs.SetBool(key, true);
            }
        };
    }

    // ==========================================
    // BUILD FIRE TRAIL PREFAB
    // ==========================================

    [MenuItem("Tools/Fire Trail/Build Prefab")]
    public static void Build()
    {
        string texturePath = FindFireSheetPath();

        if (string.IsNullOrEmpty(texturePath))
        {
            Debug.LogError(
                "FireTrailBuilder: FireSheet texture " +
                "could not be found. Expected: " +
                SheetPath
            );

            return;
        }

        Texture2D tex =
            AssetDatabase.LoadAssetAtPath<Texture2D>(
                texturePath
            );

        if (tex == null)
        {
            Debug.LogError(
                "FireTrailBuilder: Failed to load texture: " +
                texturePath
            );

            return;
        }

        Debug.Log(
            "FireTrailBuilder: Using texture: " +
            texturePath
        );

        // ==========================================
        // CONFIGURE TEXTURE
        // ==========================================

        TextureImporter imp =
            AssetImporter.GetAtPath(texturePath)
            as TextureImporter;

        if (imp != null)
        {
            bool needsUpdate =
                !imp.alphaIsTransparency ||
                imp.mipmapEnabled ||
                imp.wrapMode != TextureWrapMode.Clamp;

            if (needsUpdate)
            {
                imp.alphaIsTransparency = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.mipmapEnabled = false;

                imp.SaveAndReimport();
            }
        }

        // ==========================================
        // CREATE MATERIAL
        // ==========================================

        if (!AssetDatabase.IsValidFolder(Dir))
        {
            Debug.LogError(
                "FireTrailBuilder: Output folder missing: " +
                Dir
            );

            return;
        }

        if (!AssetDatabase.IsValidFolder(Dir + "/Materials"))
        {
            AssetDatabase.CreateFolder(
                Dir,
                "Materials"
            );
        }

        Material mat = GetMaterial(tex);

        if (mat == null)
            return;

        // ==========================================
        // CREATE FIRE TRAIL ROOT
        // ==========================================

        GameObject root = new GameObject("FireTrail");

        // ==========================================
        // MAIN FLAMES
        // ==========================================

        ParticleSystem flames =
            MakeSystem("Flames", root.transform, mat);

        var main = flames.main;

        main.duration = 1f;
        main.loop = true;
        main.playOnAwake = true;

        // Flames remain behind the moving kart.
        main.simulationSpace =
            ParticleSystemSimulationSpace.World;

        main.startLifetime =
            new ParticleSystem.MinMaxCurve(
                0.4f,
                0.8f
            );

        main.startSpeed =
            new ParticleSystem.MinMaxCurve(
                3f,
                5f
            );

        main.startSize =
            new ParticleSystem.MinMaxCurve(
                0.7f,
                1.2f
            );

        main.startRotation =
            new ParticleSystem.MinMaxCurve(
                0f,
                Mathf.PI * 2f
            );

        main.startColor = Color.white;
        main.gravityModifier = -0.15f;
        main.maxParticles = 400;

        // ==========================================
        // FLAME EMISSION
        // ==========================================

        var emission = flames.emission;

        emission.rateOverTime = 60f;

        // ==========================================
        // FLAME SHAPE
        // ==========================================

        var shape = flames.shape;

        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 6f;
        shape.radius = 0.06f;

        // ==========================================
        // FLAME COLOR
        // ==========================================

        var color = flames.colorOverLifetime;

        color.enabled = true;

        color.color =
            new ParticleSystem.MinMaxGradient(
                FireGradient()
            );

        // ==========================================
        // FLAME SIZE
        // ==========================================

        var size = flames.sizeOverLifetime;

        size.enabled = true;

        size.size =
            new ParticleSystem.MinMaxCurve(
                1f,
                new AnimationCurve(
                    new Keyframe(0f, 0.5f),
                    new Keyframe(0.2f, 1f),
                    new Keyframe(1f, 0f)
                )
            );

        // ==========================================
        // FLAME NOISE
        // ==========================================

        var noise = flames.noise;

        noise.enabled = true;
        noise.strength = 0.5f;
        noise.frequency = 1.4f;
        noise.scrollSpeed = 1f;

        // ==========================================
        // FLAME TEXTURE ANIMATION
        // ==========================================

        var sheet = flames.textureSheetAnimation;

        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Grid;

        sheet.numTilesX = 4;
        sheet.numTilesY = 4;

        sheet.animation =
            ParticleSystemAnimationType.WholeSheet;

        sheet.cycleCount = 1;

        sheet.frameOverTime =
            new ParticleSystem.MinMaxCurve(
                1f,
                AnimationCurve.Linear(
                    0f, 0f,
                    1f, 1f
                )
            );

        // ==========================================
        // EMBERS
        // ==========================================

        ParticleSystem embers =
            MakeSystem("Embers", root.transform, mat);

        var emberMain = embers.main;

        emberMain.duration = 1f;
        emberMain.loop = true;
        emberMain.playOnAwake = true;

        emberMain.simulationSpace =
            ParticleSystemSimulationSpace.World;

        emberMain.startLifetime =
            new ParticleSystem.MinMaxCurve(
                0.5f,
                1f
            );

        emberMain.startSpeed =
            new ParticleSystem.MinMaxCurve(
                4f,
                8f
            );

        emberMain.startSize =
            new ParticleSystem.MinMaxCurve(
                0.05f,
                0.1f
            );

        emberMain.startColor =
            new Color(1f, 0.8f, 0.4f, 1f);

        emberMain.gravityModifier = 0.1f;
        emberMain.maxParticles = 150;

        // ==========================================
        // EMBER EMISSION
        // ==========================================

        var emberEmission = embers.emission;

        emberEmission.rateOverTime = 15f;

        // ==========================================
        // EMBER SHAPE
        // ==========================================

        var emberShape = embers.shape;

        emberShape.enabled = true;

        emberShape.shapeType =
            ParticleSystemShapeType.Cone;

        emberShape.angle = 18f;
        emberShape.radius = 0.05f;

        // ==========================================
        // EMBER COLOR
        // ==========================================

        var emberColor = embers.colorOverLifetime;

        emberColor.enabled = true;

        Gradient emberGradient = new Gradient();

        emberGradient.SetKeys(
            new[]
            {
                new GradientColorKey(
                    new Color(1f, 0.9f, 0.5f), 0f),

                new GradientColorKey(
                    new Color(1f, 0.35f, 0.05f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(1f, 0.6f),
                new GradientAlphaKey(0f, 1f)
            }
        );

        emberColor.color =
            new ParticleSystem.MinMaxGradient(
                emberGradient
            );

        // ==========================================
        // EMBER TEXTURE ANIMATION
        // ==========================================

        var emberSheet = embers.textureSheetAnimation;

        emberSheet.enabled = true;
        emberSheet.mode = ParticleSystemAnimationMode.Grid;

        emberSheet.numTilesX = 4;
        emberSheet.numTilesY = 4;

        emberSheet.animation =
            ParticleSystemAnimationType.WholeSheet;

        emberSheet.frameOverTime =
            new ParticleSystem.MinMaxCurve(0f);

        // ==========================================
        // GLOW LIGHT
        // ==========================================

        GameObject lightGO = new GameObject("Glow");

        lightGO.transform.SetParent(
            root.transform,
            false
        );

        lightGO.transform.localPosition =
            new Vector3(0f, 0.1f, -0.5f);

        Light flameLight = lightGO.AddComponent<Light>();

        flameLight.type = LightType.Point;

        flameLight.color =
            new Color(1f, 0.5f, 0.15f);

        flameLight.range = 4f;
        flameLight.intensity = 2.5f;
        flameLight.shadows = LightShadows.None;

        // ==========================================
        // ADD KART FIRE CONTROLLER
        // ==========================================

        KartFireTrail trail =
            root.AddComponent<KartFireTrail>();

        trail.flameLight = flameLight;

        // ==========================================
        // SAVE PREFAB
        // ==========================================

        GameObject savedPrefab = null;

        try
        {
            savedPrefab =
                PrefabUtility.SaveAsPrefabAsset(
                    root,
                    PrefabPath
                );
        }
        finally
        {
            Object.DestroyImmediate(root);
        }

        if (savedPrefab == null)
        {
            Debug.LogError(
                "FireTrailBuilder: Failed to save prefab."
            );

            return;
        }

        AssetDatabase.SaveAssets();

        Selection.activeObject =
            AssetDatabase.LoadAssetAtPath<GameObject>(
                PrefabPath
            );

        Debug.Log(
            "FireTrail prefab created successfully at: " +
            PrefabPath
        );
    }

    // ==========================================
    // ADD FIRE TRAIL TO SELECTED KART
    // ==========================================

    [MenuItem("Tools/Fire Trail/Add To Selected Kart")]
    public static void AddToSelected()
    {
        GameObject prefab =
            AssetDatabase.LoadAssetAtPath<GameObject>(
                PrefabPath
            );

        if (prefab == null)
        {
            Build();

            prefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(
                    PrefabPath
                );
        }

        if (prefab == null)
        {
            Debug.LogError(
                "FireTrailBuilder: FireTrail prefab missing."
            );

            return;
        }

        foreach (GameObject go in Selection.gameObjects)
        {
            if (EditorUtility.IsPersistent(go))
                continue;

            // Avoid attaching duplicate fire trails.
            if (go.GetComponentInChildren<KartFireTrail>(true)
                != null)
            {
                Debug.LogWarning(
                    go.name + " already has a FireTrail."
                );

                continue;
            }

            GameObject instance =
                (GameObject)PrefabUtility.InstantiatePrefab(
                    prefab,
                    go.transform
                );

            instance.transform.localPosition =
                BackOf(go.transform);

            instance.transform.localRotation =
                Quaternion.identity;

            Undo.RegisterCreatedObjectUndo(
                instance,
                "Add Fire Trail"
            );

            Debug.Log(
                "FireTrail added to: " + go.name
            );
        }
    }

    // ==========================================
    // FIND BACK OF KART
    // ==========================================

    static Vector3 BackOf(Transform kart)
    {
        Renderer[] renderers =
            kart.GetComponentsInChildren<Renderer>();

        if (renderers.Length == 0)
        {
            return new Vector3(0f, 0.3f, -1f);
        }

        Vector3 min =
            Vector3.one * float.MaxValue;

        Vector3 max =
            Vector3.one * float.MinValue;

        foreach (Renderer r in renderers)
        {
            Bounds bounds = r.bounds;

            for (int i = 0; i < 8; i++)
            {
                Vector3 corner =
                    bounds.center +
                    Vector3.Scale(
                        bounds.extents,
                        new Vector3(
                            (i & 1) == 0 ? -1 : 1,
                            (i & 2) == 0 ? -1 : 1,
                            (i & 4) == 0 ? -1 : 1
                        )
                    );

                Vector3 localCorner =
                    kart.InverseTransformPoint(corner);

                min = Vector3.Min(min, localCorner);
                max = Vector3.Max(max, localCorner);
            }
        }

        return new Vector3(
            (min.x + max.x) * 0.5f,
            min.y + (max.y - min.y) * 0.3f,
            min.z
        );
    }

    // ==========================================
    // CREATE PARTICLE SYSTEM
    // ==========================================

    static ParticleSystem MakeSystem(
        string name,
        Transform parent,
        Material material)
    {
        GameObject go = new GameObject(name);

        go.transform.SetParent(parent, false);

        // Send the particles behind the kart.
        go.transform.localRotation =
            Quaternion.Euler(0f, 180f, 0f);

        ParticleSystem particles =
            go.AddComponent<ParticleSystem>();

        particles.Stop(
            true,
            ParticleSystemStopBehavior.StopEmittingAndClear
        );

        ParticleSystemRenderer renderer =
            go.GetComponent<ParticleSystemRenderer>();

        renderer.renderMode =
            ParticleSystemRenderMode.Billboard;

        renderer.sharedMaterial = material;

        return particles;
    }

    // ==========================================
    // FIRE COLOR GRADIENT
    // ==========================================

    static Gradient FireGradient()
    {
        Gradient gradient = new Gradient();

        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(
                    new Color(1f, 0.95f, 0.65f), 0f),

                new GradientColorKey(
                    new Color(1f, 0.55f, 0.1f), 0.35f),

                new GradientColorKey(
                    new Color(0.8f, 0.12f, 0.02f), 0.75f),

                new GradientColorKey(
                    new Color(0.15f, 0.03f, 0f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.08f),
                new GradientAlphaKey(0.7f, 0.6f),
                new GradientAlphaKey(0f, 1f)
            }
        );

        return gradient;
    }

    // ==========================================
    // CREATE PARTICLE MATERIAL
    // ==========================================

    static Material GetMaterial(Texture2D texture)
    {
        Material material =
            AssetDatabase.LoadAssetAtPath<Material>(
                MaterialPath
            );

        if (material == null)
        {
            Shader shader =
                Shader.Find("Legacy Shaders/Particles/Additive")
                ?? Shader.Find("Mobile/Particles/Additive")
                ?? Shader.Find(
                    "Universal Render Pipeline/Particles/Unlit"
                );

            if (shader == null)
            {
                Debug.LogError(
                    "FireTrailBuilder: No compatible " +
                    "particle shader found."
                );

                return null;
            }

            material = new Material(shader);

            AssetDatabase.CreateAsset(
                material,
                MaterialPath
            );
        }

        // Always connect the actual FireSheet texture,
        // including when the material already exists.
        if (material.HasProperty("_MainTex"))
        {
            material.SetTexture(
                "_MainTex",
                texture
            );
        }

        if (material.HasProperty("_BaseMap"))
        {
            material.SetTexture(
                "_BaseMap",
                texture
            );
        }

        if (material.HasProperty("_TintColor"))
        {
            material.SetColor(
                "_TintColor",
                new Color(0.5f, 0.5f, 0.5f, 0.5f)
            );
        }

        EditorUtility.SetDirty(material);

        return material;
    }
}

#endif
