using System.Collections.Generic;
using UnityEngine;

namespace SeumArchipelago
{
    /// <summary>
    /// Bottom-center overlay listing recent Archipelago item sends
    /// (items found for you, and items anyone found). Drawn from
    /// Plugin.OnGUI; entries fade out after a few seconds.
    /// </summary>
    public static class Feed
    {
        private class Entry
        {
            public string Text;
            public Color Color;
            public float Timestamp;
        }

        private static readonly List<Entry> entries = new List<Entry>();
        private static GUIStyle style;

        private const float Lifetime = 8f;
        private const float FadeTime = 2f;
        private const int MaxVisible = 5;
        private const int MaxKept = 20;

        /// <summary>Main-thread only (called via the ApClient queue).</summary>
        public static void Add(string text, Color color)
        {
            entries.Add(new Entry { Text = text, Color = color, Timestamp = Time.time });
            if (entries.Count > MaxKept) entries.RemoveRange(0, entries.Count - MaxKept);
        }

        public static void Draw()
        {
            entries.RemoveAll(e => Time.time - e.Timestamp > Lifetime);
            if (entries.Count == 0 || Event.current.type != EventType.Repaint) return;

            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = false,
                };
            }

            // The game UI is authored for 1080p; scale with the real screen.
            float scale = Screen.height / 1080f;
            style.fontSize = Mathf.RoundToInt(20f * scale);

            float width = Screen.width * 0.8f;
            float lineHeight = style.fontSize * 1.35f;
            int start = Mathf.Max(0, entries.Count - MaxVisible);
            int visible = entries.Count - start;

            // Sit just above the hub's bottom slider (~233 design px tall).
            float y = Screen.height - 250f * scale - visible * lineHeight;

            for (int i = start; i < entries.Count; i++)
            {
                Entry entry = entries[i];
                float age = Time.time - entry.Timestamp;
                float alpha = age > Lifetime - FadeTime ? (Lifetime - age) / FadeTime : 1f;

                var rect = new Rect((Screen.width - width) / 2f, y, width, lineHeight);
                style.normal.textColor = new Color(0f, 0f, 0f, alpha);
                GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), entry.Text, style);
                Color color = entry.Color;
                color.a = alpha;
                style.normal.textColor = color;
                GUI.Label(rect, entry.Text, style);

                y += lineHeight;
            }
        }
    }
}
