using System;
using UnityEngine;

namespace DOTORION.UI
{
    /// <summary>
    /// Which reward-only themes this install owns, the same way <see cref="MainBackground"/> keeps
    /// reward pictures: an unlock is stored by asset name in PlayerPrefs and stays after the event
    /// that handed it out is gone. Themes that are not <see cref="DOTORIONTheme.RewardOnly"/> are
    /// always owned.
    /// </summary>
    public static class ThemeRewards
    {
        private const string UnlockPrefix = "DOTORION.Theme.Unlocked.";

        /// <summary>Raised when an unlock changes, so the settings buttons and the active theme can follow.</summary>
        public static event Action Changed;

        public static bool IsUnlocked(DOTORIONTheme theme) =>
            theme != null && (!theme.RewardOnly || PlayerPrefs.GetInt(UnlockPrefix + theme.name, 0) == 1);

        /// <summary>Returns true only the first time, so the caller can announce the reward once.</summary>
        public static bool Unlock(string themeName)
        {
            if (string.IsNullOrEmpty(themeName) || PlayerPrefs.GetInt(UnlockPrefix + themeName, 0) == 1) return false;
            PlayerPrefs.SetInt(UnlockPrefix + themeName, 1);
            PlayerPrefs.Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Takes a reward back (developer reset). The app falls back to its default theme if it was in use.</summary>
        public static void Lock(string themeName)
        {
            if (string.IsNullOrEmpty(themeName) || !PlayerPrefs.HasKey(UnlockPrefix + themeName)) return;
            PlayerPrefs.DeleteKey(UnlockPrefix + themeName);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
