using UnityEngine;

// Every game sound in one asset (Assets/ScriptableObjects/Config/Match3AudioConfig.asset).
// Each cue takes several clips: one is picked at random with a small pitch change so repeats stay natural.
[CreateAssetMenu(menuName = "My Scriptable Obj/Match3 Audio Config")]
public class Match3AudioConfig : ScriptableObject
{
    [System.Serializable]
    public class SfxCue
    {
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 0.8f;
        [Tooltip("Random pitch +- this fraction")]
        [Range(0f, 0.2f)] public float pitchJitter = 0.04f;
        [Tooltip("Ignore a new play request this soon after the last one (stops stacking)")]
        public float minInterval = 0.05f;

        [System.NonSerialized] public float lastPlayTime = -10f;
        [System.NonSerialized] public int lastIndex = -1;

        public AudioClip PickClip()
        {
            if (clips == null || clips.Length == 0)
                return null;
            int i = Random.Range(0, clips.Length);
            if (clips.Length > 1 && i == lastIndex)
                i = (i + 1) % clips.Length;
            lastIndex = i;
            return clips[i];
        }
    }

    [Header("--- Music")]
    public AudioClip music;
    [Range(0f, 1f)] public float musicVolume = 0.45f;
    [Tooltip("Music volume while the main menu is open")]
    [Range(0f, 1f)] public float menuMusicVolume = 0.35f;
    public float musicFadeDuration = 1.2f;

    [Header("--- Gems")]
    public SfxCue select = new SfxCue { volume = 0.45f };
    public SfxCue swap = new SfxCue { volume = 0.5f };
    public SfxCue swapBack = new SfxCue { volume = 0.45f };
    public SfxCue match = new SfxCue { volume = 0.6f };
    [Tooltip("Each cascade in a move raises the match pitch by this much (musical 'rising' feel)")]
    public float cascadePitchStep = 0.06f;
    public SfxCue gemPopIn = new SfxCue { volume = 0.3f, minInterval = 0.07f };

    [Header("--- Specials")]
    public SfxCue specialCreate = new SfxCue { volume = 0.6f };
    public SfxCue lineBlast = new SfxCue { volume = 0.55f };
    public SfxCue squareBlast = new SfxCue { volume = 0.55f };
    public SfxCue colorBlast = new SfxCue { volume = 0.6f };
    public SfxCue seekerFly = new SfxCue { volume = 0.5f };
    public SfxCue combo = new SfxCue { volume = 0.65f };

    [Header("--- UI / result")]
    public SfxCue button = new SfxCue { volume = 0.5f };
    public SfxCue panelWhoosh = new SfxCue { volume = 0.4f };
    public SfxCue targetReached = new SfxCue { volume = 0.65f };
    public SfxCue win = new SfxCue { volume = 0.7f };
    public SfxCue lose = new SfxCue { volume = 0.6f };

    // Plays a cue through SoundManager. pitchScale lets callers raise the pitch (cascades).
    public static void Play(SfxCue cue, float pitchScale = 1f)
    {
        if (cue == null)
            return;
        if (Time.unscaledTime - cue.lastPlayTime < cue.minInterval)
            return;
        AudioClip clip = cue.PickClip();
        if (clip == null)
            return;
        cue.lastPlayTime = Time.unscaledTime;
        GameObject go = SoundManager.PlaySound(clip, false, volume: cue.volume);
        if (go == null)
            return;
        AudioSource source = go.GetComponent<AudioSource>();
        if (source != null)
            source.pitch = pitchScale * (1f + Random.Range(-cue.pitchJitter, cue.pitchJitter));
    }
}
