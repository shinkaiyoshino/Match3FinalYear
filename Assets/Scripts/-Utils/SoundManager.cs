
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using UnityEngine;

public class SoundManager : MonoBehaviour
{
    private static SoundManager s_api;

    [SerializeField] private GameObject m_audioPrefab;
    [SerializeField] private AudioClip[] m_clips;

    private AudioSource m_music;
    private List<AudioSource> m_sounds;
    private bool m_musicOn = true;
    private bool m_soundOn = true;
    private  Dictionary<string, float> m_durationConfig;
    private Dictionary<string, float> m_duration;
    private static float m_currentMusicVolume;

    void Awake()
    {
        DontDestroyOnLoad(gameObject);
        if (s_api == null)
            s_api = this;
        LoadCache();
        //
        m_durationConfig = new Dictionary<string, float>(){
            {"collect-coin", 0.1f}
        };
        m_duration = new Dictionary<string, float>();
        m_currentMusicVolume = s_api.m_musicOn ? 1 : 0;
    }

    public static bool IsMusicOn()
    {
        return s_api.m_musicOn;
    }
    public static bool IsSoundOn()
    {
        return s_api.m_soundOn;
    }

    public static void MuteSound(bool mute, bool save = true)
    {
        if(save)
        {
            s_api.m_soundOn = !mute;
            s_api.SaveCache();
        }
        else
        {
            if(mute)
                 s_api.m_soundOn = false;
            else
                s_api.LoadCache();
        }
        List<AudioSource> newArr = new List<AudioSource>();
        foreach(AudioSource s in s_api.m_sounds)
        {
            if(s == null)
                continue;
            newArr.Add(s);
            s.volume = s_api.m_soundOn ? 1: 0;
        }
        s_api.m_sounds = newArr;
    }

    public static void MuteMusic(bool mute, bool save = true)
    {
        if(save)
        {
            s_api.m_musicOn = !mute;
            s_api.SaveCache();
        }
        else
        {
            if(mute)
                 s_api.m_musicOn = false;
            else
                s_api.LoadCache();
        }
        if(s_api.m_music == null)
            return;
        // back to the game's own music level, faded (not a jump to full volume)
        FadeMusicTo(m_currentMusicVolume, 0.4f);
    }

    public static void AdjustVolumeMusic(float targetVolume)
    {
        if(!s_api.m_musicOn)
            return;
        m_currentMusicVolume = targetVolume;
        s_api.m_music.volume = m_currentMusicVolume;
    }

    private const string KEY_MUSIC = "Match3_MusicOn";
    private const string KEY_SOUND = "Match3_SoundOn";

    private void SaveCache()
    {
        PlayerPrefs.SetInt(KEY_MUSIC, m_musicOn ? 1 : 0);
        PlayerPrefs.SetInt(KEY_SOUND, m_soundOn ? 1 : 0);
        PlayerPrefs.Save();
    }

    private void LoadCache()
    {
        m_musicOn = PlayerPrefs.GetInt(KEY_MUSIC, 1) == 1;
        m_soundOn = PlayerPrefs.GetInt(KEY_SOUND, 1) == 1;
    }

    //----------------------------------------
    // Music with eased volume (never starts / stops at full volume)
    //----------------------------------------
    public static void PlayMusicFadeIn(AudioClip clip, float targetVolume, float fadeDuration)
    {
        if (s_api == null || clip == null)
            return;
        if (s_api.m_music != null && s_api.m_music.clip == clip)
        {
            FadeMusicTo(targetVolume, fadeDuration);
            return;
        }
        if (s_api.m_music != null)
        {
            // cross-fade: the old track fades out on its own
            AudioSource old = s_api.m_music;
            old.DOKill();
            old.DOFade(0f, fadeDuration).SetEase(Ease.Linear).SetUpdate(true).OnComplete(() => { if (old != null) Destroy(old.gameObject); });
            s_api.m_music = null;
        }
        GameObject go = Instantiate(s_api.m_audioPrefab);
        DontDestroyOnLoad(go);
        go.GetComponent<AudioHelper>().Play(clip, true);
        s_api.m_music = go.GetComponent<AudioSource>();
        s_api.m_music.volume = 0f;
        FadeMusicTo(targetVolume, fadeDuration);
    }

    public static void FadeMusicTo(float targetVolume, float duration)
    {
        if (s_api == null || s_api.m_music == null)
            return;
        m_currentMusicVolume = targetVolume;
        float v = s_api.m_musicOn ? targetVolume : 0f;
        s_api.m_music.DOKill();
        s_api.m_music.DOFade(v, duration).SetEase(Ease.Linear).SetUpdate(true);
    }

    public static GameObject PlaySound(string clipName, bool loop, bool music = false)
    {
        if(music)
        {
            if (s_api.m_music != null)
                Destroy(s_api.m_music.gameObject);
            
            GameObject go = Instantiate(s_api.m_audioPrefab);
            AudioHelper source = go.GetComponent<AudioHelper>();
            source.Play(s_api.GetClip(clipName), loop);
            s_api.m_music = go.GetComponent<AudioSource>();
            s_api.m_music.volume = s_api.m_musicOn ? 1 : 0;
            
            return s_api.m_music.gameObject;
        }else
        {
            if(!loop)
            {
                if(s_api.m_durationConfig.ContainsKey(clipName) && s_api.m_duration.ContainsKey(clipName))
                {
                    float delTime = Time.time - s_api.m_duration[clipName];
                    if(delTime < s_api.m_durationConfig[clipName])
                        return null;
                }
            }
            s_api.m_duration.Remove(clipName);
            s_api.m_duration.Add(clipName, Time.time);
            GameObject go = Instantiate(s_api.m_audioPrefab);
            AudioHelper source = go.GetComponent<AudioHelper>();
            source.Play(s_api.GetClip(clipName), loop);    
            AudioSource audioComp =  go.GetComponent<AudioSource>();
            audioComp.volume = s_api.m_soundOn ? 1 : 0;
            if(s_api.m_sounds == null)
                s_api.m_sounds = new List<AudioSource>();
            s_api.m_sounds.Add(audioComp);
            return go;
        }
    }

    public static GameObject PlaySound(AudioClip clip, bool loop, bool music = false, bool unpause = false, float volume = 1f)
    {
        if (music)
        {
            if (s_api.m_music != null)
                Destroy(s_api.m_music.gameObject);

            GameObject go = Instantiate(s_api.m_audioPrefab);
            AudioHelper source = go.GetComponent<AudioHelper>();
            source.Play(clip, loop);
            s_api.m_music = go.GetComponent<AudioSource>();
            s_api.m_music.volume = s_api.m_musicOn ? m_currentMusicVolume : 0;
            s_api.m_music.ignoreListenerPause = unpause;

            return s_api.m_music.gameObject;
        }
        else
        {
            if (!loop)
            {
                if (s_api.m_durationConfig.ContainsKey(clip.name) && s_api.m_duration.ContainsKey(clip.name))
                {
                    float delTime = Time.time - s_api.m_duration[clip.name];
                    if (delTime < s_api.m_durationConfig[clip.name])
                        return null;
                }
            }
            s_api.m_duration.Remove(clip.name);
            s_api.m_duration.Add(clip.name, Time.time);
            GameObject go = Instantiate(s_api.m_audioPrefab);
            AudioHelper source = go.GetComponent<AudioHelper>();
            source.Play(clip, loop);
            AudioSource audioComp = go.GetComponent<AudioSource>();
            audioComp.volume = s_api.m_soundOn ? volume : 0;
            audioComp.ignoreListenerPause = unpause;
            if (s_api.m_sounds == null)
                s_api.m_sounds = new List<AudioSource>();
            s_api.m_sounds.Add(audioComp);
            return go;
        }
    }

    public static GameObject PlaySound3D(string clipName, float distance, bool loop, Vector2 position)
    {
        if(!loop)
        {
            if(s_api.m_durationConfig.ContainsKey(clipName) && s_api.m_duration.ContainsKey(clipName))
            {
                float delTime = Time.time - s_api.m_duration[clipName];
                if(delTime < s_api.m_durationConfig[clipName])
                    return null;
            }
        }
        GameObject go = Instantiate(s_api.m_audioPrefab);
        AudioHelper source = go.GetComponent<AudioHelper>();
        source.Play3D(s_api.GetClip(clipName), distance, loop, position);
        AudioSource audioComp =  go.GetComponent<AudioSource>();
        audioComp.volume = s_api.m_soundOn ? 1 : 0;
        if(s_api.m_sounds == null)
            s_api.m_sounds = new List<AudioSource>();
        s_api.m_sounds.Add(audioComp);
        return go;
    }

    public static GameObject PlaySound3D(AudioClip clip, float distance, bool loop, Vector2 position)
    {
        if (!loop)
        {
            if (s_api.m_durationConfig.ContainsKey(clip.name) && s_api.m_duration.ContainsKey(clip.name))
            {
                float delTime = Time.time - s_api.m_duration[clip.name];
                if (delTime < s_api.m_durationConfig[clip.name])
                    return null;
            }
        }
        GameObject go = Instantiate(s_api.m_audioPrefab);
        AudioHelper source = go.GetComponent<AudioHelper>();
        source.Play3D(clip, distance, loop, position);
        AudioSource audioComp = go.GetComponent<AudioSource>();
        audioComp.volume = s_api.m_soundOn ? 1 : 0;
        if (s_api.m_sounds == null)
            s_api.m_sounds = new List<AudioSource>();
        s_api.m_sounds.Add(audioComp);
        return go;
    }

    private AudioClip GetClip(string clipName)
    {
        return m_clips.FirstOrDefault(t => t.name == clipName);
    }

    //HoanDN Can be use after implement save function (using PlayerPref)
    /*void OnApplicationQuit()
    {
        MainModel.SaveAllInfo();
    }*/

        public static void StopMusic()
    {
        if(s_api.m_music == null)
            return;
        Destroy(s_api.m_music.gameObject);
        s_api.m_music = null;
    }

    public static AudioSource GetSource()
    {
        return s_api.m_music;
    }

    public static float GetCurrentMusicVolume()
    {
        if(s_api.m_music == null)
            return 1;
        return s_api.m_music.volume;
    }
}
