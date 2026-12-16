using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CameraSensitivityUI : MonoBehaviour
{
    [SerializeField] private Slider sensitivitySlider;
    [SerializeField] private TextMeshProUGUI valueLabel; // Opcional
    [SerializeField] private float minValue = 0.1f;
    [SerializeField] private float maxValue = 3.0f;

    private FollowCamera cachedCamera;

    private void OnEnable()
    {
        if (sensitivitySlider == null)
        {
            sensitivitySlider = GetComponentInChildren<Slider>();
        }

        if (sensitivitySlider == null) return;

        sensitivitySlider.minValue = minValue;
        sensitivitySlider.maxValue = maxValue;

        cachedCamera = FindFirstObjectByType<FollowCamera>();

        float currentVal = cachedCamera != null
            ? cachedCamera.MultiplicadorSensibilidad
            : PlayerPrefs.GetFloat("CameraSensitivityMultiplier", 1.0f);

        sensitivitySlider.SetValueWithoutNotify(currentVal);
        sensitivitySlider.onValueChanged.RemoveListener(HandleSliderChanged);
        sensitivitySlider.onValueChanged.AddListener(HandleSliderChanged);

        UpdateLabel(currentVal);
    }

    private void OnDisable()
    {
        if (sensitivitySlider != null)
        {
            sensitivitySlider.onValueChanged.RemoveListener(HandleSliderChanged);
        }
    }

    private void HandleSliderChanged(float value)
    {
        if (cachedCamera == null)
        {
            cachedCamera = FindFirstObjectByType<FollowCamera>();
        }

        if (cachedCamera != null)
        {
            cachedCamera.SetSensibilidadMultiplier(value);
        }
        else
        {
            PlayerPrefs.SetFloat("CameraSensitivityMultiplier", Mathf.Clamp(value, minValue, maxValue));
            PlayerPrefs.Save();
        }

        UpdateLabel(value);
    }

    private void UpdateLabel(float value)
    {
        if (valueLabel != null)
        {
            valueLabel.text = $"{value:0.0}x";
        }
    }
}