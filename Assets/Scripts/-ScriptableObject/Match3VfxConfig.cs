using System.Collections.Generic;
using UnityEngine;

// Art for special gems + VFX prefabs. Replace any sprite / prefab here (Assets/ScriptableObjects/Config/Match3VfxConfig.asset).
// Empty prefab slots are simply skipped, so the game still runs with partial art.
[CreateAssetMenu(menuName = "My Scriptable Obj/Match3 VFX Config")]
public class Match3VfxConfig : ScriptableObject
{
    [System.Serializable]
    public class GemColor
    {
        public GemType gemType;
        public Color color = Color.white;
    }

    [Header("--- Special gem art (drawn over the gem sprite)")]
    public Sprite lineHorizontalOverlay;
    public Sprite lineVerticalOverlay;
    public Sprite squareBombOverlay;
    public Sprite seekerOverlay;
    [Tooltip("The colour bomb replaces the gem sprite with this one")]
    public Sprite colorBombSprite;
    [Tooltip("Gentle breathing pulse on special gems (period in seconds, 0 = off)")]
    public float specialPulsePeriod = 1.6f;

    [Header("--- Board look (dark tiles so gems and effects stand out)")]
    [Tooltip("Tint the cell tiles and draw a panel under the board. Untick to keep the original white tiles.")]
    public bool styleBoard = true;
    [Tooltip("Cell colours, in a soft checkerboard")]
    public Color cellColorA = new Color(0.20f, 0.29f, 0.50f, 1f);
    public Color cellColorB = new Color(0.24f, 0.34f, 0.57f, 1f);
    [Tooltip("Blocked cells: a see-through hole")]
    public Color blockedCellColor = new Color(0.55f, 0.62f, 0.80f, 0.35f);
    [Tooltip("Rounded panel under the board (9-sliced)")]
    public Sprite boardPanel;
    public Color boardPanelColor = new Color(0.07f, 0.11f, 0.23f, 0.92f);
    [Tooltip("Frosty rim around the panel")]
    public Color boardRimColor = new Color(0.80f, 0.91f, 1f, 0.65f);
    [Tooltip("Panel margin around the cells, in cells")]
    public float boardPanelPadding = 0.22f;
    [Tooltip("Rim thickness, in cells")]
    public float boardRimWidth = 0.07f;

    [Header("--- Impact")]
    [Tooltip("Special gems swell and brighten for this long before they fire (seconds, 0 = off)")]
    public float specialChargeDuration = 0.16f;
    [Tooltip("Gentle camera nudge on big blasts, in cells (0 = off, e.g. for motion-sensitive players)")]
    public float cameraShake = 0.05f;
    [Tooltip("Gems flash brighter for a moment as they clear")]
    public bool clearFlash = true;

    [Header("--- Selection / hint")]
    public Sprite selectionFrame;
    public Color selectionColor = new Color(1f, 0.95f, 0.7f, 0.9f);
    public Color hintColor = new Color(1f, 1f, 1f, 0.75f);

    [Header("--- VFX prefabs (root should have an FxPlayer)")]
    [Tooltip("Small sparkle burst when a gem is matched (tinted with the gem colour)")]
    public GameObject matchBurst;
    [Tooltip("Glow flash when a special gem is created")]
    public GameObject specialCreated;
    [Tooltip("Beam sweeping along a row / column (stretched along its local X)")]
    public GameObject lineBeam;
    [Tooltip("Glowing comet that travels along the line as the gems clear")]
    public GameObject lineHead;
    [Tooltip("Square bomb explosion (ring + snow powder)")]
    public GameObject squareBlast;
    [Tooltip("Colour bomb light ray to each target (stretched along its local X)")]
    public GameObject colorRay;
    [Tooltip("Colour bomb burst at its own cell")]
    public GameObject colorBurst;
    [Tooltip("The flying snowflake of the Seeker")]
    public GameObject seekerProjectile;
    [Tooltip("Big soft flash when two specials are combined")]
    public GameObject comboFlash;
    [Tooltip("World-space floating score text (root has ScorePopup)")]
    public GameObject scorePopup;

    [Header("--- Gem colours (tint for bursts / rays)")]
    public List<GemColor> gemColors = new List<GemColor>
    {
        new GemColor{ gemType = GemType.Star,    color = new Color(0.62f, 0.86f, 0.30f) },
        new GemColor{ gemType = GemType.Heart,   color = new Color(0.95f, 0.36f, 0.40f) },
        new GemColor{ gemType = GemType.Diamond, color = new Color(0.35f, 0.75f, 0.98f) },
        new GemColor{ gemType = GemType.Hexa,    color = new Color(0.72f, 0.50f, 0.95f) },
        new GemColor{ gemType = GemType.Circle,  color = new Color(1.00f, 0.62f, 0.25f) },
    };

    public Color GetGemColor(GemScriptableObj gem)
    {
        if (gem == null)
            return Color.white;
        foreach (var c in gemColors)
            if (c.gemType == gem.gemType)
                return c.color;
        return Color.white;
    }

    public Sprite GetOverlay(GemSpecialType type)
    {
        switch (type)
        {
            case GemSpecialType.BombHorizontal: return lineHorizontalOverlay;
            case GemSpecialType.BombVertical: return lineVerticalOverlay != null ? lineVerticalOverlay : lineHorizontalOverlay;
            case GemSpecialType.BombSquare: return squareBombOverlay;
            case GemSpecialType.Seeker: return seekerOverlay;
            default: return null;
        }
    }
}
