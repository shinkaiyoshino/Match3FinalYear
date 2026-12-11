using DG.Tweening;
using UnityEngine;

// Optional per-sprite timing for a VFX prefab played by FxPlayer: put it on a child SpriteRenderer to give that
// part its own delay / fade / scale / spin (e.g. a quick white flash, a shockwave ring that races outwards,
// a glow that lingers). Sprites without it use the FxPlayer's shared timing.
[RequireComponent(typeof(SpriteRenderer))]
public class FxSpriteAnim : MonoBehaviour
{
    public float delay = 0f;
    public float fadeIn = 0.06f;
    public float hold = 0.05f;
    public float fadeOut = 0.35f;
    public float startScale = 0.5f;
    public float endScale = 1.4f;
    public Ease scaleEase = Ease.OutCubic;
    [Tooltip("Degrees turned over the whole animation")]
    public float spin = 0f;
    [Tooltip("Follow the game colour (else keep this sprite's own colour)")]
    public bool tint = true;

    public float Duration => delay + fadeIn + hold + fadeOut;
}
