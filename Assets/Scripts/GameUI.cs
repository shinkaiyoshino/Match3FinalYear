using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// HUD, main menu and popups. Every show / hide is an eased fade (CanvasGroup) + soft scale; nothing pops.
public class GameUI : MonoBehaviour
{
    [Header("--- References")]
    [SerializeField] private TextMeshProUGUI m_scoreTxt;
    [SerializeField] private TextMeshProUGUI m_moveLeftTxt;
    [SerializeField] private TextMeshProUGUI m_LevelNameTxt;
    [SerializeField] private TextMeshProUGUI m_objectiveTxt;
    [SerializeField] private Transform m_winPopup;
    [SerializeField] private Transform m_losePopup;
    [SerializeField] private GameObject m_mainMenuRoot;
    [SerializeField] private Button m_playButton;
    [SerializeField] private Button m_backToMenuButton;
    [Tooltip("Optional banner shown when the target score is reached (created by Tools > Match3 > Setup Xmas Polish)")]
    [SerializeField] private Transform m_targetReachedBanner;
    [Tooltip("Snow drawn over the main menu; fades in and out with the menu (created by Tools > Match3 > Setup Xmas Polish)")]
    [SerializeField] private SnowfallEffect m_menuSnow;

    [Header("--- Text formats")]
    [SerializeField] private string m_scoreFormat = "Current Score: {0:N0}";
    [SerializeField] private string m_objectiveFormat = "Target Score: {0:N0}";

    [Header("--- Transition timing")]
    [SerializeField] private float m_menuFadeDuration = 0.45f;
    [SerializeField] private float m_popupShowDuration = 0.45f;
    [SerializeField] private float m_popupHideDuration = 0.25f;
    [SerializeField] private float m_scoreCountDuration = 0.6f;
    [Tooltip("Give every button under this UI a click sound")]
    [SerializeField] private bool m_autoButtonClickSound = true;

    [Header("--- Sound configs (fallback when no Match3AudioConfig is set)")]
    [SerializeField] private AudioClip m_clickSoundEff;
    [SerializeField] private AudioClip m_winSoundEff;
    [SerializeField] private AudioClip m_loseSoundEff;

    private Match3AudioConfig m_audio;
    private int m_displayedScore;
    private Tween m_scoreTween;

    public float MenuFadeDuration => m_menuFadeDuration;

    public void SetAudio(Match3AudioConfig audio)
    {
        m_audio = audio;
    }

    public void InitializeMenu(Action onPlay, Action onBack)
    {
        // Menu fades in at start; back button waits hidden
        HideGroupImmediate(m_mainMenuRoot.transform);
        ShowGroup(m_mainMenuRoot.transform, m_menuFadeDuration, 0.97f);
        SetMenuSnow(true, m_menuFadeDuration * 2f);
        HideGroupImmediate(m_backToMenuButton.transform);
        HideGroupImmediate(m_winPopup);
        HideGroupImmediate(m_losePopup);
        if (m_targetReachedBanner != null)
            HideGroupImmediate(m_targetReachedBanner);

        m_playButton.onClick.RemoveAllListeners();
        m_playButton.onClick.AddListener(() =>
        {
            PlayPanelSound();
            HideGroup(m_mainMenuRoot.transform, m_menuFadeDuration, 1.04f);
            SetMenuSnow(false, m_menuFadeDuration);
            ShowGroup(m_backToMenuButton.transform, m_menuFadeDuration, 0.9f, m_menuFadeDuration * 0.5f);
            onPlay();
        });

        m_backToMenuButton.onClick.RemoveAllListeners();
        m_backToMenuButton.onClick.AddListener(() =>
        {
            PlayPanelSound();
            HideGroup(m_backToMenuButton.transform, m_popupHideDuration, 0.9f);
            ShowGroup(m_mainMenuRoot.transform, m_menuFadeDuration, 0.97f);
            SetMenuSnow(true, m_menuFadeDuration * 1.5f);
            onBack();
        });

        if (m_autoButtonClickSound)
        {
            foreach (var button in GetComponentsInChildren<Button>(true))
                button.onClick.AddListener(PlayClickSound);
        }
    }

    [Header("--- Home screen")]
    [Tooltip("Text on the home screen's level button, {0} = level name")]
    [SerializeField] private string m_levelButtonFormat = "{0}";

    public void SetLevelButtonText(string levelName)
    {
        TMP_Text label = m_playButton != null ? m_playButton.GetComponentInChildren<TMP_Text>(true) : null;
        if (label != null && !string.IsNullOrEmpty(levelName))
            label.text = string.Format(m_levelButtonFormat, levelName.ToUpperInvariant());
    }

    public void UpdateLevelName(string textLevelName)
    {
        SwapText(m_LevelNameTxt, textLevelName);
    }

    public void UpdateMoveLeft(int moveLeft)
    {
        if (m_moveLeftTxt.text == moveLeft.ToString())
            return;
        m_moveLeftTxt.text = moveLeft.ToString();
        Punch(m_moveLeftTxt.transform, 0.12f);
    }

    public void UpdateScoreObjective(int scoreGoal)
    {
        SwapText(m_objectiveTxt, string.Format(m_objectiveFormat, scoreGoal));
    }

    // Score counts up to the new value instead of jumping
    public void UpdateScore(int score, bool instant = false)
    {
        m_scoreTween?.Kill();
        if (instant)
        {
            m_displayedScore = score;
            m_scoreTxt.text = string.Format(m_scoreFormat, score);
            return;
        }
        int from = m_displayedScore;
        m_scoreTween = DOTween.To(() => from, v =>
        {
            from = v;
            m_displayedScore = v;
            m_scoreTxt.text = string.Format(m_scoreFormat, v);
        }, score, m_scoreCountDuration).SetEase(Ease.OutCubic).SetLink(gameObject);
        if (score > m_displayedScore)
            Punch(m_scoreTxt.transform, 0.06f);
    }

    // New game: popups leave softly, numbers ease back
    public void ResetAll()
    {
        HideGroup(m_winPopup, m_popupHideDuration, 0.92f);
        HideGroup(m_losePopup, m_popupHideDuration, 0.92f);
        if (m_targetReachedBanner != null)
            HideGroup(m_targetReachedBanner, m_popupHideDuration, 0.92f);
    }

    public void ShowTargetReached()
    {
        PlayCue(m_audio != null ? m_audio.targetReached : null, null);
        if (m_targetReachedBanner == null)
            return;
        Transform banner = m_targetReachedBanner;
        ShowGroup(banner, 0.4f, 0.7f);
        DOVirtual.DelayedCall(1.6f, () => HideGroup(banner, 0.35f, 1.06f), false).SetLink(gameObject);
    }

    // Label of the win popup's button: "Next" when another level follows, null = the label it was built with ("Retry")
    private string m_winButtonDefaultText;
    public void SetWinButtonText(string text)
    {
        UnityEngine.UI.Button button = m_winPopup != null ? m_winPopup.GetComponentInChildren<UnityEngine.UI.Button>(true) : null;
        TMP_Text label = button != null ? button.GetComponentInChildren<TMP_Text>(true) : null;
        if (label == null)
            return;
        if (m_winButtonDefaultText == null)
            m_winButtonDefaultText = label.text;
        label.text = string.IsNullOrEmpty(text) ? m_winButtonDefaultText : text;
    }

    public void OnWinPopup()
    {
        PlayerProgress.Vibrate();
        PlayCue(m_audio != null ? m_audio.win : null, m_winSoundEff);
        HideGroup(m_losePopup, m_popupHideDuration, 0.92f);
        ShowGroup(m_winPopup, m_popupShowDuration, 0.85f);
    }

    public void OnLosePopup()
    {
        PlayCue(m_audio != null ? m_audio.lose : null, m_loseSoundEff);
        HideGroup(m_winPopup, m_popupHideDuration, 0.92f);
        ShowGroup(m_losePopup, m_popupShowDuration, 0.85f);
    }

    //------------------------------------------------------------------
    // Helpers
    //------------------------------------------------------------------
    static CanvasGroup GetGroup(Transform t)
    {
        CanvasGroup g = t.GetComponent<CanvasGroup>();
        if (g == null)
            g = t.gameObject.AddComponent<CanvasGroup>();
        return g;
    }

    // Show: active at alpha 0 / smaller, then ease in (backOut scale, sine fade)
    public static void ShowGroup(Transform t, float duration, float fromScale, float delay = 0f)
    {
        if (t == null) return;
        CanvasGroup g = GetGroup(t);
        g.DOKill();
        t.DOKill();
        if (!t.gameObject.activeSelf)
        {
            g.alpha = 0f;
            t.localScale = Vector3.one * fromScale;
            t.gameObject.SetActive(true);
        }
        g.interactable = true;
        g.blocksRaycasts = true;
        g.DOFade(1f, duration * 0.8f).SetEase(Ease.OutSine).SetDelay(delay).SetUpdate(true);
        t.DOScale(1f, duration).SetEase(Ease.OutBack, 1.2f).SetDelay(delay).SetUpdate(true);
    }

    // Hide: ease out, THEN deactivate
    public static void HideGroup(Transform t, float duration, float toScale)
    {
        if (t == null || !t.gameObject.activeSelf) return;
        CanvasGroup g = GetGroup(t);
        g.DOKill();
        t.DOKill();
        g.interactable = false;
        g.blocksRaycasts = false;
        g.DOFade(0f, duration).SetEase(Ease.InQuad).SetUpdate(true);
        t.DOScale(toScale, duration).SetEase(Ease.InQuad).SetUpdate(true)
            .OnComplete(() => { t.gameObject.SetActive(false); t.localScale = Vector3.one; });
    }

    static void HideGroupImmediate(Transform t)
    {
        if (t == null) return;
        CanvasGroup g = GetGroup(t);
        g.alpha = 0f;
        t.gameObject.SetActive(false);
    }

    void SwapText(TextMeshProUGUI text, string value)
    {
        if (text == null || text.text == value)
            return;
        text.DOKill();
        if (string.IsNullOrEmpty(text.text))
        {
            text.text = value;
            text.alpha = 0f;
            text.DOFade(1f, 0.3f).SetEase(Ease.OutSine).SetLink(gameObject);
            return;
        }
        DOTween.Sequence().SetLink(gameObject)
            .Append(text.DOFade(0f, 0.15f).SetEase(Ease.InQuad))
            .AppendCallback(() => text.text = value)
            .Append(text.DOFade(1f, 0.25f).SetEase(Ease.OutSine));
    }

    static void Punch(Transform t, float amount)
    {
        t.DOKill(true);
        t.localScale = Vector3.one;
        t.DOPunchScale(Vector3.one * amount, 0.3f, 4, 0.6f).SetEase(Ease.OutSine).SetLink(t.gameObject);
    }

    void SetMenuSnow(bool visible, float duration)
    {
        if (m_menuSnow != null)
            m_menuSnow.SetVisible(visible, duration);
    }

    void PlayClickSound()
    {
        PlayCue(m_audio != null ? m_audio.button : null, m_clickSoundEff);
    }

    void PlayPanelSound()
    {
        if (m_audio != null)
            Match3AudioConfig.Play(m_audio.panelWhoosh);
    }

    void PlayCue(Match3AudioConfig.SfxCue cue, AudioClip fallback)
    {
        if (cue != null && cue.clips != null && cue.clips.Length > 0)
            Match3AudioConfig.Play(cue);
        else if (fallback != null)
            SoundManager.PlaySound(fallback, false);
    }
}
