// ORIGIN - player settings, saved with PlayerPrefs.
using UnityEngine;

namespace Origin.UI
{
    public static class Settings
    {
        public static float Sensitivity = 2f;
        public static bool InvertY;
        public static float Volume = 0.9f;
        public static bool Captions = true;
        /// <summary>Puzzle hints: turn timer on the HUD, when a sealed grate will line up, rhythm door messages.</summary>
        public static bool Assist = true;

        public static void Load()
        {
            Sensitivity = PlayerPrefs.GetFloat("origin.sens", 2f);
            InvertY = PlayerPrefs.GetInt("origin.invert", 0) == 1;
            Volume = PlayerPrefs.GetFloat("origin.volume", 0.9f);
            Captions = PlayerPrefs.GetInt("origin.captions", 1) == 1;
            Assist = PlayerPrefs.GetInt("origin.assist", 1) == 1;
            Apply();
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat("origin.sens", Sensitivity);
            PlayerPrefs.SetInt("origin.invert", InvertY ? 1 : 0);
            PlayerPrefs.SetFloat("origin.volume", Volume);
            PlayerPrefs.SetInt("origin.captions", Captions ? 1 : 0);
            PlayerPrefs.SetInt("origin.assist", Assist ? 1 : 0);
            PlayerPrefs.Save();
            Apply();
        }

        public static void Apply() => AudioListener.volume = Volume;
    }
}
