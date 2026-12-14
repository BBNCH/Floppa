using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Floppa
{
    internal struct Stage
    {
        public float Xp;
        public string Title;
        public float HalfSize;

        public Stage(float xp, string title, float halfSize)
        {
            Xp = xp;
            Title = title;
            HalfSize = halfSize;
        }
    }

    internal class FloppaState
    {
        public static readonly Stage[] Stages =
        {
            new Stage(0, "Baby Floppa", 0.26f),
            new Stage(250, "Floppa", 0.36f),
            new Stage(900, "Elder Floppa", 0.52f),
        };

        public float Xp;
        public long LastUpdateTicks = DateTime.UtcNow.Ticks;
        public long BornTicks = DateTime.UtcNow.Ticks;
        public long LastPetTicks;
        public long LastFedTicks;

        public bool HasPosition;
        public float X, Y, Z, Yaw;
        public bool HasHome;
        public float HomeX, HomeY, HomeZ;
        public BuffType Buff = BuffType.None;

        public bool BuffActive => Buff != BuffType.None;

        // Bigger floppa means a stronger blessing
        public float BuffStageMultiplier => 1f + StageIndex * 0.5f;

        public int StageIndex
        {
            get
            {
                int s = 0;
                for (int i = 0; i < Stages.Length; i++)
                    if (Xp >= Stages[i].Xp) s = i;
                return s;
            }
        }

        public Stage CurrentStage => Stages[StageIndex];

        public float NextStageXp => StageIndex + 1 < Stages.Length ? Stages[StageIndex + 1].Xp : -1f;

        public int AgeDays => (int)TimeSpan.FromTicks(DateTime.UtcNow.Ticks - BornTicks).TotalDays;

        // Grows in real time with at most a day counted per absence
        public void Tick(float xpPerHour)
        {
            long now = DateTime.UtcNow.Ticks;
            double hours = TimeSpan.FromTicks(Math.Max(0, now - LastUpdateTicks)).TotalHours;
            LastUpdateTicks = now;
            if (hours > 0) Xp += (float)(Math.Min(hours, 24.0) * xpPerHour);
        }

        public void Save(string path)
        {
            var c = CultureInfo.InvariantCulture;
            var lines = new List<string>
            {
                "Xp=" + Xp.ToString(c),
                "LastUpdateTicks=" + LastUpdateTicks.ToString(c),
                "BornTicks=" + BornTicks.ToString(c),
                "LastPetTicks=" + LastPetTicks.ToString(c),
                "LastFedTicks=" + LastFedTicks.ToString(c),
                "HasPosition=" + (HasPosition ? "1" : "0"),
                "X=" + X.ToString(c),
                "Y=" + Y.ToString(c),
                "Z=" + Z.ToString(c),
                "Yaw=" + Yaw.ToString(c),
                "HasHome=" + (HasHome ? "1" : "0"),
                "HomeX=" + HomeX.ToString(c),
                "HomeY=" + HomeY.ToString(c),
                "HomeZ=" + HomeZ.ToString(c),
                "Buff=" + Buff,
            };
            var tmp = path + ".tmp";
            File.WriteAllLines(tmp, lines);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        public static FloppaState Load(string path)
        {
            var s = new FloppaState();
            if (!File.Exists(path)) return s;
            var c = CultureInfo.InvariantCulture;
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                int eq = line.IndexOf('=');
                if (eq < 0 || line[0] == '#') continue;
                var k = line.Substring(0, eq).Trim();
                var v = line.Substring(eq + 1).Trim();
                float.TryParse(v, NumberStyles.Float, c, out var f);
                long.TryParse(v, NumberStyles.Integer, c, out var l);
                switch (k)
                {
                    case "Xp": s.Xp = Math.Max(0, f); break;
                    case "LastUpdateTicks": if (l > 0) s.LastUpdateTicks = l; break;
                    case "BornTicks": if (l > 0) s.BornTicks = l; break;
                    case "LastPetTicks": s.LastPetTicks = l; break;
                    case "LastFedTicks": s.LastFedTicks = l; break;
                    case "HasPosition": s.HasPosition = v == "1"; break;
                    case "X": s.X = f; break;
                    case "Y": s.Y = f; break;
                    case "Z": s.Z = f; break;
                    case "Yaw": s.Yaw = f; break;
                    case "HasHome": s.HasHome = v == "1"; break;
                    case "HomeX": s.HomeX = f; break;
                    case "HomeY": s.HomeY = f; break;
                    case "HomeZ": s.HomeZ = f; break;
                    case "Buff": if (Enum.TryParse(v, out BuffType b)) s.Buff = b; break;
                }
            }
            return s;
        }
    }
}
