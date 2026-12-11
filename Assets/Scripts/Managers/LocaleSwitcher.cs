using System.Collections;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public class LocaleSwitcher : MonoBehaviour
{
    private const string LocalePrefKey = "SelectedLocaleCode";

    [SerializeField] private string defaultLocaleCode = "es";

    private IEnumerator Start()
    {
        yield return LocalizationSettings.InitializationOperation;

        string savedCode = PlayerPrefs.GetString(LocalePrefKey, defaultLocaleCode);
        ApplyLocale(savedCode);
    }

    public void SetLanguage(string localeCode)
    {
        StartCoroutine(SetLanguageRoutine(localeCode));
    }

    private IEnumerator SetLanguageRoutine(string localeCode)
    {
        yield return LocalizationSettings.InitializationOperation;
        ApplyLocale(localeCode);
    }

    private void ApplyLocale(string localeCode)
    {
        Locale targetLocale = LocalizationSettings.AvailableLocales.GetLocale(localeCode);
        if (targetLocale == null) return;

        LocalizationSettings.SelectedLocale = targetLocale;
        PlayerPrefs.SetString(LocalePrefKey, localeCode);
        PlayerPrefs.Save();
    }
}
