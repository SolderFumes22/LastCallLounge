using System.Collections;
using TMPro;
using UnityEngine;

namespace LastCallLounge
{
    // A floating text "screen" above a machine or the bar. It always turns to face your camera,
    // and only people near it can read it, so results don't clutter everyone's HUD.
    internal class FloatingDisplay : MonoBehaviour
    {
        private TextMeshPro text;
        private Coroutine hideRoutine;

        internal static FloatingDisplay Create(Transform parent, float height)
        {
            var go = new GameObject("LCL_Display");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, height, 0f);
            var display = go.AddComponent<FloatingDisplay>();
            display.Setup();
            return display;
        }

        private void Setup()
        {
            text = gameObject.AddComponent<TextMeshPro>();

            // Borrow the game's own font so it matches the rest of the UI
            var gameText = FindObjectOfType<TextMeshProUGUI>();
            if (gameText != null && gameText.font != null) text.font = gameText.font;

            text.alignment = TextAlignmentOptions.Center;
            text.fontSize = 2f;
            text.enableWordWrapping = false;
            text.richText = true;
            text.color = new Color(1f, 0.85f, 0.4f); // warm "old neon" yellow
            text.rectTransform.sizeDelta = new Vector2(3f, 1.5f);
            text.text = "";
        }

        // Show text; it clears itself after `seconds` (0 = stay until replaced)
        internal void Show(string message, float seconds)
        {
            if (text == null) return;
            text.text = message;
            if (hideRoutine != null) StopCoroutine(hideRoutine);
            hideRoutine = seconds > 0f ? StartCoroutine(HideAfter(seconds)) : null;
        }

        internal void Clear()
        {
            if (text != null) text.text = "";
        }

        private IEnumerator HideAfter(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            Clear();
            hideRoutine = null;
        }

        // Face the local player's camera so it's always readable
        private void LateUpdate()
        {
            var me = PlayerEffects.LocalPlayer;
            if (me == null || me.gameplayCamera == null || text == null || string.IsNullOrEmpty(text.text)) return;
            Vector3 away = transform.position - me.gameplayCamera.transform.position;
            away.y = 0f; // stay upright
            if (away.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(away);
        }
    }
}
