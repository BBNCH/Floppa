using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Floppa
{
    internal static class WavLoader
    {
        public static AudioClip Load(string path)
        {
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length < 44 || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF" || Encoding.ASCII.GetString(bytes, 8, 4) != "WAVE")
                throw new Exception("Not a wav file");

            int channels = 1, rate = 44100, bits = 16, dataStart = -1, dataLength = 0;
            int pos = 12;
            while (pos + 8 <= bytes.Length)
            {
                string id = Encoding.ASCII.GetString(bytes, pos, 4);
                int size = BitConverter.ToInt32(bytes, pos + 4);
                if (id == "fmt ")
                {
                    channels = BitConverter.ToInt16(bytes, pos + 10);
                    rate = BitConverter.ToInt32(bytes, pos + 12);
                    bits = BitConverter.ToInt16(bytes, pos + 22);
                }
                else if (id == "data")
                {
                    dataStart = pos + 8;
                    dataLength = Math.Min(size, bytes.Length - dataStart);
                    break;
                }
                pos += 8 + size + (size & 1);
            }
            if (dataStart < 0) throw new Exception("No audio data");
            if (bits != 16) throw new Exception("Only 16 bit wav is supported");

            int frames = dataLength / 2 / channels;
            var data = new float[frames * channels];
            for (int i = 0; i < data.Length; i++)
                data[i] = BitConverter.ToInt16(bytes, dataStart + i * 2) / 32768f;

            var clip = AudioClip.Create(Path.GetFileName(path), frames, channels, rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return clip;
        }
    }
}
