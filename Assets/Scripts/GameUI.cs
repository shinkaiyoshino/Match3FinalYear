using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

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

    [Header("--- Sound configs")]
    [SerializeField] private AudioClip m_clickSoundEff;
    [SerializeField] private AudioClip m_winSoundEff;
    [SerializeField] private AudioClip m_loseSoundEff;

    public void InitializeMenu(Action onPlay, Action onBack)
    {
        m_mainMenuRoot.SetActive(true);
        m_backToMenuButton.gameObject.SetActive(false);

        m_playButton.onClick.RemoveAllListeners();
        m_playButton.onClick.AddListener(() =>
        {
            m_mainMenuRoot.SetActive(false);
            m_backToMenuButton.gameObject.SetActive(true);
            onPlay();
        });

        m_backToMenuButton.onClick.RemoveAllListeners();
        m_backToMenuButton.onClick.AddListener(() =>
        {
            m_backToMenuButton.gameObject.SetActive(false);
            m_mainMenuRoot.SetActive(true);
            onBack();
        });
    }

    public void UpdateLevelName(string textLevelName)
    {
        m_LevelNameTxt.text = textLevelName;
    }
    public void UpdateMoveLeft(int moveLeft)
    {
        m_moveLeftTxt.text = moveLeft.ToString();
    }

    public void UpdateScoreObjective(int scoreGoal)
    {
        m_objectiveTxt.text = $"Target Score: {scoreGoal}";
    }

    public void UpdateScore(int score)
    {
        m_scoreTxt.text = $"Current Score: {score}";
    }

    public void ResetAll()
    {
        m_scoreTxt.text = "";
        m_moveLeftTxt.text = "";
        m_objectiveTxt.text = "";
        m_winPopup.gameObject.SetActive(false);
        m_losePopup.gameObject.SetActive(false);
    }

    public void OnWinPopup()
    {
        SoundManager.PlaySound(m_winSoundEff, false);
        m_winPopup.gameObject.SetActive(true);
        m_losePopup.gameObject.SetActive(false);
    }

    public void OnLosePopup()
    {
        SoundManager.PlaySound(m_loseSoundEff, false);
        m_losePopup.gameObject.SetActive(true);
        m_winPopup.gameObject.SetActive(false);
    }
}
