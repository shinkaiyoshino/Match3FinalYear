using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Tools > Match3 > Setup Xmas Polish
// Creates (only when missing, so your own edits are never overwritten):
//   - config assets      Assets/ScriptableObjects/Config/Match3Config / Match3VfxConfig / Match3AudioConfig
//   - FX materials        Assets/FX/Materials/Match3/
//   - VFX prefabs         Assets/FX/Prefabs/Match3/  (FxPlayer on the root; edit freely)
//   - GemPrefab additions GemView + "overlay" / "frame" children
//   - scene objects       "Snowfall (background)", "UI-target-reached-banner", config links on GameMaster
// Run it again any time: it only fills what is empty. Delete an asset / object to have it rebuilt.
public static class Match3XmasSetup
{
    const string ScenePath = "Assets/Scenes/Match3Gem.unity";
    const string ConfigFolder = "Assets/ScriptableObjects/Config";
    const string FxTexFolder = "Assets/Textures/XmasFX";
    const string FxMatFolder = "Assets/FX/Materials/Match3";
    const string FxPrefabFolder = "Assets/FX/Prefabs/Match3";
    const string GemPrefabPath = "Assets/Prefabs/GemPrefab.prefab";
    const string SfxFolder = "Assets/SFX/Xmas";
    const int FxSortingOrder = 10;

    [MenuItem("Tools/Match3/Setup Xmas Polish")]
    public static void Run()
    {
        FixTextureImports();
        SetPanelBorder();
        AssetDatabase.Refresh();

        var config = LoadOrCreate<Match3Config>($"{ConfigFolder}/Match3Config.asset");
        var vfx = LoadOrCreate<Match3VfxConfig>($"{ConfigFolder}/Match3VfxConfig.asset");
        var audio = LoadOrCreate<Match3AudioConfig>($"{ConfigFolder}/Match3AudioConfig.asset");

        BuildMaterials();
        FillVfxConfig(vfx);
        FillAudioConfig(audio);
        SetupGemPrefab();
        SetupScene(config, vfx, audio);

        AssetDatabase.SaveAssets();
        Debug.Log("Match3XmasSetup: done.");
    }

    // Batch entry: Unity.exe -batchmode -executeMethod Match3XmasSetup.RunBatch -quit
    public static void RunBatch()
    {
        try { Run(); }
        catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    //------------------------------------------------------------------
    // Assets
    //------------------------------------------------------------------
    static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null)
            return asset;
        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder))
            return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }

    static void FixTextureImports()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { FxTexFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null || importer.textureType == TextureImporterType.Sprite)
                continue;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.GetSourceTextureWidthAndHeight(out int w, out int h);
            importer.spritePixelsPerUnit = Mathf.Max(w, h);
            importer.SaveAndReimport();
        }
    }

    static void SetPanelBorder()
    {
        string path = $"{FxTexFolder}/board_panel.png";
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null || importer.spriteBorder != Vector4.zero)
            return;
        importer.spriteBorder = new Vector4(48, 48, 48, 48);
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect; // needed for Sliced draw mode
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
    }

    static Sprite Tex(string file) => AssetDatabase.LoadAssetAtPath<Sprite>($"{FxTexFolder}/{file}");
    static Texture2D Tex2D(string file) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{FxTexFolder}/{file}");

    static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{FxMatFolder}/{name}.mat");

    static void BuildMaterials()
    {
        EnsureFolder(FxMatFolder);
        CreateMat("M_FxSparkle_Additive", "Legacy Shaders/Particles/Additive", Tex2D("fx_sparkle.png"));
        CreateMat("M_FxGlow_Additive", "Legacy Shaders/Particles/Additive", Tex2D("fx_soft_glow.png"));
        CreateMat("M_FxPuff", "Legacy Shaders/Particles/Alpha Blended", Tex2D("fx_snow_puff.png"));
        CreateMat("M_FxSnowflake", "Legacy Shaders/Particles/Alpha Blended", Tex2D("fx_snowflake.png"));
        CreateMat("M_Snowfall", "Legacy Shaders/Particles/Alpha Blended", Tex2D("fx_snow_sheet.png"));
        CreateMat("M_FxShard", "Legacy Shaders/Particles/Alpha Blended", Tex2D("fx_shard.png"));
        CreateMat("M_SpriteAdditive", "Legacy Shaders/Particles/Additive", null); // sprites bring their own texture
    }

    static void CreateMat(string name, string shaderName, Texture2D tex)
    {
        string path = $"{FxMatFolder}/{name}.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
            return;
        Shader shader = Shader.Find(shaderName) ?? Shader.Find("Sprites/Default");
        var mat = new Material(shader) { mainTexture = tex };
        // Legacy particle shaders double the tint. 0.5 grey is neutral in Gamma space; in Linear space the colour is
        // converted first, so use the grey that becomes 0.5 after conversion (else every effect renders ~43% dark).
        if (mat.HasProperty("_TintColor"))
        {
            float grey = PlayerSettings.colorSpace == ColorSpace.Linear ? 0.7354f : 0.5f;
            mat.SetColor("_TintColor", new Color(grey, grey, grey, 0.5f));
        }
        AssetDatabase.CreateAsset(mat, path);
    }

    //------------------------------------------------------------------
    // VFX config + prefabs
    //------------------------------------------------------------------
    static void FillVfxConfig(Match3VfxConfig vfx)
    {
        if (vfx.lineHorizontalOverlay == null) vfx.lineHorizontalOverlay = Tex("special_line_h.png");
        if (vfx.lineVerticalOverlay == null) vfx.lineVerticalOverlay = Tex("special_line_v.png");
        if (vfx.squareBombOverlay == null) vfx.squareBombOverlay = Tex("special_bomb.png");
        if (vfx.seekerOverlay == null) vfx.seekerOverlay = Tex("special_seeker.png");
        if (vfx.colorBombSprite == null) vfx.colorBombSprite = Tex("special_colorbomb.png");
        if (vfx.selectionFrame == null) vfx.selectionFrame = Tex("fx_soft_frame.png");
        if (vfx.boardPanel == null) vfx.boardPanel = Tex("board_panel.png");

        EnsureFolder(FxPrefabFolder);
        if (vfx.matchBurst == null) vfx.matchBurst = BuildMatchBurst();
        if (vfx.specialCreated == null) vfx.specialCreated = BuildSpecialCreated();
        if (vfx.lineBeam == null) vfx.lineBeam = BuildBeam("VFX_LineBeam", 0.55f, true, 0.6f);
        if (vfx.colorRay == null) vfx.colorRay = BuildBeam("VFX_ColorRay", 0.22f, true, 0.6f);
        if (vfx.lineHead == null) vfx.lineHead = BuildLineHead();
        if (vfx.squareBlast == null) vfx.squareBlast = BuildSquareBlast();
        if (vfx.colorBurst == null) vfx.colorBurst = BuildColorBurst();
        if (vfx.seekerProjectile == null) vfx.seekerProjectile = BuildSeekerProjectile();
        if (vfx.comboFlash == null) vfx.comboFlash = BuildComboFlash();
        if (vfx.scorePopup == null) vfx.scorePopup = BuildScorePopup();
        FixPrefabTextMaterial(vfx.scorePopup);
        EditorUtility.SetDirty(vfx);
    }

    static GameObject SavePrefab(GameObject root, string name)
    {
        string path = $"{FxPrefabFolder}/{name}.prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null)
        {
            Object.DestroyImmediate(root);
            return existing;
        }
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static GameObject NewFxRoot(string name, out FxPlayer fx)
    {
        var root = new GameObject(name);
        fx = root.AddComponent<FxPlayer>();
        return root;
    }

    static SpriteRenderer AddSprite(Transform parent, string name, Sprite sprite, float scale, Color color, int orderOffset = 0)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = FxSortingOrder + orderOffset;
        return sr;
    }

    static ParticleSystem AddParticles(Transform parent, string name, Material mat, int orderOffset, System.Action<ParticleSystem> configure)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 1f;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = 100;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.2f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(FadeGradient(0.1f, 0.6f));
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = mat;
        renderer.sortingOrder = FxSortingOrder + orderOffset;
        configure?.Invoke(ps);
        return ps;
    }

    // alpha: quick fade in, hold, fade out from 'fadeOutStart'
    static Gradient FadeGradient(float fadeIn, float fadeOutStart)
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeIn), new GradientAlphaKey(1f, fadeOutStart), new GradientAlphaKey(0f, 1f) });
        return g;
    }

    static void Burst(ParticleSystem ps, int count)
    {
        var emission = ps.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
    }

    static void SetFx(FxPlayer fx, float lifetime, float fadeIn, float hold, float fadeOut, float startScale, float endScale, bool stretch = false, bool fromStart = false, float tint = 0.75f)
    {
        var so = new SerializedObject(fx);
        so.FindProperty("m_lifetime").floatValue = lifetime;
        so.FindProperty("m_fadeIn").floatValue = fadeIn;
        so.FindProperty("m_hold").floatValue = hold;
        so.FindProperty("m_fadeOut").floatValue = fadeOut;
        so.FindProperty("m_startScale").floatValue = startScale;
        so.FindProperty("m_endScale").floatValue = endScale;
        so.FindProperty("m_stretchAlongX").boolValue = stretch;
        so.FindProperty("m_stretchFromStart").boolValue = fromStart;
        so.FindProperty("m_tintAmount").floatValue = tint;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---- sprite / particle helpers for the richer VFX ----
    static SpriteRenderer AddFxSprite(Transform parent, string name, string tex, float scale, Color color, int orderOffset, bool additive,
                                      float delay, float fadeIn, float hold, float fadeOut, float startScale, float endScale,
                                      bool tint = true, float spin = 0f, DG.Tweening.Ease ease = DG.Tweening.Ease.OutCubic)
    {
        var sr = AddSprite(parent, name, Tex(tex), scale, color, orderOffset);
        if (additive) sr.sharedMaterial = Mat("M_SpriteAdditive");
        var a = sr.gameObject.AddComponent<FxSpriteAnim>();
        a.delay = delay; a.fadeIn = fadeIn; a.hold = hold; a.fadeOut = fadeOut;
        a.startScale = startScale; a.endScale = endScale; a.tint = tint; a.spin = spin; a.scaleEase = ease;
        return sr;
    }

    static ParticleSystem Sparkles(Transform parent, int count, float speedMin, float speedMax, float sizeMin, float sizeMax, float life = 0.7f, int order = 3)
    {
        return AddParticles(parent, "sparkles", Mat("M_FxSparkle_Additive"), order, ps =>
        {
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var limit = ps.limitVelocityOverLifetime; limit.enabled = true; limit.dampen = 0.18f; limit.limit = 0.4f;
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 1f, 1, 0.2f));
            Burst(ps, count);
        });
    }

    // gem-coloured chips flying out with gravity and spin
    static ParticleSystem Shards(Transform parent, int count, float speedMin, float speedMax, float sizeMin, float sizeMax)
    {
        return AddParticles(parent, "shards", Mat("M_FxShard"), 2, ps =>
        {
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.55f;
            var rol = ps.rotationOverLifetime; rol.enabled = true; rol.z = new ParticleSystem.MinMaxCurve(-8f, 8f);
            var col = ps.colorOverLifetime; col.enabled = true; col.color = new ParticleSystem.MinMaxGradient(FadeGradient(0.02f, 0.7f));
            var shape = ps.shape; shape.radius = 0.15f;
            Burst(ps, count);
        });
    }

    static void SetUntinted(FxPlayer fx, params ParticleSystem[] systems)
    {
        var so = new SerializedObject(fx);
        var p = so.FindProperty("m_untintedParticles");
        p.arraySize = systems.Length;
        for (int i = 0; i < systems.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = systems[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static readonly Color White = Color.white;

    static GameObject BuildMatchBurst()
    {
        var root = NewFxRoot("VFX_MatchBurst", out var fx);
        AddFxSprite(root.transform, "glow", "fx_soft_glow.png", 1.5f, new Color(1, 1, 1, 0.6f), 0, true, 0f, 0.05f, 0.05f, 0.4f, 0.6f, 1.5f);
        AddFxSprite(root.transform, "flash", "fx_soft_glow.png", 1.0f, new Color(1, 1, 1, 0.95f), 1, true, 0f, 0.03f, 0.02f, 0.16f, 0.7f, 1.4f, tint: false);
        AddFxSprite(root.transform, "ring", "fx_ring.png", 1.0f, new Color(1, 1, 1, 0.9f), 2, true, 0f, 0.03f, 0f, 0.3f, 0.3f, 1.6f);
        Sparkles(root.transform, 7, 1.6f, 3.2f, 0.12f, 0.24f, 0.6f);
        Shards(root.transform, 6, 2.0f, 3.6f, 0.13f, 0.24f);
        SetFx(fx, 1.2f, 0.05f, 0.05f, 0.35f, 0.6f, 1.3f, tint: 0.85f);
        return SavePrefab(root, "VFX_MatchBurst");
    }

    static GameObject BuildSpecialCreated()
    {
        var root = NewFxRoot("VFX_SpecialCreated", out var fx);
        AddFxSprite(root.transform, "glow", "fx_soft_glow.png", 2.0f, new Color(1, 0.97f, 0.85f, 0.75f), 0, true, 0f, 0.08f, 0.15f, 0.5f, 0.5f, 1.4f);
        AddFxSprite(root.transform, "flash", "fx_soft_glow.png", 1.4f, White, 1, true, 0.1f, 0.04f, 0.04f, 0.2f, 0.6f, 1.5f, tint: false);
        AddFxSprite(root.transform, "ring A", "fx_ring.png", 1.3f, new Color(1, 1, 1, 0.9f), 2, true, 0f, 0.05f, 0f, 0.35f, 1.6f, 0.5f, ease: DG.Tweening.Ease.InCubic);
        AddFxSprite(root.transform, "ring B", "fx_ring.png", 1.0f, new Color(1, 1, 1, 0.8f), 2, true, 0.12f, 0.04f, 0f, 0.4f, 0.4f, 2.0f);
        AddFxSprite(root.transform, "star", "fx_sparkle.png", 1.3f, White, 3, true, 0.08f, 0.06f, 0.1f, 0.3f, 0.3f, 1.2f, tint: false, spin: 90f);
        var swirl = Sparkles(root.transform, 14, 0.2f, 0.5f, 0.12f, 0.24f, 0.8f);
        var shape = swirl.shape; shape.radius = 0.75f; shape.radiusThickness = 0f;
        var vol = swirl.velocityOverLifetime; vol.enabled = true; vol.orbitalZ = new ParticleSystem.MinMaxCurve(4f); vol.radial = new ParticleSystem.MinMaxCurve(-1.0f);
        SetFx(fx, 1.4f, 0.08f, 0.1f, 0.45f, 0.4f, 1.4f, tint: 0.55f);
        return SavePrefab(root, "VFX_SpecialCreated");
    }

    static GameObject BuildBeam(string name, float thickness, bool fromStart, float tint)
    {
        var root = NewFxRoot(name, out var fx);
        var beam = AddSprite(root.transform, "beam", Tex("fx_beam.png"), 1f, new Color(1, 1, 1, 0.9f));
        beam.sharedMaterial = Mat("M_SpriteAdditive");
        beam.transform.localScale = new Vector3(1f, thickness * 8f, 1f); // sprite is 1 x 0.125 units
        var core = AddSprite(root.transform, "core", Tex("fx_beam.png"), 1f, White, 1);
        core.sharedMaterial = Mat("M_SpriteAdditive");
        core.transform.localScale = new Vector3(1f, thickness * 2.6f, 1f);
        var sparkles = AddParticles(root.transform, "sparkles", Mat("M_FxSparkle_Additive"), 2, ps =>
        {
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.22f);
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(1f, 0.2f, 0.01f);
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 1f, 1, 0.1f));
            Burst(ps, fromStart ? 8 : 22);
        });
        SetFx(fx, 1.0f, 0.05f, 0.14f, 0.35f, 0.8f, 1.15f, stretch: true, fromStart: fromStart, tint: tint);
        return SavePrefab(root, name);
    }

    static GameObject BuildLineHead()
    {
        var root = NewFxRoot("VFX_LineHead", out var fx);
        AddSprite(root.transform, "glow", Tex("fx_soft_glow.png"), 1.5f, new Color(1, 1, 1, 0.85f)).sharedMaterial = Mat("M_SpriteAdditive");
        var star = AddSprite(root.transform, "star", Tex("fx_sparkle.png"), 1.1f, White, 1);
        star.sharedMaterial = Mat("M_SpriteAdditive");
        var trail = AddParticles(root.transform, "trail", Mat("M_FxSparkle_Additive"), 0, ps =>
        {
            var main = ps.main;
            main.loop = true; main.duration = 2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.3f);
            var emission = ps.emission; emission.rateOverDistance = 1.4f;
            var shape = ps.shape; shape.radius = 0.1f;
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 1f, 1, 0f));
        });
        SetFx(fx, 0f, 0.04f, 0f, 0.18f, 0.6f, 1f, tint: 0.6f);
        var so = new SerializedObject(fx); so.FindProperty("m_emitDuration").floatValue = 0f; so.ApplyModifiedPropertiesWithoutUndo();
        return SavePrefab(root, "VFX_LineHead");
    }

    static GameObject BuildSquareBlast()
    {
        var root = NewFxRoot("VFX_SquareBlast", out var fx);
        AddFxSprite(root.transform, "glow", "fx_soft_glow.png", 2.2f, new Color(1, 0.95f, 0.85f, 0.7f), 0, true, 0f, 0.05f, 0.1f, 0.55f, 0.4f, 1.3f);
        AddFxSprite(root.transform, "flash", "fx_soft_glow.png", 1.8f, White, 1, true, 0f, 0.03f, 0.03f, 0.2f, 0.5f, 1.3f, tint: false);
        AddFxSprite(root.transform, "shockwave", "fx_ring.png", 1.0f, new Color(1, 1, 1, 0.95f), 2, true, 0f, 0.03f, 0f, 0.38f, 0.3f, 3.0f, ease: DG.Tweening.Ease.OutQuart);
        AddFxSprite(root.transform, "shockwave 2", "fx_ring.png", 1.0f, new Color(1, 1, 1, 0.6f), 2, true, 0.08f, 0.04f, 0f, 0.4f, 0.3f, 2.2f, ease: DG.Tweening.Ease.OutQuart);
        var powder = AddParticles(root.transform, "snow powder", Mat("M_FxPuff"), 0, ps =>
        {
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startColor = new Color(1f, 1f, 1f, 0.8f);
            var limit = ps.limitVelocityOverLifetime; limit.enabled = true; limit.dampen = 0.25f; limit.limit = 0.2f;
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 0.6f, 1, 1.4f));
            Burst(ps, 12);
        });
        Sparkles(root.transform, 14, 2.2f, 4.2f, 0.14f, 0.28f, 0.8f);
        Shards(root.transform, 12, 2.6f, 4.8f, 0.14f, 0.28f);
        SetFx(fx, 1.6f, 0.05f, 0.08f, 0.5f, 0.35f, 1.35f, tint: 0.85f);
        SetUntinted(fx, powder);
        return SavePrefab(root, "VFX_SquareBlast");
    }

    static GameObject BuildColorBurst()
    {
        var root = NewFxRoot("VFX_ColorBurst", out var fx);
        AddFxSprite(root.transform, "glow", "fx_soft_glow.png", 2.6f, new Color(1, 0.92f, 0.75f, 0.8f), 0, true, 0f, 0.08f, 0.15f, 0.6f, 0.4f, 1.4f);
        AddFxSprite(root.transform, "flash", "fx_soft_glow.png", 2.0f, White, 1, true, 0f, 0.03f, 0.04f, 0.25f, 0.5f, 1.4f, tint: false);
        AddFxSprite(root.transform, "ring", "fx_ring.png", 1.4f, new Color(1, 0.88f, 0.55f, 0.95f), 2, true, 0f, 0.04f, 0.05f, 0.45f, 0.3f, 2.6f);
        AddFxSprite(root.transform, "star", "fx_sparkle.png", 2.2f, White, 3, true, 0f, 0.05f, 0.15f, 0.4f, 0.4f, 1.3f, tint: false, spin: 120f);
        var sparkles = AddParticles(root.transform, "rainbow sparkles", Mat("M_FxSparkle_Additive"), 3, ps =>
        {
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.3f);
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, .45f, .5f), 0f), new GradientColorKey(new Color(1f, .85f, .35f), .35f),
                              new GradientColorKey(new Color(.45f, .9f, .55f), .6f), new GradientColorKey(new Color(.5f, .7f, 1f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
            var limit = ps.limitVelocityOverLifetime; limit.enabled = true; limit.dampen = 0.2f; limit.limit = 0.3f;
            Burst(ps, 30);
        });
        SetFx(fx, 1.7f, 0.08f, 0.12f, 0.55f, 0.4f, 1.4f, tint: 0f);
        var so = new SerializedObject(fx); so.FindProperty("m_tintParticles").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo();
        return SavePrefab(root, "VFX_ColorBurst");
    }

    static GameObject BuildSeekerProjectile()
    {
        var root = NewFxRoot("VFX_SeekerProjectile", out var fx);
        AddSprite(root.transform, "glow", Tex("fx_soft_glow.png"), 1.3f, new Color(0.8f, 0.92f, 1f, 0.8f)).sharedMaterial = Mat("M_SpriteAdditive");
        AddSprite(root.transform, "snowflake", Tex("fx_snowflake.png"), 0.8f, Color.white, 1);
        AddParticles(root.transform, "trail", Mat("M_FxSparkle_Additive"), -1, ps =>
        {
            var main = ps.main;
            main.loop = true;
            main.duration = 2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.26f);
            main.startColor = new Color(0.85f, 0.95f, 1f, 1f);
            var emission = ps.emission; emission.rateOverDistance = 1.8f; emission.rateOverTime = 12f;
            var shape = ps.shape; shape.radius = 0.12f;
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 1f, 1, 0f));
        });
        SetFx(fx, 0f, 0.1f, 0f, 0.25f, 0.6f, 1f, tint: 0.2f);
        var so = new SerializedObject(fx); so.FindProperty("m_emitDuration").floatValue = 0f; so.ApplyModifiedPropertiesWithoutUndo();
        return SavePrefab(root, "VFX_SeekerProjectile");
    }

    static GameObject BuildComboFlash()
    {
        var root = NewFxRoot("VFX_ComboFlash", out var fx);
        AddFxSprite(root.transform, "glow", "fx_soft_glow.png", 2.6f, new Color(1f, 0.95f, 0.85f, 0.8f), 0, true, 0f, 0.06f, 0.12f, 0.55f, 0.5f, 1.5f);
        AddFxSprite(root.transform, "flash", "fx_soft_glow.png", 2.0f, White, 1, true, 0f, 0.03f, 0.04f, 0.22f, 0.5f, 1.6f, tint: false);
        AddFxSprite(root.transform, "ring", "fx_ring.png", 1.5f, new Color(1f, 0.92f, 0.7f, 0.9f), 2, true, 0f, 0.04f, 0f, 0.45f, 0.3f, 2.4f, ease: DG.Tweening.Ease.OutQuart);
        Sparkles(root.transform, 16, 2.2f, 4.5f, 0.14f, 0.3f, 0.9f);
        SetFx(fx, 1.3f, 0.08f, 0.1f, 0.5f, 0.5f, 1.5f, tint: 0.4f);
        return SavePrefab(root, "VFX_ComboFlash");
    }

    static void FixPrefabTextMaterial(GameObject prefab)
    {
        if (prefab == null) return;
        string path = AssetDatabase.GetAssetPath(prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        FixTextMaterial(root);
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
    }

    static GameObject BuildScorePopup()
    {
        var root = new GameObject("ScorePopup");
        var popup = root.AddComponent<ScorePopup>();
        var textGo = new GameObject("text");
        textGo.transform.SetParent(root.transform, false);
        var tmp = textGo.AddComponent<TextMeshPro>();
        tmp.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        tmp.text = "+600";
        tmp.fontSize = 4.2f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.color = new Color(1f, 0.98f, 0.9f, 1f);
        tmp.fontSharedMaterial = OutlineMaterial();
        tmp.rectTransform.sizeDelta = new Vector2(3f, 1f);
        var mr = textGo.GetComponent<MeshRenderer>();
        mr.sortingOrder = FxSortingOrder + 20;
        var so = new SerializedObject(popup);
        so.FindProperty("m_text").objectReferenceValue = tmp;
        so.ApplyModifiedPropertiesWithoutUndo();
        return SavePrefab(root, "ScorePopup");
    }

    //------------------------------------------------------------------
    // Audio config: provisional picks (the listening page lets you choose others)
    //------------------------------------------------------------------
    static void FillAudioConfig(Match3AudioConfig audio)
    {
        if (audio.music == null) audio.music = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SFX/Music/music_xmas_zen_1.ogg");
        Fill(audio.select, "select_3", "select_1");
        Fill(audio.swap, "swap_1", "swap_4");
        Fill(audio.swapBack, "swap_back_1");
        Fill(audio.match, "match_1", "match_4", "match_2");
        Fill(audio.gemPopIn, "gem_pop_in_2", "gem_pop_in_3", "gem_pop_in_4");
        Fill(audio.specialCreate, "special_create_2");
        Fill(audio.lineBlast, "line_blast_3", "line_blast_2");
        Fill(audio.squareBlast, "bomb_blast_1");
        Fill(audio.colorBlast, "color_blast_3");
        Fill(audio.seekerFly, "seeker_fly_1");
        Fill(audio.combo, "combo_blast_1");
        Fill(audio.button, "button_3");
        Fill(audio.panelWhoosh, "panel_whoosh_1");
        Fill(audio.targetReached, "target_reached_2");
        Fill(audio.win, "win_3");
        Fill(audio.lose, "lose_3");
        EditorUtility.SetDirty(audio);
    }

    static void Fill(Match3AudioConfig.SfxCue cue, params string[] takes)
    {
        if (cue.clips != null && cue.clips.Length > 0)
            return;
        var list = new System.Collections.Generic.List<AudioClip>();
        foreach (var t in takes)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SfxFolder}/sfx-xmas_{t}.ogg");
            if (clip != null) list.Add(clip);
        }
        cue.clips = list.ToArray();
    }

    //------------------------------------------------------------------
    // Gem prefab: GemView + overlay / frame children
    //------------------------------------------------------------------
    static void SetupGemPrefab()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(GemPrefabPath);
        try
        {
            Transform sprite = root.transform.Find("sprite");
            if (sprite == null)
                return;
            var gemSprite = sprite.GetComponent<SpriteRenderer>();
            gemSprite.sortingOrder = 0;

            SpriteRenderer overlay = FindOrAddChildRenderer(sprite, "overlay", 1);
            SpriteRenderer frame = FindOrAddChildRenderer(sprite, "frame", -1);
            frame.transform.localScale = Vector3.one * 1.05f;

            GemView view = root.GetComponent<GemView>();
            if (view == null)
                view = root.AddComponent<GemView>();
            var so = new SerializedObject(view);
            if (so.FindProperty("m_sprite").objectReferenceValue == null) so.FindProperty("m_sprite").objectReferenceValue = gemSprite;
            if (so.FindProperty("m_overlay").objectReferenceValue == null) so.FindProperty("m_overlay").objectReferenceValue = overlay;
            if (so.FindProperty("m_frame").objectReferenceValue == null) so.FindProperty("m_frame").objectReferenceValue = frame;
            Transform particles = root.transform.Find("destroyParticles");
            if (particles != null && so.FindProperty("m_destroyParticles").objectReferenceValue == null)
                so.FindProperty("m_destroyParticles").objectReferenceValue = particles.gameObject;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, GemPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static SpriteRenderer FindOrAddChildRenderer(Transform parent, string name, int order)
    {
        Transform t = parent.Find(name);
        if (t == null)
        {
            t = new GameObject(name).transform;
            t.SetParent(parent, false);
        }
        var sr = t.GetComponent<SpriteRenderer>();
        if (sr == null)
            sr = t.gameObject.AddComponent<SpriteRenderer>();
        sr.sortingOrder = order;
        sr.color = new Color(1, 1, 1, 0);
        return sr;
    }

    //------------------------------------------------------------------
    // Scene
    //------------------------------------------------------------------
    static void SetupScene(Match3Config config, Match3VfxConfig vfx, Match3AudioConfig audio)
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        // reload by path: imports earlier in the run can leave the in-memory references stale
        config = AssetDatabase.LoadAssetAtPath<Match3Config>($"{ConfigFolder}/Match3Config.asset");
        vfx = AssetDatabase.LoadAssetAtPath<Match3VfxConfig>($"{ConfigFolder}/Match3VfxConfig.asset");
        audio = AssetDatabase.LoadAssetAtPath<Match3AudioConfig>($"{ConfigFolder}/Match3AudioConfig.asset");

        var gm = Object.FindFirstObjectByType<GameMaster>(FindObjectsInactive.Include);
        if (gm != null)
        {
            var so = new SerializedObject(gm);
            SetIfNull(so, "m_config", config);
            SetIfNull(so, "m_vfxConfig", vfx);
            SetIfNull(so, "m_audioConfig", audio);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        var ui = Object.FindFirstObjectByType<GameUI>(FindObjectsInactive.Include);
        if (ui != null)
        {
            var so = new SerializedObject(ui);
            if (so.FindProperty("m_targetReachedBanner").objectReferenceValue == null)
                so.FindProperty("m_targetReachedBanner").objectReferenceValue = CreateBanner(ui.transform);
            so.ApplyModifiedPropertiesWithoutUndo();
            var banner = so.FindProperty("m_targetReachedBanner").objectReferenceValue as Transform;
            if (banner != null) FixTextMaterial(banner.gameObject);
        }

        if (GameObject.Find("Snowfall (background)") == null)
            CreateSnowfall("Snowfall (background)", "Default", -50, 4.5f, true, 1f);  // behind the board cells (-10) so gems stay easy to read

        if (ui != null)
        {
            var so = new SerializedObject(ui);
            var menuSnowProp = so.FindProperty("m_menuSnow");
            if (menuSnowProp != null && menuSnowProp.objectReferenceValue == null)
            {
                GameObject existing = GameObject.Find("Snowfall (menu)");
                SnowfallEffect menuSnow = existing != null ? existing.GetComponent<SnowfallEffect>()
                    : CreateSnowfall("Snowfall (menu)", "UIFront", 50, 6f, false, 2f);           // drawn over the main menu canvas
                menuSnowProp.objectReferenceValue = menuSnow;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        SetupBackground();
        if (ui != null)
        {
            SetupMenuBackground(ui);
            SetupMenuLogo(ui);
            Match3HomeUISetup.Build(ui); // home screen + Christmas UI theme
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // TMP's outline preset (setting outlineWidth from an editor script would create an unsaved material copy)
    static Material OutlineMaterial() =>
        AssetDatabase.LoadAssetAtPath<Material>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Outline.mat");

    // Older runs set the outline in code: point those texts at the shared outline material
    static void FixTextMaterial(GameObject root)
    {
        if (root == null) return;
        foreach (var tmp in root.GetComponentsInChildren<TMP_Text>(true))
            if (tmp.fontSharedMaterial == null || !AssetDatabase.Contains(tmp.fontSharedMaterial))
                tmp.fontSharedMaterial = OutlineMaterial();
    }

    // Christmas-night background: dark sky gradient + blurred Christmas lights along the bottom, under the old
    // snowflake pattern (kept as a soft frost). Only built once; edit or delete the objects freely.
    static void SetupBackground()
    {
        GameObject canvasBg = GameObject.Find("CanvasBG");
        if (canvasBg == null || canvasBg.transform.Find("BgNightGradient") != null)
            return;

        Image grad = CreateBgImage(canvasBg.transform, "BgNightGradient", Tex("bg_xmas_night.png"));
        RectTransform rt = grad.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        grad.transform.SetSiblingIndex(0);

        Image lights = CreateBgImage(canvasBg.transform, "BgChristmasLights", Tex("bg_xmas_lights.png"));
        RectTransform lrt = lights.rectTransform;
        lrt.anchorMin = new Vector2(0f, 0f); lrt.anchorMax = new Vector2(1f, 0f); lrt.pivot = new Vector2(0.5f, 0f);
        lrt.anchoredPosition = Vector2.zero; lrt.sizeDelta = new Vector2(0f, 480f);
        var fit = lights.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight; // lights stay round on any screen shape
        fit.aspectRatio = 4f;
        lights.transform.SetSiblingIndex(1);

        foreach (string n in new[] { "BgTop", "BgBot" })
        {
            Transform t = canvasBg.transform.Find(n);
            Image img = t != null ? t.GetComponent<Image>() : null;
            if (img == null) continue;
            Color c = img.color; c.a *= 0.35f; img.color = c;
        }
        if (Camera.main != null)
            Camera.main.backgroundColor = new Color(0.03f, 0.05f, 0.14f, 1f);
    }

    // Home screen gets the same Christmas-night look as gameplay. It is drawn by the menu panel itself (not the
    // background canvas), so it stays opaque over the board and fades in / out with the menu.
    static void SetupMenuBackground(GameUI ui)
    {
        var so = new SerializedObject(ui);
        var menuRoot = so.FindProperty("m_mainMenuRoot").objectReferenceValue as GameObject;
        if (menuRoot == null || menuRoot.transform.Find("MenuChristmasLights") != null)
            return;

        var panel = menuRoot.GetComponent<Image>();
        if (panel != null)
        {
            panel.sprite = Tex("bg_xmas_night.png");
            panel.type = Image.Type.Simple;
            panel.preserveAspect = false;
            panel.color = Color.white;
        }

        // soft snowflake frost, same art as the gameplay background, covering the screen without stretching
        Sprite frostSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Textures/snowBackground.png");
        if (frostSprite != null)
        {
            Image frost = CreateBgImage(menuRoot.transform, "MenuFrost", frostSprite);
            frost.color = new Color(1f, 1f, 1f, 0.3f);
            var fit = frost.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = frostSprite.rect.width / frostSprite.rect.height;
            frost.transform.SetSiblingIndex(0);
        }

        Image lights = CreateBgImage(menuRoot.transform, "MenuChristmasLights", Tex("bg_xmas_lights.png"));
        RectTransform lrt = lights.rectTransform;
        lrt.anchorMin = new Vector2(0f, 0f); lrt.anchorMax = new Vector2(1f, 0f); lrt.pivot = new Vector2(0.5f, 0f);
        lrt.anchoredPosition = Vector2.zero; lrt.sizeDelta = new Vector2(0f, 480f);
        var lfit = lights.gameObject.AddComponent<AspectRatioFitter>();
        lfit.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight;
        lfit.aspectRatio = 4f;
        lights.transform.SetSiblingIndex(frostSprite != null ? 1 : 0);
    }

    // Menu logo (designed in Figma: "MerryXmatch-3 Logo", exported to Assets/Textures/Logo). Replaces the title text,
    // which is kept but switched off. Only built once.
    const string LogoPath = "Assets/Textures/Logo/logo_merryxmatch3.png";

    static void SetupMenuLogo(GameUI ui)
    {
        var importer = AssetImporter.GetAtPath(LogoPath) as TextureImporter;
        if (importer == null)
            return;
        if (importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        var so = new SerializedObject(ui);
        var menuRoot = so.FindProperty("m_mainMenuRoot").objectReferenceValue as GameObject;
        if (menuRoot == null || menuRoot.transform.Find("Logo") != null)
            return;
        Transform title = menuRoot.transform.Find("Title");

        var go = new GameObject("Logo", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(menuRoot.transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0.15f, 0.5f);
        rt.anchorMax = new Vector2(0.85f, 0.93f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(LogoPath);
        img.preserveAspect = true;
        img.raycastTarget = false;
        go.AddComponent<UIGentleFloat>();
        if (title != null)
        {
            go.transform.SetSiblingIndex(title.GetSiblingIndex() + 1);
            title.gameObject.SetActive(false); // kept as a fallback; turn it back on to restore the text title
        }
    }

    static Image CreateBgImage(Transform parent, string name, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    static void SetIfNull(SerializedObject so, string prop, Object value)
    {
        var p = so.FindProperty(prop);
        if (p != null && p.objectReferenceValue == null)
            p.objectReferenceValue = value;
    }

    static Transform CreateBanner(Transform uiRoot)
    {
        var go = new GameObject("UI-target-reached-banner", typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(uiRoot, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(900f, 220f);
        rt.anchoredPosition = new Vector2(0f, 80f);
        var textGo = new GameObject("text", typeof(RectTransform));
        textGo.transform.SetParent(go.transform, false);
        var trt = (RectTransform)textGo.transform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
        var tmp = textGo.AddComponent<TextMeshProUGUI>();
        tmp.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        tmp.text = "Target reached!";
        tmp.fontSize = 96;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(1f, 0.88f, 0.45f, 1f);
        tmp.fontSharedMaterial = OutlineMaterial();
        tmp.raycastTarget = false;
        go.GetComponent<CanvasGroup>().alpha = 0f;
        go.SetActive(false);
        return go.transform;
    }

    static SnowfallEffect CreateSnowfall(string name, string sortingLayer, int sortingOrder, float rate, bool visibleOnStart, float sizeScale)
    {
        var go = new GameObject(name);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.playOnAwake = visibleOnStart;
        main.duration = 10f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startLifetime = new ParticleSystem.MinMaxCurve(16f, 20f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f * sizeScale, 0.17f * sizeScale);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = sizeScale > 1f
            ? new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.7f), new Color(1f, 1f, 1f, 1f))      // menu: brighter on the light panel
            : new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.45f), new Color(1f, 1f, 1f, 0.85f));
        main.maxParticles = 160;

        var emission = ps.emission;
        emission.rateOverTime = rate; // lite snowfall

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(22f, 0.2f, 0.1f);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.12f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.55f, -0.8f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.18f;
        noise.frequency = 0.22f;
        noise.scrollSpeed = 0.08f;
        noise.damping = true;
        noise.quality = ParticleSystemNoiseQuality.Medium;

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(FadeGradient(0.04f, 0.9f));

        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Grid;
        sheet.numTilesX = 2;
        sheet.numTilesY = 1;
        sheet.animation = ParticleSystemAnimationType.WholeSheet;
        sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
        sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 1.99f);
        sheet.cycleCount = 1;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = Mat("M_Snowfall");
        renderer.sortingLayerName = sortingLayer;
        renderer.sortingOrder = sortingOrder;
        renderer.maxParticleSize = 0.05f;

        var snow = go.AddComponent<SnowfallEffect>();
        var so = new SerializedObject(snow);
        so.FindProperty("m_camera").objectReferenceValue = Camera.main;
        so.FindProperty("m_visibleOnStart").boolValue = visibleOnStart;
        so.ApplyModifiedPropertiesWithoutUndo();
        if (visibleOnStart)
            ps.Play();
        return snow;
    }
}
