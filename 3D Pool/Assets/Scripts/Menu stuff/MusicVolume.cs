using UnityEngine;
using UnityEngine.UI;

public class MusicVolume : MonoBehaviour
{
    public GameObject musicPlayer;

    void Start()
    {
        float saved = PlayerPrefs.GetFloat(MainMenu.MusicVolumeKey, 0.5f);
        var slider = gameObject.GetComponent<Slider>();
        if (slider != null) slider.value = saved;
        if (musicPlayer != null)
        {
            var src = musicPlayer.GetComponent<AudioSource>();
            if (src != null) src.volume = saved;
        }
    }

    public void ChangeVolume()
    {
        float val = gameObject.GetComponent<Slider>().value;
        PlayerPrefs.SetFloat(MainMenu.MusicVolumeKey, val);
        PlayerPrefs.Save();
        if (musicPlayer != null)
        {
            var src = musicPlayer.GetComponent<AudioSource>();
            if (src != null) src.volume = val;
        }
    }
}
