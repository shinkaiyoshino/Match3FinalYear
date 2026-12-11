using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

// Tools > Match3 > Build Home UI (also run by Tools > Match3 > Setup Xmas Polish)
// Builds the home screen (top bar, sliding tab pages, bottom tab bar, shop, leaderboard, settings) under
// MainMenuRoot and restyles the gameplay HUD / popups with the Christmas UI kit (Assets/Textures/UI, made in the
// Figma file "MerryXmatch-3 Logo" > page "UI Kit") and the Lilita One font with an outline.
// Only builds what is missing: delete "BottomBar" under MainMenuRoot to rebuild the home screen,
// and untick "themeApplied" on the UI theme asset to re-apply the theme.
public static class Match3HomeUISetup
{
    const string UIRoot = "Assets/Textures/UI";
    const string FontFolder = "Assets/Fonts";
    const string FontTtf = FontFolder + "/LilitaOne-Regular.ttf";
    const string FontAssetPath = FontFolder + "/LilitaOne SDF.asset";
    const string FontOutlineMatPath = FontFolder + "/LilitaOne SDF - Outline.mat";
    const string ScenePath = "Assets/Scenes/Match3Gem.unity";

    static TMP_FontAsset s_font;
    static Material s_outline;

    // 9-slice borders (left, bottom, right, top) in pixels
    static readonly Dictionary<string, Vector4> Borders = new Dictionary<string, Vector4>
    {
        { "btn_green", new Vector4(62, 66, 62, 58) }, { "btn_red", new Vector4(62, 66, 62, 58) }, { "btn_gold", new Vector4(62, 66, 62, 58) },
        { "pill_counter", new Vector4(44, 40, 44, 40) },
        { "panel_light", new Vector4(64, 64, 64, 64) }, { "panel_dark", new Vector4(56, 56, 56, 56) },
        { "row_player", new Vector4(40, 40, 40, 40) }, { "row_normal", new Vector4(40, 40, 40, 40) },
        { "bottom_bar", new Vector4(48, 20, 48, 60) }, { "tab_selected", new Vector4(44, 44, 44, 44) },
    };

    [MenuItem("Tools/Match3/Build Home UI")]
    public static void RunFromMenu()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var ui = Object.FindFirstObjectByType<GameUI>(FindObjectsInactive.Include);
        if (ui == null) { Debug.LogError("Match3HomeUISetup: no GameUI in the scene"); return; }
        Build(ui);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Match3HomeUISetup: done.");
    }

    // The scene must be open. Called by Match3XmasSetup too.
    public static void Build(GameUI ui)
    {
        ImportSprites();
        EnsureFont();
        var so = new SerializedObject(ui);
        var menuRoot = so.FindProperty("m_mainMenuRoot").objectReferenceValue as GameObject;
        if (menuRoot != null && menuRoot.transform.Find("BottomBar") == null)
            BuildHome(ui, menuRoot);
        ApplyTheme(ui);
        if (Object.FindFirstObjectByType<GuidePanel>(FindObjectsInactive.Include) == null)
            BuildGuide(ui);
        if (menuRoot != null)
        {
            RelinkSlicedSprites(ui.transform);
            FillMissingSprites(ui, menuRoot.transform);
            ThemeTextOnLightPanels(ui.transform);
        }
    }

    // Images still pointing at a slice of a texture that is now a Single sprite get that sprite back
    static void RelinkSlicedSprites(Transform uiRoot)
    {
        foreach (var img in uiRoot.GetComponentsInChildren<UnityEngine.UI.Image>(true))
        {
            if (img.sprite == null) continue;
            string path = AssetDatabase.GetAssetPath(img.sprite);
            if (!path.StartsWith(UIRoot)) continue;
            var single = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (single != null && single != img.sprite) img.sprite = single;
        }
    }

    // White text is hard to read on the cream panels: still-white text there becomes a deep festive red
    static void ThemeTextOnLightPanels(Transform uiRoot)
    {
        var red = new Color(0.62f, 0.09f, 0.14f);
        var brown = new Color(0.5f, 0.3f, 0.2f);
        var light = Spr("panel_light");
        foreach (var img in uiRoot.GetComponentsInChildren<UnityEngine.UI.Image>(true))
        {
            if (img.sprite != light) continue;
            foreach (var t in img.GetComponentsInChildren<TMP_Text>(true))
            {
                // skip texts drawn on their own coloured backgrounds (buttons, ribbons, avatars)
                Transform p = t.transform.parent;
                bool onOwnBg = false;
                while (p != null && p != img.transform)
                {
                    var bg = p.GetComponent<UnityEngine.UI.Image>();
                    if (bg != null && bg.sprite != null && bg.sprite != light) { onOwnBg = true; break; }
                    p = p.parent;
                }
                if (onOwnBg) continue;
                // white and the default cream sub-text colour count as "not set by you"
                bool isDefault = t.color == Color.white || ApproxCream(t.color);
                if (!isDefault) continue;
                t.color = t.name == "Desc" ? brown : red;
            }
        }
    }

    static bool ApproxCream(Color c) => Mathf.Abs(c.r - 1f) < 0.01f && Mathf.Abs(c.g - 0.93f) < 0.01f && Mathf.Abs(c.b - 0.78f) < 0.01f;

    // Any Image of the generated UI whose sprite is empty gets its intended art (never replaces a sprite you set)
    static void FillMissingSprites(GameUI ui, Transform menu)
    {
        var map = new Dictionary<string, string>
        {
            { "TopBar/CoinPill", "pill_counter" }, { "TopBar/CoinPill/Icon", "icon_coin" }, { "TopBar/CoinPill/Plus", "badge_plus" },
            { "TopBar/HeartPill", "pill_counter" }, { "TopBar/HeartPill/Icon", "icon_heart" }, { "TopBar/HeartPill/Plus", "badge_plus" },
            { "TopBar/SettingsButton", "btn_red" }, { "TopBar/SettingsButton/Icon", "icon_settings" },
            { "BottomBar", "bottom_bar" }, { "BottomBar/SelectedHighlight", "tab_selected" },
            { "BottomBar/Tab_Achievement/Icon", "icon_achievement" }, { "BottomBar/Tab_Achievement/Lock", "icon_lock" },
            { "BottomBar/Tab_Shop/Icon", "icon_shop" }, { "BottomBar/Tab_Home/Icon", "icon_home" },
            { "BottomBar/Tab_Leaderboard/Icon", "icon_leaderboard" },
            { "BottomBar/Tab_Challenge/Icon", "icon_challenge" }, { "BottomBar/Tab_Challenge/Lock", "icon_lock" },
            { "Pages/Content/Page_Home/PlayButton", "btn_green" },
            { "Pages/Content/Page_Shop/TitleRibbon", "ribbon_title" },
            { "Pages/Content/Page_Shop/Cards/Card_3Hearts", "panel_light" }, { "Pages/Content/Page_Shop/Cards/Card_3Hearts/Pack", "pack_hearts_3" },
            { "Pages/Content/Page_Shop/Cards/Card_5Hearts", "panel_light" }, { "Pages/Content/Page_Shop/Cards/Card_5Hearts/Pack", "pack_hearts_5" },
            { "Pages/Content/Page_Shop/Cards/Card_UnlimitedHearts", "panel_light" }, { "Pages/Content/Page_Shop/Cards/Card_UnlimitedHearts/Pack", "pack_hearts_unlimited" },
            { "Pages/Content/Page_Leaderboard/TitleRibbon", "ribbon_title" }, { "Pages/Content/Page_Leaderboard/List", "panel_dark" },
            { "Pages/Content/Page_Leaderboard/RowTemplate", "row_normal" }, { "Pages/Content/Page_Leaderboard/RowTemplate/Medal", "medal_1" },
            { "Pages/Content/Page_Leaderboard/RowTemplate/Avatar", "avatar_ring" },
            { "SettingsPanel/Panel", "panel_light" }, { "SettingsPanel/Panel/SnowCap", "snow_cap" }, { "SettingsPanel/Panel/TitleRibbon", "ribbon_title" },
            { "SettingsPanel/Panel/CloseButton", "btn_close" },
        };
        foreach (string row in new[] { "Music", "Sound", "Vibration" })
        {
            map[$"SettingsPanel/Panel/Rows/Row_{row}/Icon"] = "icon_" + row.ToLowerInvariant();
            map[$"SettingsPanel/Panel/Rows/Row_{row}/Toggle/TrackOff"] = "toggle_off";
            map[$"SettingsPanel/Panel/Rows/Row_{row}/Toggle/TrackOn"] = "toggle_on";
            map[$"SettingsPanel/Panel/Rows/Row_{row}/Toggle/Knob"] = "toggle_knob";
        }
        foreach (var card in new[] { "Card_3Hearts", "Card_5Hearts", "Card_UnlimitedHearts" })
        {
            map[$"Pages/Content/Page_Shop/Cards/{card}/BuyButton"] = "btn_gold";
            map[$"Pages/Content/Page_Shop/Cards/{card}/BuyButton/Coin"] = "icon_coin";
        }
        int filled = 0;
        foreach (var pair in map)
        {
            Transform t = menu.Find(pair.Key);
            var img = t != null ? t.GetComponent<UnityEngine.UI.Image>() : null;
            if (img != null && img.sprite == null) { img.sprite = Spr(pair.Value); filled++; }
        }
        // gameplay UI pieces
        Transform uiRoot = ui.transform;
        var uiMap = new Dictionary<string, string>
        {
            { "BackHomeButton", "btn_red" }, { "BackHomeButton/icon", "icon_home" },
            { "UI-win-popup", "panel_light" }, { "UI-win-popup/image", "ribbon_title" }, { "UI-win-popup/replay-btn", "btn_green" },
            { "UI-win-popup/SnowCap", "snow_cap" }, { "UI-win-popup/Icon", "icon_leaderboard" },
            { "UI-lose-popup", "panel_light" }, { "UI-lose-popup/image", "ribbon_title" }, { "UI-lose-popup/replay-btn", "btn_green" },
            { "UI-lose-popup/SnowCap", "snow_cap" }, { "UI-lose-popup/Icon", "icon_heart" },
            { "UI-top-panel/UI-top-panel-bg", "panel_dark" }, { "UI-top-panel/UI-top-panel-bg/UI-move-count-container", "tab_selected" },
            { "UI-top-panel/UI-top-panel-bg/UI-move-count-container (1)", "panel_light" }, { "UI-top-panel/UI-level-bg", "pill_counter" },
        };
        foreach (var pair in uiMap)
        {
            Transform t = uiRoot.Find(pair.Key);
            var img = t != null ? t.GetComponent<UnityEngine.UI.Image>() : null;
            if (img != null && img.sprite == null) { img.sprite = Spr(pair.Value); filled++; }
        }
        // settings fades the menu snow while open
        var settingsPanel = menu.GetComponentInChildren<SettingsPanel>(true);
        var uiSo = new SerializedObject(ui);
        var menuSnow = uiSo.FindProperty("m_menuSnow").objectReferenceValue;
        if (settingsPanel != null && menuSnow != null)
        {
            var sp = new SerializedObject(settingsPanel);
            if (sp.FindProperty("m_menuSnow").objectReferenceValue == null)
            {
                sp.FindProperty("m_menuSnow").objectReferenceValue = menuSnow;
                sp.ApplyModifiedPropertiesWithoutUndo();
            }
        }
        // leaderboard sprite references
        var board = menu.GetComponentInChildren<LeaderboardPage>(true);
        if (board != null)
        {
            var so = new SerializedObject(board);
            if (so.FindProperty("m_rowNormal").objectReferenceValue == null) so.FindProperty("m_rowNormal").objectReferenceValue = Spr("row_normal");
            if (so.FindProperty("m_rowPlayer").objectReferenceValue == null) so.FindProperty("m_rowPlayer").objectReferenceValue = Spr("row_player");
            var medals = so.FindProperty("m_medals");
            string[] medalNames = { "medal_1", "medal_2", "medal_3" };
            medals.arraySize = 3;
            for (int i = 0; i < 3; i++)
                if (medals.GetArrayElementAtIndex(i).objectReferenceValue == null)
                    medals.GetArrayElementAtIndex(i).objectReferenceValue = Spr(medalNames[i]);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        // a theme pass that ran twice leaves duplicate decorations on the popups
        foreach (string popup in new[] { "UI-win-popup", "UI-lose-popup" })
        {
            Transform p = uiRoot.Find(popup);
            if (p == null) continue;
            foreach (string dup in new[] { "SnowCap", "Icon" })
            {
                bool seen = false;
                for (int i = 0; i < p.childCount; i++)
                {
                    Transform c = p.GetChild(i);
                    if (c.name != dup) continue;
                    if (seen) { Object.DestroyImmediate(c.gameObject); i--; }
                    seen = true;
                }
            }
        }
        if (filled > 0) Debug.Log($"Match3HomeUISetup: filled {filled} empty sprite slots");
    }

    //------------------------------------------------------------------
    // Assets
    //------------------------------------------------------------------
    static Sprite Spr(string name)
    {
        foreach (string sub in new[] { "Icons", "Frames", "Shop" })
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{UIRoot}/{sub}/{name}.png");
            if (s != null) return s;
        }
        Debug.LogWarning($"Match3HomeUISetup: sprite {name} not found");
        return null;
    }

    static void ImportSprites()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { UIRoot }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null)
                continue;
            string n = Path.GetFileNameWithoutExtension(path);
            bool hasBorder = Borders.TryGetValue(n, out Vector4 b);
            bool missingBorder = hasBorder && imp.spriteBorder == Vector4.zero; // a border set by hand is kept
            // Single mode matters: a 2D project imports new PNGs as "Multiple" and auto-slices icons with separate parts
            bool configured = imp.textureType == TextureImporterType.Sprite && !imp.mipmapEnabled && imp.spriteImportMode == SpriteImportMode.Single;
            if (configured && !missingBorder)
                continue;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            if (missingBorder)
            {
                imp.spriteBorder = b;
                var st = new TextureImporterSettings();
                imp.ReadTextureSettings(st);
                st.spriteMeshType = SpriteMeshType.FullRect;
                imp.SetTextureSettings(st);
            }
            imp.SaveAndReimport();
        }
    }

    static void EnsureFont()
    {
        s_font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        if (s_font == null)
        {
            var ttf = AssetDatabase.LoadAssetAtPath<Font>(FontTtf);
            if (ttf == null) { Debug.LogWarning("Match3HomeUISetup: Lilita One font missing"); return; }
            s_font = TMP_FontAsset.CreateFontAsset(ttf, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            s_font.name = "LilitaOne SDF";
            AssetDatabase.CreateAsset(s_font, FontAssetPath);
            s_font.atlasTextures[0].name = "LilitaOne SDF Atlas";
            AssetDatabase.AddObjectToAsset(s_font.atlasTextures[0], s_font);
            s_font.material.name = "LilitaOne SDF Material";
            AssetDatabase.AddObjectToAsset(s_font.material, s_font);
            s_font.TryAddCharacters(" ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789!?.,:;+-*/%()'\"&#@$=<>_[]");
            EditorUtility.SetDirty(s_font);
            AssetDatabase.SaveAssets();
        }
        s_outline = AssetDatabase.LoadAssetAtPath<Material>(FontOutlineMatPath);
        if (s_outline == null && s_font != null)
        {
            s_outline = new Material(s_font.material) { name = "LilitaOne SDF - Outline" };
            s_outline.EnableKeyword("OUTLINE_ON");
            s_outline.SetFloat("_OutlineWidth", 0.24f);
            s_outline.SetColor("_OutlineColor", new Color(0.24f, 0.07f, 0.05f, 1f));
            s_outline.EnableKeyword("UNDERLAY_ON");
            s_outline.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.45f));
            s_outline.SetFloat("_UnderlayOffsetX", 0f);
            s_outline.SetFloat("_UnderlayOffsetY", -0.9f);
            s_outline.SetFloat("_UnderlayDilate", 0.3f);
            s_outline.SetFloat("_UnderlaySoftness", 0.25f);
            AssetDatabase.CreateAsset(s_outline, FontOutlineMatPath);
        }
    }

    //------------------------------------------------------------------
    // Small builders
    //------------------------------------------------------------------
    static RectTransform UI(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    static RectTransform Stretch(string name, Transform parent, float left = 0, float bottom = 0, float right = 0, float top = 0)
    {
        var rt = UI(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        rt.offsetMin = new Vector2(left, bottom); rt.offsetMax = new Vector2(-right, -top);
        return rt;
    }

    static UnityEngine.UI.Image Img(GameObject go, Sprite sprite, bool sliced = false, float ppuMultiplier = 1f, bool raycast = false, bool preserveAspect = false)
    {
        var img = go.GetComponent<UnityEngine.UI.Image>() ?? go.AddComponent<UnityEngine.UI.Image>();
        img.sprite = sprite;
        img.color = Color.white;
        img.type = sliced ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
        img.pixelsPerUnitMultiplier = ppuMultiplier;
        img.raycastTarget = raycast;
        img.preserveAspect = preserveAspect;
        return img;
    }

    static TextMeshProUGUI Txt(Transform parent, string name, string text, float size, TextAlignmentOptions align, RectTransform rtOverride = null)
    {
        RectTransform rt = rtOverride ?? Stretch(name, parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text;
        Style(t);
        t.fontSize = size;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        t.enableAutoSizing = true;
        t.fontSizeMax = size;
        t.fontSizeMin = Mathf.Max(10f, size * 0.45f);
        return t;
    }

    static void Style(TMP_Text t)
    {
        if (s_font != null) t.font = s_font;
        if (s_outline != null) t.fontSharedMaterial = s_outline;
        t.color = Color.white;
    }

    static UnityEngine.UI.Button Btn(GameObject go)
    {
        var b = go.GetComponent<UnityEngine.UI.Button>() ?? go.AddComponent<UnityEngine.UI.Button>();
        b.transition = UnityEngine.UI.Selectable.Transition.None;
        var nav = b.navigation; nav.mode = UnityEngine.UI.Navigation.Mode.None; b.navigation = nav;
        if (go.GetComponent<UIButtonFeel>() == null) go.AddComponent<UIButtonFeel>();
        return b;
    }

    static void Set(Object target, string prop, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(prop).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetArray(Object target, string prop, Object[] values)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(prop);
        p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static RectTransform Ribbon(Transform parent, string title, float fontSize, Vector2 pos)
    {
        var r = UI("TitleRibbon", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), pos, new Vector2(520, 130));
        Img(r.gameObject, Spr("ribbon_title"), preserveAspect: true);
        var t = Txt(r, "Text", title, fontSize, TextAlignmentOptions.Center);
        t.rectTransform.offsetMin = new Vector2(90, 30); t.rectTransform.offsetMax = new Vector2(-90, -14);
        return r;
    }

    //------------------------------------------------------------------
    // Home screen
    //------------------------------------------------------------------
    static void BuildHome(GameUI ui, GameObject menuRoot)
    {
        Transform root = menuRoot.transform;
        var uiSo = new SerializedObject(ui);
        var playButton = uiSo.FindProperty("m_playButton").objectReferenceValue as UnityEngine.UI.Button;
        Transform logo = root.Find("Logo");
        var gm = Object.FindFirstObjectByType<GameMaster>(FindObjectsInactive.Include);

        // ---------- pages (sliding) ----------
        RectTransform pages = Stretch("Pages", root, 0, 196, 0, 136);
        pages.gameObject.AddComponent<RectMask2D>();
        RectTransform content = Stretch("Content", pages);
        string[] pageNames = { "Page_Achievement", "Page_Shop", "Page_Home", "Page_Leaderboard", "Page_Challenge" };
        var page = new RectTransform[5];
        for (int i = 0; i < 5; i++)
        {
            page[i] = UI(pageNames[i], content, new Vector2(i, 0), new Vector2(i + 1, 1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            page[i].offsetMin = page[i].offsetMax = Vector2.zero;
        }
        Txt(page[0], "ComingSoon", "Coming soon", 56, TextAlignmentOptions.Center);
        Txt(page[4], "ComingSoon", "Coming soon", 56, TextAlignmentOptions.Center);

        // Home page: logo + level button
        if (logo != null)
        {
            logo.SetParent(page[2], false);
            var lrt = (RectTransform)logo;
            lrt.anchorMin = new Vector2(0.05f, 0.4f); lrt.anchorMax = new Vector2(0.95f, 0.97f);
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;
        }
        if (playButton != null)
        {
            var prt = (RectTransform)playButton.transform;
            prt.SetParent(page[2], false);
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.16f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.anchoredPosition = Vector2.zero;
            prt.sizeDelta = new Vector2(440, 150);
        }

        // Shop page
        var shop = page[1].gameObject.AddComponent<ShopPage>();
        Ribbon(page[1], "SHOP", 54, new Vector2(0, -4));
        RectTransform cards = Stretch("Cards", page[1], 0, 16, 0, 150);
        cards.anchorMin = new Vector2(0.04f, 0f); cards.anchorMax = new Vector2(0.96f, 1f);
        cards.offsetMin = new Vector2(0, 16); cards.offsetMax = new Vector2(0, -150);
        var vlg = cards.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 22; vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true; vlg.childControlHeight = true; vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
        var packs = new (string sprite, string name, string desc, int price)[]
        {
            ("pack_hearts_3", "3 Hearts", "Keep on playing", 60),
            ("pack_hearts_5", "5 Hearts", "A cozy little bundle", 95),
            ("pack_hearts_unlimited", "Unlimited Hearts", "Play freely for 1 hour", 150),
        };
        var cardList = new List<RectTransform>();
        var buyList = new List<UnityEngine.UI.Button>();
        foreach (var p in packs)
        {
            RectTransform card = UI("Card_" + p.name.Replace(" ", ""), cards, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            card.gameObject.AddComponent<LayoutElement>().preferredHeight = 200;
            Img(card.gameObject, Spr("panel_light"), sliced: true, ppuMultiplier: 1.2f);
            var packImg = UI("Pack", card, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(210, 170));
            Img(packImg.gameObject, Spr(p.sprite), preserveAspect: true);
            var nameRt = Stretch("Name", card, 232, 96, 236, 26);
            var n = Txt(card, "Name", p.name, 40, TextAlignmentOptions.Left, nameRt);
            var descRt = Stretch("Desc", card, 232, 34, 236, 104);
            var d = Txt(card, "Desc", p.desc, 28, TextAlignmentOptions.Left, descRt);
            d.color = new Color(1f, 0.93f, 0.78f);
            var buy = UI("BuyButton", card, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-20, 0), new Vector2(206, 94));
            Img(buy.gameObject, Spr("btn_gold"), sliced: true, ppuMultiplier: 1.35f, raycast: true);
            var b = Btn(buy.gameObject);
            var coin = UI("Coin", buy, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 4), new Vector2(62, 62));
            Img(coin.gameObject, Spr("icon_coin"), preserveAspect: true);
            var priceRt = Stretch("Price", buy, 80, 10, 18, 4);
            Txt(buy, "Price", p.price.ToString(), 46, TextAlignmentOptions.Center, priceRt);
            cardList.Add(card); buyList.Add(b);
        }
        SetArray(shop, "m_cards", cardList.ToArray());
        SetArray(shop, "m_buyButtons", buyList.ToArray());

        // Leaderboard page
        var board = page[3].gameObject.AddComponent<LeaderboardPage>();
        Ribbon(page[3], "LEADERBOARD", 42, new Vector2(0, -4));
        var sub = Txt(page[3], "Subtitle", "level - best scores", 32, TextAlignmentOptions.Center,
            UI("Subtitle", page[3], new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -138), new Vector2(0, 46)));
        RectTransform list = Stretch("List", page[3]);
        list.anchorMin = new Vector2(0.04f, 0f); list.anchorMax = new Vector2(0.96f, 1f);
        list.offsetMin = new Vector2(0, 16); list.offsetMax = new Vector2(0, -196);
        Img(list.gameObject, Spr("panel_dark"), sliced: true, ppuMultiplier: 1.2f, raycast: true);
        var scroll = list.gameObject.AddComponent<ScrollRect>();
        RectTransform viewport = Stretch("Viewport", list, 14, 14, 14, 14);
        Img(viewport.gameObject, null, raycast: true);
        viewport.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        RectTransform listContent = UI("Content", viewport, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 0));
        var lv = listContent.gameObject.AddComponent<VerticalLayoutGroup>();
        lv.padding = new RectOffset(6, 6, 8, 8); lv.spacing = 12;
        lv.childControlWidth = true; lv.childControlHeight = true; lv.childForceExpandWidth = true; lv.childForceExpandHeight = false;
        listContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = listContent; scroll.viewport = viewport; scroll.horizontal = false; scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Elastic; scroll.scrollSensitivity = 30;

        // row template (kept outside the list, inactive)
        RectTransform row = UI("RowTemplate", page[3], new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 96));
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 96;
        Img(row.gameObject, Spr("row_normal"), sliced: true, ppuMultiplier: 1.1f);
        var medal = UI("Medal", row, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(54, 0), new Vector2(70, 70));
        Img(medal.gameObject, Spr("medal_1"), preserveAspect: true);
        Txt(row, "Rank", "4", 36, TextAlignmentOptions.Center,
            UI("Rank", row, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(54, 0), new Vector2(80, 70)));
        var avatar = UI("Avatar", row, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(134, 0), new Vector2(70, 70));
        Img(avatar.gameObject, Spr("avatar_ring"));
        Txt(avatar, "Initial", "A", 34, TextAlignmentOptions.Center);
        var nameRow = Stretch("Name", row, 184, 8, 230, 8);
        Txt(row, "Name", "Player", 34, TextAlignmentOptions.Left, nameRow);
        Txt(row, "Score", "0", 34, TextAlignmentOptions.Right,
            UI("Score", row, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-22, 0), new Vector2(220, 70)));
        row.gameObject.SetActive(false);

        Set(board, "m_gameMaster", gm);
        Set(board, "m_subtitle", sub);
        Set(board, "m_content", listContent);
        Set(board, "m_rowTemplate", row);
        Set(board, "m_rowNormal", Spr("row_normal"));
        Set(board, "m_rowPlayer", Spr("row_player"));
        SetArray(board, "m_medals", new Object[] { Spr("medal_1"), Spr("medal_2"), Spr("medal_3") });

        // ---------- top bar ----------
        RectTransform top = UI("TopBar", root, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -18), new Vector2(0, 110));
        RectTransform coinPill = UI("CoinPill", top, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(64, 0), new Vector2(214, 72));
        Img(coinPill.gameObject, Spr("pill_counter"), sliced: true, raycast: true);
        var coinBtn = Btn(coinPill.gameObject);
        Img(UI("Icon", coinPill, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(96, 96)).gameObject, Spr("icon_coin"), preserveAspect: true);
        Txt(coinPill, "Amount", "140", 40, TextAlignmentOptions.Center, Stretch("Amount", coinPill, 50, 4, 30, 4));
        Img(UI("Plus", coinPill, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-4, -20), new Vector2(42, 42)).gameObject, Spr("badge_plus"));

        RectTransform heartPill = UI("HeartPill", top, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(384, 0), new Vector2(214, 72));
        Img(heartPill.gameObject, Spr("pill_counter"), sliced: true, raycast: true);
        var heartBtn = Btn(heartPill.gameObject);
        var heartIcon = UI("Icon", heartPill, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(100, 100));
        Img(heartIcon.gameObject, Spr("icon_heart"), preserveAspect: true);
        Txt(heartIcon, "Count", "5", 40, TextAlignmentOptions.Center, Stretch("Count", heartIcon, 0, 6, 0, 22));
        Txt(heartPill, "Status", "Full", 38, TextAlignmentOptions.Center, Stretch("Status", heartPill, 52, 4, 30, 4));
        Img(UI("Plus", heartPill, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-4, -20), new Vector2(42, 42)).gameObject, Spr("badge_plus"));

        RectTransform settingsBtnRt = UI("SettingsButton", top, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-22, 0), new Vector2(92, 96));
        Img(settingsBtnRt.gameObject, Spr("btn_red"), sliced: true, ppuMultiplier: 1.45f, raycast: true);
        var settingsBtn = Btn(settingsBtnRt.gameObject);
        Img(Stretch("Icon", settingsBtnRt, 10, 16, 10, 8).gameObject, Spr("icon_settings"), preserveAspect: true);

        // ---------- bottom tab bar ----------
        RectTransform bar = UI("BottomBar", root, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 186));
        Img(bar.gameObject, Spr("bottom_bar"), sliced: true, raycast: true);
        RectTransform highlight = UI("SelectedHighlight", bar, new Vector2(0.4f, 0), new Vector2(0.6f, 1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        highlight.offsetMin = new Vector2(8, 10); highlight.offsetMax = new Vector2(-8, 22);
        Img(highlight.gameObject, Spr("tab_selected"), sliced: true, ppuMultiplier: 1.1f);
        var tabDefs = new (string name, string icon, string label, bool locked)[]
        {
            ("Achievement", "icon_achievement", "Awards", true),
            ("Shop", "icon_shop", "Shop", false),
            ("Home", "icon_home", "Home", false),
            ("Leaderboard", "icon_leaderboard", "Ranking", false),
            ("Challenge", "icon_challenge", "Challenge", true),
        };
        var tabs = new List<TabButton>();
        for (int i = 0; i < tabDefs.Length; i++)
        {
            var def = tabDefs[i];
            RectTransform tab = UI("Tab_" + def.name, bar, new Vector2(i / 5f, 0), new Vector2((i + 1) / 5f, 1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            tab.offsetMin = tab.offsetMax = Vector2.zero;
            var hit = Img(tab.gameObject, null, raycast: true);
            hit.color = new Color(1, 1, 1, 0);
            Btn(tab.gameObject);
            var icon = UI("Icon", tab, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 8), new Vector2(116, 116));
            Img(icon.gameObject, Spr(def.icon), preserveAspect: true);
            var label = Txt(tab, "Label", def.label, 30, TextAlignmentOptions.Center,
                UI("Label", tab, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(0, 42)));
            label.alpha = 0f;
            GameObject lockGo = null;
            if (def.locked)
            {
                var lockRt = UI("Lock", tab, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -22), new Vector2(64, 64));
                Img(lockRt.gameObject, Spr("icon_lock"), preserveAspect: true);
                icon.GetComponent<UnityEngine.UI.Image>().color = new Color(0.78f, 0.78f, 0.86f, 1f); // locked tabs look a bit muted
                lockGo = lockRt.gameObject;
            }
            var tb = tab.gameObject.AddComponent<TabButton>();
            var so = new SerializedObject(tb);
            so.FindProperty("m_icon").objectReferenceValue = icon;
            so.FindProperty("m_label").objectReferenceValue = label;
            so.FindProperty("m_lockBadge").objectReferenceValue = lockGo;
            so.FindProperty("m_locked").boolValue = def.locked;
            so.ApplyModifiedPropertiesWithoutUndo();
            tabs.Add(tb);
        }

        // ---------- settings popup ----------
        RectTransform settings = Stretch("SettingsPanel", root);
        var group = settings.gameObject.AddComponent<CanvasGroup>();
        var panel = settings.gameObject.AddComponent<SettingsPanel>();
        RectTransform dim = Stretch("Dim", settings);
        var dimImg = Img(dim.gameObject, null, raycast: true);
        dimImg.color = new Color(0.02f, 0.03f, 0.08f, 0.6f);
        var dimBtn = dim.gameObject.AddComponent<UnityEngine.UI.Button>();
        dimBtn.transition = UnityEngine.UI.Selectable.Transition.None;
        RectTransform box = UI("Panel", settings, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(640, 600));
        Img(box.gameObject, Spr("panel_light"), sliced: true, raycast: true);
        var cap = UI("SnowCap", box, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(16, 64));
        Img(cap.gameObject, Spr("snow_cap"));
        Ribbon(box, "SETTINGS", 46, new Vector2(0, 66));
        RectTransform rows = Stretch("Rows", box);
        rows.anchorMin = new Vector2(0.08f, 0.07f); rows.anchorMax = new Vector2(0.92f, 0.8f);
        rows.offsetMin = rows.offsetMax = Vector2.zero;
        var rvl = rows.gameObject.AddComponent<VerticalLayoutGroup>();
        rvl.spacing = 16; rvl.childAlignment = TextAnchor.MiddleCenter;
        rvl.childControlWidth = true; rvl.childControlHeight = true; rvl.childForceExpandWidth = true; rvl.childForceExpandHeight = true;
        var toggles = new List<XmasToggle>();
        foreach (var (rowName, icon, label) in new[] { ("Music", "icon_music", "Music"), ("Sound", "icon_sound", "Sound"), ("Vibration", "icon_vibration", "Vibration") })
        {
            RectTransform r = UI("Row_" + rowName, rows, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Img(UI("Icon", r, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(104, 104)).gameObject, Spr(icon), preserveAspect: true);
            Txt(r, "Label", label, 44, TextAlignmentOptions.Left, Stretch("Label", r, 124, 0, 170, 0));
            RectTransform tg = UI("Toggle", r, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(132, 68));
            var hit = Img(tg.gameObject, null, raycast: true); hit.color = new Color(1, 1, 1, 0);
            Btn(tg.gameObject);
            var off = Img(Stretch("TrackOff", tg).gameObject, Spr("toggle_off"));
            var on = Img(Stretch("TrackOn", tg).gameObject, Spr("toggle_on"));
            var knob = UI("Knob", tg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(32, 0), new Vector2(62, 62));
            Img(knob.gameObject, Spr("toggle_knob"));
            var xt = tg.gameObject.AddComponent<XmasToggle>();
            var so = new SerializedObject(xt);
            so.FindProperty("m_trackOn").objectReferenceValue = on;
            so.FindProperty("m_trackOff").objectReferenceValue = off;
            so.FindProperty("m_knob").objectReferenceValue = knob;
            so.ApplyModifiedPropertiesWithoutUndo();
            toggles.Add(xt);
        }
        RectTransform close = UI("CloseButton", box, new Vector2(1, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-16, -14), new Vector2(92, 96));
        Img(close.gameObject, Spr("btn_close"), raycast: true, preserveAspect: true);
        var closeBtn = Btn(close.gameObject);
        {
            var so = new SerializedObject(panel);
            so.FindProperty("m_group").objectReferenceValue = group;
            so.FindProperty("m_panel").objectReferenceValue = box;
            so.FindProperty("m_closeButton").objectReferenceValue = closeBtn;
            so.FindProperty("m_dimButton").objectReferenceValue = dimBtn;
            so.FindProperty("m_musicToggle").objectReferenceValue = toggles[0];
            so.FindProperty("m_soundToggle").objectReferenceValue = toggles[1];
            so.FindProperty("m_vibrationToggle").objectReferenceValue = toggles[2];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        group.alpha = 0f;
        settings.gameObject.SetActive(false);

        // ---------- floating text template ----------
        var ft = Txt(root, "FloatingTextTemplate", "Coming soon", 46, TextAlignmentOptions.Center,
            UI("FloatingTextTemplate", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 80)));
        ft.color = new Color(1f, 0.9f, 0.55f);
        ft.gameObject.SetActive(false);

        // ---------- controller ----------
        var home = menuRoot.GetComponent<HomeScreen>() ?? menuRoot.AddComponent<HomeScreen>();
        {
            var so = new SerializedObject(home);
            so.FindProperty("m_viewport").objectReferenceValue = pages;
            so.FindProperty("m_content").objectReferenceValue = content;
            var tp = so.FindProperty("m_tabs"); tp.arraySize = tabs.Count;
            for (int i = 0; i < tabs.Count; i++) tp.GetArrayElementAtIndex(i).objectReferenceValue = tabs[i];
            so.FindProperty("m_selectedHighlight").objectReferenceValue = highlight;
            so.FindProperty("m_coinButton").objectReferenceValue = coinBtn;
            so.FindProperty("m_heartButton").objectReferenceValue = heartBtn;
            so.FindProperty("m_settingsButton").objectReferenceValue = settingsBtn;
            so.FindProperty("m_settingsPanel").objectReferenceValue = panel;
            so.FindProperty("m_leaderboard").objectReferenceValue = board;
            so.FindProperty("m_floatingTextTemplate").objectReferenceValue = ft;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // draw order: background art, pages, bars, popup, floating text
        int idx = 0;
        foreach (string n in new[] { "MenuFrost", "MenuChristmasLights", "Title" })
        {
            Transform t = root.Find(n);
            if (t != null) t.SetSiblingIndex(idx++);
        }
        pages.SetSiblingIndex(idx++);
        top.SetSiblingIndex(idx++);
        bar.SetSiblingIndex(idx++);
        settings.SetSiblingIndex(idx++);
        ft.transform.SetSiblingIndex(idx++);
    }

    //------------------------------------------------------------------
    // How-to-play guide panel (gameplay canvas, shown at the start of a level with showGuide)
    //------------------------------------------------------------------
    const string GuideFolder = UIRoot + "/Guide";

    static readonly (string title, string image, string text)[] GuidePages =
    {
        ("SWAP GEMS", "guide_01_swap", "Drag a gem onto its neighbour, or tap one gem and then the other, to swap them."),
        ("MATCH 3", "guide_02_match3", "Line up 3 or more of the same gem in a row or column to clear them and score points."),
        ("STRIPED GEM", "guide_03_striped", "Match 4 in a line to make a striped gem. It clears a whole row or column."),
        ("GIFT BOX", "guide_04_gift", "Match in an L or T shape to make a gift box. It bursts all the gems around it."),
        ("RAINBOW BAUBLE", "guide_05_rainbow", "Match 5 in a line to make a rainbow bauble. Swap it with a gem to clear every gem of that colour."),
        ("SNOWFLAKE", "guide_06_snowflake", "Match a 2x2 square to make a snowflake. It flies off and clears a gem for you."),
        ("USE YOUR SPECIALS", "guide_07_specials", "Swap a special gem with any gem to set it off. Swap two specials together for a big combo!"),
        ("REACH THE TARGET", "guide_08_goal", "Score the target before you run out of moves. Moves left over become bonus points!"),
    };

    static void BuildGuide(GameUI ui)
    {
        var uiSo = new SerializedObject(ui);
        var winPopup = uiSo.FindProperty("m_winPopup").objectReferenceValue as Transform;
        Transform parent = winPopup != null ? winPopup.parent : ui.transform;

        RectTransform root = Stretch("GuidePanel", parent);
        var group = root.gameObject.AddComponent<CanvasGroup>();
        var guide = root.gameObject.AddComponent<GuidePanel>();
        var dim = Img(Stretch("Dim", root).gameObject, null, raycast: true); // blocks the board while the guide is open
        dim.color = new Color(0.02f, 0.03f, 0.08f, 0.65f);

        RectTransform box = UI("Panel", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(680, 800));
        Img(box.gameObject, Spr("panel_light"), sliced: true, raycast: true);
        var cap = UI("SnowCap", box, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(16, 64));
        Img(cap.gameObject, Spr("snow_cap"));
        RectTransform ribbon = Ribbon(box, GuidePages[0].title, 44, new Vector2(0, 66));

        // title (inside the ribbon), picture and text fade / slide together when the page changes
        RectTransform content = Stretch("Content", box, 36, 206, 36, 84);
        var contentGroup = content.gameObject.AddComponent<CanvasGroup>();
        contentGroup.blocksRaycasts = false;
        TMP_Text title = ribbon.Find("Text").GetComponent<TMP_Text>();
        var titleGroup = title.gameObject.AddComponent<CanvasGroup>();
        titleGroup.blocksRaycasts = false;
        RectTransform pic = UI("Picture", content, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -4), new Vector2(540, 300));
        var picImg = Img(pic.gameObject, AssetDatabase.LoadAssetAtPath<Sprite>($"{GuideFolder}/{GuidePages[0].image}.png"), preserveAspect: true);
        var body = Txt(content, "Desc", GuidePages[0].text, 38, TextAlignmentOptions.Center,
            UI("Desc", content, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(-10, 180)));
        body.alignment = TextAlignmentOptions.Top;
        body.textWrappingMode = TextWrappingModes.Normal;
        body.fontSizeMax = 36;
        body.fontSizeMin = 22;
        if (s_font != null) body.fontSharedMaterial = s_font.material; // plain text reads better than outlined for a sentence
        body.color = new Color(0.45f, 0.15f, 0.12f);

        // page dots
        RectTransform dots = UI("Dots", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 168), new Vector2(420, 30));
        var hl = dots.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 16; hl.childAlignment = TextAnchor.MiddleCenter;
        hl.childControlWidth = false; hl.childControlHeight = false; hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
        RectTransform dot = UI("DotTemplate", dots, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22, 22));
        var dotImg = Img(dot.gameObject, Spr("toggle_knob"), preserveAspect: true);
        dot.gameObject.SetActive(false);

        // next button
        RectTransform next = UI("NextButton", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 34), new Vector2(330, 118));
        Img(next.gameObject, Spr("btn_green"), sliced: true, raycast: true);
        var nextBtn = Btn(next.gameObject);
        var nextLabel = Txt(next, "Label", "Next", 50, TextAlignmentOptions.Center);
        nextLabel.rectTransform.offsetMin = new Vector2(24, 18); nextLabel.rectTransform.offsetMax = new Vector2(-24, -10);

        RectTransform close = UI("CloseButton", box, new Vector2(1, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-16, -14), new Vector2(92, 96));
        Img(close.gameObject, Spr("btn_close"), raycast: true, preserveAspect: true);
        var closeBtn = Btn(close.gameObject);

        var so = new SerializedObject(guide);
        so.FindProperty("m_group").objectReferenceValue = group;
        so.FindProperty("m_panel").objectReferenceValue = box;
        so.FindProperty("m_content").objectReferenceValue = contentGroup;
        so.FindProperty("m_title").objectReferenceValue = title;
        so.FindProperty("m_titleGroup").objectReferenceValue = titleGroup;
        so.FindProperty("m_image").objectReferenceValue = picImg;
        so.FindProperty("m_text").objectReferenceValue = body;
        so.FindProperty("m_nextButton").objectReferenceValue = nextBtn;
        so.FindProperty("m_nextLabel").objectReferenceValue = nextLabel;
        so.FindProperty("m_closeButton").objectReferenceValue = closeBtn;
        so.FindProperty("m_dotTemplate").objectReferenceValue = dotImg;
        var pages = so.FindProperty("m_pages");
        pages.arraySize = GuidePages.Length;
        for (int i = 0; i < GuidePages.Length; i++)
        {
            var e = pages.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("title").stringValue = GuidePages[i].title;
            e.FindPropertyRelative("image").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>($"{GuideFolder}/{GuidePages[i].image}.png");
            e.FindPropertyRelative("text").stringValue = GuidePages[i].text;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        titleGroup.alpha = 1f;

        group.alpha = 0f;
        root.SetAsLastSibling();
        root.gameObject.SetActive(false);

        var gm = Object.FindFirstObjectByType<GameMaster>(FindObjectsInactive.Include);
        if (gm != null)
            Set(gm, "m_guidePanel", guide);
    }

    //------------------------------------------------------------------
    // Theme the existing gameplay UI (once)
    //------------------------------------------------------------------
    static void ApplyTheme(GameUI ui)
    {
        Transform uiRoot = ui.transform;
        Transform win = uiRoot.Find("UI-win-popup");
        if (win != null && win.Find("SnowCap") != null)
            return; // already themed

        // popups
        ThemePopup(uiRoot.Find("UI-win-popup"), "icon_leaderboard");
        ThemePopup(uiRoot.Find("UI-lose-popup"), "icon_heart");

        // gameplay HUD
        Transform hud = uiRoot.Find("UI-top-panel");
        if (hud != null)
        {
            var bg = hud.Find("UI-top-panel-bg");
            if (bg != null) Img(bg.gameObject, Spr("panel_dark"), sliced: true, ppuMultiplier: 1.3f);
            var moves = hud.Find("UI-top-panel-bg/UI-move-count-container");
            if (moves != null) ThemeHudBox(moves, Spr("tab_selected"), 1.4f);
            var score = hud.Find("UI-top-panel-bg/UI-move-count-container (1)");
            if (score != null) ThemeHudBox(score, Spr("panel_light"), 1.6f);
            var level = hud.Find("UI-level-bg");
            if (level != null) Img(level.gameObject, Spr("pill_counter"), sliced: true, ppuMultiplier: 1.2f);
        }

        // back-to-home button
        Transform back = uiRoot.Find("BackHomeButton");
        if (back != null)
        {
            var rt = (RectTransform)back;
            rt.sizeDelta = new Vector2(96, 100);
            rt.anchoredPosition = new Vector2(-64, -232); // just below the gameplay HUD bar
            Img(back.gameObject, Spr("btn_red"), sliced: true, ppuMultiplier: 1.45f, raycast: true);
            Btn(back.gameObject);
            Transform icon = back.Find("icon");
            if (icon != null)
            {
                var irt = (RectTransform)icon;
                irt.offsetMin = new Vector2(10, 16); irt.offsetMax = new Vector2(-10, -8);
                Img(icon.gameObject, Spr("icon_home"), preserveAspect: true);
            }
        }

        // the level (play) button
        var uiSo = new SerializedObject(ui);
        var play = uiSo.FindProperty("m_playButton").objectReferenceValue as UnityEngine.UI.Button;
        if (play != null)
        {
            Img(play.gameObject, Spr("btn_green"), sliced: true, raycast: true);
            Btn(play.gameObject);
            var label = play.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.enableAutoSizing = true; label.fontSizeMax = 64; label.fontSizeMin = 24;
                label.rectTransform.offsetMin = new Vector2(30, 18); label.rectTransform.offsetMax = new Vector2(-30, -14);
            }
        }

        // every text in the UI + the floating score text: Lilita One with an outline
        foreach (var t in uiRoot.GetComponentsInChildren<TMP_Text>(true))
            if (t.font != s_font) Style(t);
        var popupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FX/Prefabs/Match3/ScorePopup.prefab");
        if (popupPrefab != null)
        {
            var root = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(popupPrefab));
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                Color c = t.color;
                if (s_font != null) t.font = s_font;
                // world-space text uses the font's own outline material copy for the 3D TextMeshPro shader
                if (s_outline != null) t.fontSharedMaterial = s_outline;
                t.color = c;
            }
            PrefabUtility.SaveAsPrefabAsset(root, AssetDatabase.GetAssetPath(popupPrefab));
            PrefabUtility.UnloadPrefabContents(root);
        }
        // all buttons get the press feel
        foreach (var b in uiRoot.GetComponentsInChildren<UnityEngine.UI.Button>(true))
            if (b.GetComponent<UIButtonFeel>() == null && b.GetComponent<UnityEngine.UI.Image>() != null && b.GetComponent<UnityEngine.UI.Image>().sprite != null)
                b.gameObject.AddComponent<UIButtonFeel>();
    }

    static void ThemeHudBox(Transform box, Sprite sprite, float ppu)
    {
        Img(box.gameObject, sprite, sliced: true, ppuMultiplier: ppu);
        var vlg = box.GetComponent<VerticalLayoutGroup>();
        if (vlg != null)
        {
            vlg.padding = new RectOffset(14, 14, 8, 10);
            vlg.childControlWidth = true; vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = true;
            vlg.childAlignment = TextAnchor.MiddleCenter;
        }
        foreach (var t in box.GetComponentsInChildren<TMP_Text>(true))
        {
            t.enableAutoSizing = true; t.fontSizeMin = 12; t.fontSizeMax = 34;
            t.alignment = TextAlignmentOptions.Center;
        }
    }

    static void ThemePopup(Transform popup, string centerIcon)
    {
        if (popup == null) return;
        var rt = (RectTransform)popup;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0, -10);
        rt.sizeDelta = new Vector2(620, 520);
        Img(popup.gameObject, Spr("panel_light"), sliced: true, raycast: true);

        var cap = UI("SnowCap", popup, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(16, 64));
        Img(cap.gameObject, Spr("snow_cap"));
        cap.SetAsFirstSibling();

        var icon = UI("Icon", popup, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(190, 190));
        Img(icon.gameObject, Spr(centerIcon), preserveAspect: true);

        Transform ribbon = popup.Find("image");
        if (ribbon != null)
        {
            var r = (RectTransform)ribbon;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
            r.anchoredPosition = new Vector2(0, -4);
            r.sizeDelta = new Vector2(560, 140);
            Img(ribbon.gameObject, Spr("ribbon_title"), preserveAspect: true);
            ribbon.SetAsLastSibling();
            Transform text = ribbon.Find("text");
            if (text != null)
            {
                var trt = (RectTransform)text;
                trt.offsetMin = new Vector2(100, 34); trt.offsetMax = new Vector2(-100, -16);
                var t = text.GetComponent<TMP_Text>();
                if (t != null) { t.enableAutoSizing = true; t.fontSizeMax = 52; t.fontSizeMin = 20; }
            }
        }
        Transform retry = popup.Find("replay-btn");
        if (retry != null)
        {
            var r = (RectTransform)retry;
            r.anchoredPosition = new Vector2(0, -170);
            r.sizeDelta = new Vector2(300, 112);
            Img(retry.gameObject, Spr("btn_green"), sliced: true, raycast: true);
            Btn(retry.gameObject);
            var t = retry.GetComponentInChildren<TMP_Text>(true);
            if (t != null)
            {
                t.enableAutoSizing = true; t.fontSizeMax = 48; t.fontSizeMin = 20;
                t.rectTransform.offsetMin = new Vector2(24, 18); t.rectTransform.offsetMax = new Vector2(-24, -12);
            }
        }
    }
}
