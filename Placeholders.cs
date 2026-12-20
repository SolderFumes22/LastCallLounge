using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;

namespace LastCallLounge
{
    // Builds the temporary "rectangle" models. Later, swap MakeBox for loading a real model
    // from an asset bundle; nothing else needs to change.
    internal static class Placeholders
    {
        // Build a networked prefab: an empty root (with NetworkObject, from LethalLib),
        // a solid box you bump into, and a slightly bigger invisible box you look at to interact.
        internal static GameObject MakeBox(string name, Vector3 size, Color color, string hoverTip)
        {
            GameObject prefab = LethalLib.Modules.NetworkPrefabs.CreateNetworkPrefab(name);

            // The visible, solid box
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            body.transform.SetParent(prefab.transform, false);
            body.transform.localScale = size;
            body.transform.localPosition = new Vector3(0f, size.y / 2f, 0f); // sit on the floor, not half in it
            int roomLayer = LayerMask.NameToLayer("Room");
            if (roomLayer >= 0) body.layer = roomLayer;

            // Remember the colour; the real material is made when the box spawns (see LoungeVisuals)
            var tint = body.AddComponent<LoungeVisuals>();
            tint.color = color;

            // The interact zone: invisible, a bit bigger than the body so the player's look-ray hits it first
            GameObject interact = new GameObject("Interact");
            interact.transform.SetParent(prefab.transform, false);
            interact.transform.localPosition = body.transform.localPosition;
            var zone = interact.AddComponent<BoxCollider>();
            zone.size = size * 1.05f;
            zone.isTrigger = false; // solid so the look-ray always hits it
            interact.tag = "InteractTrigger";                          // what the game's interact ray looks for
            int interactLayer = LayerMask.NameToLayer("InteractableObject");
            if (interactLayer >= 0) interact.layer = interactLayer;

            var trigger = interact.AddComponent<InteractTrigger>();
            trigger.hoverTip = hoverTip;
            trigger.interactable = true;
            trigger.oneHandedItemAllowed = true;
            trigger.twoHandedItemAllowed = true;
            trigger.holdInteraction = false;
            FillEmptyEvents(trigger);

            return prefab;
        }

        // InteractTrigger has several UnityEvents. When it's added from code instead of in Unity,
        // some can be null and the game throws errors when it tries to call them. This fills every
        // empty one with a blank event, without us having to know all their names.
        internal static void FillEmptyEvents(Component component)
        {
            foreach (FieldInfo field in component.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (!typeof(UnityEventBase).IsAssignableFrom(field.FieldType)) continue;
                if (field.GetValue(component) != null) continue;
                try
                {
                    field.SetValue(component, Activator.CreateInstance(field.FieldType));
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning($"Couldn't fill event {field.Name}: {e.Message}");
                }
            }
        }

        // The prompt icon (the little hand) isn't available until a level is loaded,
        // so borrow it from any interactable already in the scene.
        internal static void BorrowHoverIcon(InteractTrigger trigger)
        {
            if (trigger == null || trigger.hoverIcon != null) return;
            foreach (var other in UnityEngine.Object.FindObjectsOfType<InteractTrigger>())
            {
                if (other != trigger && other.hoverIcon != null)
                {
                    trigger.hoverIcon = other.hoverIcon;
                    return;
                }
            }
        }
    }

    // Gives a placeholder box a colour using the game's own shader.
    // (Unity's default shader shows up pink or invisible in this game.)
    internal class LoungeVisuals : MonoBehaviour
    {
        public Color color = Color.white;

        private void Start()
        {
            var renderer = GetComponent<Renderer>();
            if (renderer == null) return;

            Material mat = null;
            Shader lit = Shader.Find("HDRP/Lit");
            if (lit != null)
            {
                mat = new Material(lit);
            }
            else
            {
                // Fallback: copy a material from something already in the level
                foreach (var r in FindObjectsOfType<MeshRenderer>())
                {
                    if (r != renderer && r.sharedMaterial != null) { mat = new Material(r.sharedMaterial); break; }
                }
            }

            if (mat == null)
            {
                Plugin.Log.LogWarning("No usable material found for placeholder box");
                return;
            }

            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_BaseColorMap")) mat.SetTexture("_BaseColorMap", null);
            renderer.material = mat;
        }
    }
}
