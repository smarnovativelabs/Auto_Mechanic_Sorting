using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SoundController : MonoBehaviour
{
    public static SoundController instance;

    public bool isSoundOn;

    public bool isMusicOn;
    public AudioSource inGameSoundSource;
    public AudioSource bgMusicPlayer;
    public AudioSource interactionSoundPlayer;
    public AudioClip itemPlaceSound;
    public AudioClip farmDoorOpen;
    public AudioClip farmDoorClose;

    private void Awake()
    {
        InstanceCheck();
    }
    private void OnEnable()
    {
        if (instance == this) SceneManager.activeSceneChanged += OnActiveSceneChanged;
    }

    private void OnDisable()
    {
        SceneManager.activeSceneChanged -= OnActiveSceneChanged;
    }

    private void OnActiveSceneChanged(Scene previous, Scene current)
    {
        UpdateMenuMusic();
    }

    private void UpdateMenuMusic()
    {
        if (!bgMusicPlayer) return;
        // This controller persists into gameplay, which has its own soundtrack.
        if (isMusicOn && SceneManager.GetActiveScene().name == "MainMenu")
        {
            if (!bgMusicPlayer.isPlaying) bgMusicPlayer.Play();
        }
        else bgMusicPlayer.Stop();
    }
    void InstanceCheck()
    {
        if (instance == null)
        {
            instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void OnSoundChanged(int _val)
    {
        PlayerPrefs.SetInt("Sound", _val);
        isSoundOn = _val == 1;
    }

    public void OnMusicChanged(int _val)
    {
        PlayerPrefs.SetInt("Music", _val);
        isMusicOn = _val == 1;
        UpdateMenuMusic();
    }
    public void OnPlayInteractionSound(AudioClip _clip)
    {
        if (isSoundOn)
            interactionSoundPlayer.PlayOneShot(_clip);
    }
    public void PlayInGameSound(AudioClip _clip)
    {
        if (_clip == null)
        {
            return;
        }
        if (isSoundOn)
            inGameSoundSource.PlayOneShot(_clip);
    }
}
