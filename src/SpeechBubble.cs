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

        private static GUIStyle _style;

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

        private const int Tail = 18;
        private static Texture2D _tex;
        private static string _texFor;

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
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = true,
                };
                _style.normal.textColor = Color.black;
            }

            var content = new GUIContent(_text);
            float width = Mathf.Min(340f, _style.CalcSize(content).x + 34f);
            float height = _style.CalcHeight(content, width - 26f) + 20f;
            if (_tex == null || _texFor != _text || _tex.width != (int)width)
            {
                if (_tex != null) UnityEngine.Object.Destroy(_tex);
                _tex = MakeBubble((int)width, (int)height);
                _texFor = _text;
            }

            float age = Time.time - _shownAt;
            float alpha = Mathf.Clamp01(age / 0.2f) * Mathf.Clamp01((_duration - age) / 0.4f);
            // Letters appear quickly
            int shown = Mathf.Min(_text.Length, (int)(age * 45f) + 1);

            float x = Mathf.Round(sp.x - _tex.width / 2f);
            float y = Mathf.Round(Screen.height - sp.y - _tex.height);
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(new Rect(x, y, _tex.width, _tex.height), _tex);
            // Pad unshown letters so the text does not shift while typing
            string visible = _text.Substring(0, shown) + "<color=#00000000>" + _text.Substring(shown) + "</color>";
            _style.richText = true;
            GUI.Label(new Rect(x + 13f, y + 10f, _tex.width - 26f, _tex.height - Tail - 20f), visible, _style);
            GUI.color = old;
        }

        // One shape made of a rounded box and a tail with a black outline
        private static Texture2D MakeBubble(int w, int h)
        {
            int H = h + Tail;
            var tex = new Texture2D(w, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * H];
            const int ss = 3;
            for (int y = 0; y < H; y++)
            for (int x = 0; x < w; x++)
            {
                int outer = 0, inner = 0;
                for (int sy = 0; sy < ss; sy++)
                for (int sx = 0; sx < ss; sx++)
                {
                    float fx = x + (sx + 0.5f) / ss, fy = y + (sy + 0.5f) / ss;
                    if (Inside(fx, fy, w, H, 0f)) outer++;
                    if (Inside(fx, fy, w, H, 2.5f)) inner++;
                }
                float a = outer / (float)(ss * ss);
                float white = outer == 0 ? 0f : inner / (float)outer;
                byte c = (byte)(white * 255);
                px[y * w + x] = new Color32(c, c, c, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        // Texture rows start at the bottom so the tail sits at y 0
        private static bool Inside(float x, float y, int w, int H, float inset)
        {
            const float r = 12f;
            float left = inset, right = w - inset, bottom = Tail + inset, top = H - inset;
            if (x >= left && x <= right && y >= bottom && y <= top)
            {
                float cx = Mathf.Clamp(x, left + r, right - r), cy = Mathf.Clamp(y, bottom + r, top - r);
                if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) return true;
            }
            // Tail triangle reaching into the box so the two join
            float mid = w / 2f;
            var a = new Vector2(mid - 13f, Tail + 6f);
            var b = new Vector2(mid + 13f, Tail + 6f);
            var c = new Vector2(mid - 4f, 0f);
            return EdgeDist(a, b, x, y) >= inset && EdgeDist(b, c, x, y) >= inset && EdgeDist(c, a, x, y) >= inset;
        }

        // Signed distance to an edge with positive inside a clockwise triangle
        private static float EdgeDist(Vector2 p0, Vector2 p1, float x, float y)
        {
            var e = p1 - p0;
            var n = new Vector2(e.y, -e.x).normalized;
            return Vector2.Dot(new Vector2(x, y) - p0, n);
        }
    }
}
