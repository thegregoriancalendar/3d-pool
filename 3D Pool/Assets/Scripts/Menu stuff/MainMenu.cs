using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
    public const string MusicVolumeKey = "PolyPool_MusicVolume";
    public const string SfxVolumeKey = "PolyPool_SfxVolume";

    public GameObject settingsPanel;
    public Slider musicSlider;
    public Slider sfxSlider;
    public TMP_Text musicValueText;
    public TMP_Text sfxValueText;
    public TMP_Text stubNoticeText;

    public Transform previewPivot;
    public float previewSpinSpeed = 14f;

    private void Start()
    {
        Time.timeScale = 1f;
        StateHandler.paused = false;

        float musicVol = PlayerPrefs.GetFloat(MusicVolumeKey, 0.5f);
        float sfxVol = PlayerPrefs.GetFloat(SfxVolumeKey, 0.5f);

        if (musicSlider != null)
        {
            musicSlider.SetValueWithoutNotify(musicVol);
            musicSlider.onValueChanged.RemoveListener(OnMusicVolumeChanged);
            musicSlider.onValueChanged.AddListener(OnMusicVolumeChanged);
        }
        if (sfxSlider != null)
        {
            sfxSlider.SetValueWithoutNotify(sfxVol);
            sfxSlider.onValueChanged.RemoveListener(OnSfxVolumeChanged);
            sfxSlider.onValueChanged.AddListener(OnSfxVolumeChanged);
        }

        UpdateVolumeLabels(musicVol, sfxVol);

        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (stubNoticeText != null) stubNoticeText.gameObject.SetActive(false);

        BuildSamplePreviewTable();
    }

    private void Update()
    {
        if (previewPivot != null)
        {
            previewPivot.Rotate(Vector3.up, previewSpinSpeed * Time.deltaTime, Space.World);
        }
    }

    private void BuildSamplePreviewTable()
    {
        if (previewPivot == null) return;
        var mf = previewPivot.GetComponentInChildren<MeshFilter>();
        if (mf == null) return;

        // Asymmetric 6-corner polygon table preview
        var samplePoly = new List<Vector2>
        {
            new Vector2(-4.2f, -2.6f),
            new Vector2(3.8f, -3.1f),
            new Vector2(4.6f, 0.8f),
            new Vector2(1.4f, 3.4f),
            new Vector2(-2.2f, 2.0f),
            new Vector2(-4.5f, 1.4f)
        };

        mf.sharedMesh = TableMeshBuilder.BuildTableMesh(
            samplePoly,
            floorY: 0f,
            floorThickness: 0.35f,
            wallHeight: 0.75f,
            wallThickness: 0.42f);
    }

    public void StartGameAI()
    {
        StateHandler.singlePlayer = true;
        CustomTableData.Clear();
        SceneManager.LoadScene("draw");
    }

    public void StartGameMultiplayer()
    {
        if (stubNoticeText != null)
        {
            stubNoticeText.text = "Multiplayer is coming soon!";
            stubNoticeText.gameObject.SetActive(true);
        }
    }

    public void OpenSettings()
    {
        if (settingsPanel != null) settingsPanel.SetActive(true);
    }

    public void CloseSettings()
    {
        if (settingsPanel != null) settingsPanel.SetActive(false);
    }

    public void OnMusicVolumeChanged(float val)
    {
        PlayerPrefs.SetFloat(MusicVolumeKey, val);
        PlayerPrefs.Save();
        UpdateVolumeLabels(val, sfxSlider != null ? sfxSlider.value : PlayerPrefs.GetFloat(SfxVolumeKey, 0.5f));
    }

    public void OnSfxVolumeChanged(float val)
    {
        PlayerPrefs.SetFloat(SfxVolumeKey, val);
        PlayerPrefs.Save();
        StateHandler.sfxvolume = val;
        UpdateVolumeLabels(musicSlider != null ? musicSlider.value : PlayerPrefs.GetFloat(MusicVolumeKey, 0.5f), val);
    }

    private void UpdateVolumeLabels(float musicVol, float sfxVol)
    {
        if (musicValueText != null) musicValueText.text = $"{Mathf.RoundToInt(musicVol * 100f)}%";
        if (sfxValueText != null) sfxValueText.text = $"{Mathf.RoundToInt(sfxVol * 100f)}%";
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
