using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace LastCallLounge
{
    // Loads sound files from the "sounds" folder next to LastCallLounge.dll, so new sounds
    // need no Unity and no rebuild: just drop a file in with the right name.
    //
    // Names it looks for (any of .wav, .ogg or .mp3):
    //   lever, reel_stop, win, big_win, lose, punish, pour, gulp
    // A missing file just means that sound is silent.
    internal static class SoundBank
    {
        internal static readonly string[] Names = { "lever", "reel_stop", "win", "big_win", "lose", "punish", "pour", "gulp" };

        private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

        // Unity needs a GameObject to run the loading over a few frames
        private class Loader : MonoBehaviour { }

        internal static void LoadAll(string pluginFolder)
        {
            // Mod managers flatten the package on install, so the sounds can end up
            // right next to the DLL instead of in a "sounds" subfolder. Check both.
            string folder = Path.Combine(pluginFolder, "sounds");
            if (!Directory.Exists(folder)) folder = pluginFolder;
            if (!Directory.Exists(folder))
            {
                Plugin.Log.LogWarning($"No sounds found at {folder}; the lounge will be silent.");
                return;
            }

            var go = new GameObject("LastCallLounge_SoundLoader");
            go.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(go);
            go.AddComponent<Loader>().StartCoroutine(LoadRoutine(folder));
        }

        private static IEnumerator LoadRoutine(string folder)
        {
            foreach (string name in Names)
            {
                string path = null;
                AudioType type = AudioType.UNKNOWN;
                foreach (var (ext, t) in new[] { (".wav", AudioType.WAV), (".ogg", AudioType.OGGVORBIS), (".mp3", AudioType.MPEG) })
                {
                    string candidate = Path.Combine(folder, name + ext);
                    if (File.Exists(candidate)) { path = candidate; type = t; break; }
                }
                if (path == null) continue;

                using (var req = UnityWebRequestMultimedia.GetAudioClip("file:///" + path.Replace('\\', '/'), type))
                {
                    yield return req.SendWebRequest();
                    if (req.result != UnityWebRequest.Result.Success)
                    {
                        Plugin.Log.LogWarning($"Couldn't load sound {path}: {req.error}");
                        continue;
                    }
                    AudioClip clip = DownloadHandlerAudioClip.GetContent(req);
                    clip.name = name;
                    clips[name] = clip;
                }
            }
            Plugin.Log.LogInfo($"Loaded {clips.Count} of {Names.Length} lounge sounds.");
        }

        // Plays a sound in the world at a position (3D, so it gets quieter with distance)
        internal static void Play(string name, Vector3 position)
        {
            if (!clips.TryGetValue(name, out AudioClip clip) || clip == null) return;
            AudioSource.PlayClipAtPoint(clip, position, Mathf.Clamp01(LoungeConfig.SoundVolume.Value));
        }
    }
}
