using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public class LocaleSwitcher : MonoBehaviour
{
    private const string LocalePrefKey = "SelectedLocaleCode";

    [SerializeField] private string defaultLocaleCode = "es";
    [SerializeField] private string[] cycleOrder = { "es", "en", "ca" };

    [Header("Opcional: texto del botón")]
    [SerializeField] private TextMeshProUGUI buttonLabel;
    [SerializeField] private string[] displayNames = { "ES", "EN", "CA" };

    private bool isChanging;

    private IEnumerator Start()
    {
        yield return LocalizationSettings.InitializationOperation;

        string savedCode = PlayerPrefs.GetString(LocalePrefKey, defaultLocaleCode);
        ApplyLocale(savedCode);
    }

    // Mantiene compatibilidad si algún botón llama a SetLanguage("en"), etc.
    public void SetLanguage(string localeCode)
    {
        StartCoroutine(SetLanguageRoutine(localeCode));
    }

    // Asigna este método al OnClick() del botón que cicla idiomas
    public void CycleLanguage()
    {
        if (isChanging || cycleOrder == null || cycleOrder.Length == 0) return;

        StartCoroutine(CycleLanguageRoutine());
    }

    private IEnumerator CycleLanguageRoutine()
    {
        isChanging = true;
        yield return LocalizationSettings.InitializationOperation;

        int currentIndex = GetCurrentCycleIndex();
        int nextIndex = (currentIndex + 1) % cycleOrder.Length;
        ApplyLocale(cycleOrder[nextIndex]);

        isChanging = false;
    }

    private IEnumerator SetLanguageRoutine(string localeCode)
    {
        isChanging = true;
        yield return LocalizationSettings.InitializationOperation;
        ApplyLocale(localeCode);
        isChanging = false;
    }

    private void ApplyLocale(string localeCode)
    {
        Locale targetLocale = LocalizationSettings.AvailableLocales.GetLocale(localeCode);
        if (targetLocale == null)
        {
            Debug.LogWarning($"[LocaleSwitcher] Locale no encontrado: '{localeCode}'.");
            return;
        }

        LocalizationSettings.SelectedLocale = targetLocale;
        PlayerPrefs.SetString(LocalePrefKey, localeCode);
        PlayerPrefs.Save();

        UpdateButtonLabel(localeCode);
    }

    private int GetCurrentCycleIndex()
    {
        string currentCode = PlayerPrefs.GetString(LocalePrefKey, defaultLocaleCode);

        if (LocalizationSettings.SelectedLocale != null)
        {
            currentCode = LocalizationSettings.SelectedLocale.Identifier.Code;
        }

        for (int i = 0; i < cycleOrder.Length; i++)
        {
            if (currentCode.StartsWith(cycleOrder[i], System.StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return 0;
    }

    private void UpdateButtonLabel(string activeCode)
    {
        if (buttonLabel == null || displayNames == null) return;

        for (int i = 0; i < cycleOrder.Length && i < displayNames.Length; i++)
        {
            if (activeCode.StartsWith(cycleOrder[i], System.StringComparison.OrdinalIgnoreCase))
            {
                buttonLabel.text = displayNames[i];
                return;
            }
        }
    }
}