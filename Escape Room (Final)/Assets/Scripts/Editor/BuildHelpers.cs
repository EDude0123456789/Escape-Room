using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Shared helpers for the scene builder: materials, primitives, text, particles.
public static class BuildHelpers
{
    public const string MatDir = "Assets/Material/Generated";

    public static void EnsureFolder(string path)
    {
        string[] parts = path.Split('/');
        string cur = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = cur + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(cur, parts[i]);
            cur = next;
        }
    }

    public static T SaveAsset<T>(T obj, string path) where T : Object
    {
        EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
        if (AssetDatabase.LoadAssetAtPath<Object>(path) != null)
            AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(obj, path);
        return obj;
    }

    public static Texture2D Tex(string name)
    {
        return AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/" + name + ".png");
    }

    public static Material Lit(string name, Color color, Texture2D tex = null, Color? emission = null, float smoothness = 0.2f, float metallic = 0f, Vector2? tiling = null)
    {
        Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_Metallic", metallic);
        if (tex != null)
        {
            m.SetTexture("_BaseMap", tex);
            if (tiling.HasValue) m.SetTextureScale("_BaseMap", tiling.Value);
        }
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        return SaveAsset(m, MatDir + "/" + name + ".mat");
    }

    public static Material Transparent(string name, Color color)
    {
        Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Smoothness", 0.9f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetOverrideTag("RenderType", "Transparent");
        return SaveAsset(m, MatDir + "/" + name + ".mat");
    }

    public static Material Unlit(string name, Color color)
    {
        Material m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetColor("_BaseColor", color);
        return SaveAsset(m, MatDir + "/" + name + ".mat");
    }

    public static Material Particle(string name, Texture2D tex, bool additive)
    {
        Material m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", additive ? 2f : 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (!additive) m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetOverrideTag("RenderType", "Transparent");
        return SaveAsset(m, MatDir + "/" + name + ".mat");
    }

    public static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool keepCollider = true)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        g.name = name;
        if (parent) g.transform.SetParent(parent, true);
        g.transform.position = pos;
        g.transform.localScale = scale;
        if (mat) g.GetComponent<Renderer>().sharedMaterial = mat;
        if (!keepCollider) Object.DestroyImmediate(g.GetComponent<Collider>());
        return g;
    }

    public static GameObject Empty(string name, Transform parent, Vector3 pos)
    {
        GameObject g = new GameObject(name);
        if (parent) g.transform.SetParent(parent, true);
        g.transform.position = pos;
        return g;
    }

    public static Light PointLight(string name, Transform parent, Vector3 pos, Color c, float intensity, float range, bool shadows = false)
    {
        GameObject g = Empty(name, parent, pos);
        Light l = g.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = c;
        l.intensity = intensity;
        l.range = range;
        l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        return l;
    }

    // World-space 3D text (legacy TextMesh, no extra packages needed).
    public static TextMesh Text3D(string name, Transform parent, string text, Vector3 pos, Quaternion rot, float charSize, Color color, Material fontMat)
    {
        GameObject g = Empty(name, parent, pos);
        g.transform.rotation = rot;
        TextMesh tm = g.AddComponent<TextMesh>();
        tm.text = text;
        tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tm.fontSize = 64;
        tm.characterSize = charSize;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = color;
        g.GetComponent<MeshRenderer>().sharedMaterial = fontMat != null ? fontMat : tm.font.material;
        return tm;
    }

    public static Material FontMaterial(string name)
    {
        Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Material m = new Material(Shader.Find("Custom/Text3D"));
        m.mainTexture = f.material.mainTexture;
        return SaveAsset(m, MatDir + "/" + name + ".mat");
    }

    public static ParticleSystem Fire(string name, Transform parent, Vector3 pos, float scale, Material mat)
    {
        GameObject g = Empty(name, parent, pos);
        g.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 2f;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f * scale, 1.6f * scale);
        main.startSize = new ParticleSystem.MinMaxCurve(0.35f * scale, 0.8f * scale);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(1f, 0.7f, 0.25f, 1f);
        main.maxParticles = 300;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var em = ps.emission;
        em.rateOverTime = 70f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 8f;
        shape.radius = 0.35f * scale;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.95f, 0.6f), 0f), new GradientColorKey(new Color(1f, 0.55f, 0.1f), 0.35f), new GradientColorKey(new Color(0.8f, 0.15f, 0.05f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.2f));

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.4f;
        noise.frequency = 1.5f;

        ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;

        // Embers: small fast sparks.
        GameObject eg = Empty(name + "_Embers", g.transform, pos);
        eg.transform.localRotation = Quaternion.identity;
        ParticleSystem embers = eg.AddComponent<ParticleSystem>();
        embers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var em2 = embers.main;
        em2.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
        em2.startSpeed = new ParticleSystem.MinMaxCurve(1f * scale, 2.5f * scale);
        em2.startSize = new ParticleSystem.MinMaxCurve(0.03f * scale, 0.07f * scale);
        em2.startColor = new Color(1f, 0.6f, 0.2f);
        em2.simulationSpace = ParticleSystemSimulationSpace.World;
        var e2 = embers.emission;
        e2.rateOverTime = 12f;
        var s2 = embers.shape;
        s2.shapeType = ParticleSystemShapeType.Cone;
        s2.angle = 20f;
        s2.radius = 0.3f * scale;
        var n2 = embers.noise;
        n2.enabled = true;
        n2.strength = 0.8f;
        eg.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;

        ps.Play(true);
        return ps;
    }

    public static ParticleSystem Smoke(string name, Transform parent, Vector3 pos, Material mat)
    {
        GameObject g = Empty(name, parent, pos);
        g.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.duration = 5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 11f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 5f);
        main.startSize = new ParticleSystem.MinMaxCurve(2.5f, 4f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.55f, 0.55f, 0.8f), new Color(0.3f, 0.3f, 0.32f, 0.9f));
        main.maxParticles = 400;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.02f;

        var em = ps.emission;
        em.rateOverTime = 14f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = 0.9f;

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(1.5f, 2.5f);   // wind drift
        vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(0.35f, 0.35f, 0.35f), 0f), new GradientColorKey(new Color(0.75f, 0.75f, 0.75f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.1f), new GradientAlphaKey(0.5f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 3.5f));

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.8f;
        noise.frequency = 0.3f;

        ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.sortMode = ParticleSystemSortMode.Distance;
        return ps;
    }

    public static AnimationClip FirstClip(string fbxPath)
    {
        return AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
    }

    public static Bounds RendererBounds(GameObject g)
    {
        Renderer[] rs = g.GetComponentsInChildren<Renderer>();
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b;
    }
}
