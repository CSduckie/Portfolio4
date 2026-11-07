using System;
using System.Collections.Generic;
using UnityEngine;

namespace MirrorOfLife
{
    [CreateAssetMenu(menuName = "Mirror Of Life/UI/Icon Library", fileName = "DefaultUiIcons")]
    public sealed class UiIconLibrary : ScriptableObject
    {
        [Serializable]
        public sealed class IconEntry
        {
            public string id;
            public Sprite sprite;
        }

        public IconEntry[] items = new IconEntry[0];
        public IconEntry[] controls = new IconEntry[0];
        private Dictionary<string, Sprite> itemLookup, controlLookup;
        private static UiIconLibrary defaultLibrary;

        public static UiIconLibrary Default
        {
            get
            {
                if (defaultLibrary == null)
                    defaultLibrary = Resources.Load<UiIconLibrary>("UI/DefaultUiIcons");
                return defaultLibrary;
            }
        }

        public Sprite GetItemSprite(string id)
        {
            if (itemLookup == null) itemLookup = BuildLookup(items);
            Sprite value;
            return !string.IsNullOrEmpty(id) && itemLookup.TryGetValue(id, out value) ? value : null;
        }

        public Sprite GetControlSprite(string id)
        {
            if (controlLookup == null) controlLookup = BuildLookup(controls);
            Sprite value;
            return !string.IsNullOrEmpty(id) && controlLookup.TryGetValue(id, out value) ? value : null;
        }

        private static Dictionary<string, Sprite> BuildLookup(IconEntry[] source)
        {
            var result = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
            if (source != null)
                foreach (var entry in source)
                    if (entry != null && !string.IsNullOrWhiteSpace(entry.id) && entry.sprite != null)
                        result[entry.id] = entry.sprite;
            return result;
        }

        private void OnEnable() { itemLookup = controlLookup = null; }
        private void OnValidate() { itemLookup = controlLookup = null; }
    }
}
