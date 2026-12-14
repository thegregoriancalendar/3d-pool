using UnityEngine;
using UnityEngine.UI;

public class SFXVolume : MonoBehaviour
{
    void Start()
    {
        float saved = PlayerPrefs.GetFloat(MainMenu.SfxVolumeKey, 0.5f);
        var slider = gameObject.GetComponent<Slider>();
        if (slider != null) slider.value = saved;
        ApplyVolume(saved);
    }

    public void ChangeVolume()
    {
        float val = gameObject.GetComponent<Slider>().value;
        PlayerPrefs.SetFloat(MainMenu.SfxVolumeKey, val);
        PlayerPrefs.Save();
        ApplyVolume(val);
    }

    private void ApplyVolume(float val)
    {
        StateHandler.sfxvolume = val;
        SetSourceVolume("boom", val);
        SetSourceVolume("click", val);
        SetSourceVolume("ding", val);
    }

    private void SetSourceVolume(string objName, float val)
    {
        var obj = GameObject.Find(objName);
        if (obj != null)
        {
            var src = obj.GetComponent<AudioSource>();
            if (src != null) src.volume = val;
        }
    }
}
