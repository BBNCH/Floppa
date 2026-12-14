using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Floppa
{
    internal static class SpeechBubble
    {
        private static readonly Dictionary<string, List<string>> Lines = new Dictionary<string, List<string>>();

        private static string _text;
        private static float _shownAt;
        private static float _duration;

        private static GUIStyle _style, _boxStyle;

        public static bool Showing => _text != null && Time.time - _shownAt < _duration;

        // Sections like [random] followed by one line per row
        public static void Load(string path)
        {
            Lines.Clear();
            if (!File.Exists(path)) { Plugin.Log.LogWarning("Lines file missing " + path); return; }
            string section = "random";
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    section = line.Substring(1, line.Length - 2).Trim().ToLowerInvariant();
                    continue;
                }
                if (!Lines.TryGetValue(section, out var list)) Lines[section] = list = new List<string>();
                list.Add(line);
            }
        }

        public static string Pick(params string[] sections)
        {
            var pool = new List<string>();
            foreach (var s in sections)
                if (Lines.TryGetValue(s, out var list)) pool.AddRange(list);
            return pool.Count == 0 ? null : pool[UnityEngine.Random.Range(0, pool.Count)];
        }

        public static void Say(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            _text = text;
            _shownAt = Time.time;
            _duration = Mathf.Clamp(2.5f + text.Length * 0.06f, 3.5f, 7f);
        }

        public static void Clear() => _text = null;

        public static void Draw(Camera cam, Vector3 head)
        {
            if (!Showing || cam == null) return;
            var sp = cam.WorldToScreenPoint(head);
            if (sp.z <= 0f) return;

            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 17,
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = true,
                };
                _style.normal.textColor = Color.white;
                _boxStyle = new GUIStyle { border = new RectOffset(10, 10, 10, 10) };
                _boxStyle.normal.background = MakeRounded(32, 10);
            }

            float age = Time.time - _shownAt;
            float alpha = Mathf.Clamp01(age / 0.2f) * Mathf.Clamp01((_duration - age) / 0.4f);
            // Letters appear quickly
            int shown = Mathf.Min(_text.Length, (int)(age * 45f) + 1);
            string visible = _text.Substring(0, shown);

            float width = Mathf.Min(320f, _style.CalcSize(new GUIContent(_text)).x + 28f);
            float height = _style.CalcHeight(new GUIContent(_text), width - 20f) + 16f;
            float x = sp.x - width / 2f;
            float y = Screen.height - sp.y - height - 12f;

            var old = GUI.color;
            GUI.color = new Color(0.08f, 0.08f, 0.1f, 0.82f * alpha);
            var rect = new Rect(x, y, width, height);
            GUI.Box(rect, GUIContent.none, _boxStyle);
            // Tail under the box
            GUI.DrawTexture(new Rect(sp.x - 6f, y + height - 2f, 12f, 8f), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Label(new Rect(x + 10f, y + 8f, width - 20f, height - 16f), visible, _style);
            GUI.color = old;
        }

        // White rounded rectangle tinted by GUI.color
        private static Texture2D MakeRounded(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            for (int yy = 0; yy < size; yy++)
            for (int xx = 0; xx < size; xx++)
            {
                float cx = Mathf.Clamp(xx + 0.5f, radius, size - radius);
                float cy = Mathf.Clamp(yy + 0.5f, radius, size - radius);
                float d = Vector2.Distance(new Vector2(xx + 0.5f, yy + 0.5f), new Vector2(cx, cy));
                byte a = (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255);
                px[yy * size + xx] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }
    }
}
