// Ogg Vorbis -> 16-bit PCM WAV, using the vendored NVorbis decoder in Media/Vorbis
// (Ms-PL, see LICENSE-NVorbis.txt). Windows 10 Mobile's MediaElement cannot play
// Ogg Vorbis, so J2ME streams using audio/ogg are converted before playback.
using System;
using System.IO;
using NVorbis;

namespace MicroEmu.Media
{
    public static class VorbisDecoder
    {
        private const int MaxSeconds = 180;

        public static bool IsVorbis(byte[] data, string contentType)
        {
            if (data != null && data.Length >= 4 &&
                data[0] == 'O' && data[1] == 'g' && data[2] == 'g' && data[3] == 'S')
                return true;
            if (!string.IsNullOrEmpty(contentType) &&
                (contentType.IndexOf("ogg", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 contentType.IndexOf("vorbis", StringComparison.OrdinalIgnoreCase) >= 0))
                return data != null && data.Length >= 4 &&
                       data[0] == 'O' && data[1] == 'g' && data[2] == 'g' && data[3] == 'S';
            return false;
        }

        public static byte[] DecodeToWav(byte[] data)
        {
            if (data == null || data.Length < 4) return null;
            try
            {
                using (var input = new MemoryStream(data, false))
                using (var reader = new VorbisReader(input, false))
                {
                    int channels = reader.Channels;
                    int sampleRate = reader.SampleRate;
                    if (channels <= 0 || channels > 8 || sampleRate <= 0) return null;

                    int maxSamples = sampleRate * channels * MaxSeconds;
                    float[] buffer = new float[sampleRate * channels / 4]; // 0.25 s
                    if (buffer.Length < channels) buffer = new float[channels];
                    short[] pcm = new short[Math.Min(maxSamples, 65536)];
                    int written = 0;

                    int read;
                    while ((read = reader.ReadSamples(buffer, 0, buffer.Length)) > 0)
                    {
                        if (read > maxSamples - written) read = maxSamples - written;
                        if (read <= 0) break;
                        if (written + read > pcm.Length)
                        {
                            long grow = Math.Min((long)maxSamples, Math.Max((long)pcm.Length * 2L, (long)written + read));
                            Array.Resize(ref pcm, (int)grow);
                        }
                        for (int i = 0; i < read; i++)
                        {
                            float v = buffer[i];
                            if (v > 1f) v = 1f;
                            else if (v < -1f) v = -1f;
                            pcm[written + i] = (short)(v < 0 ? v * 32768 : v * 32767);
                        }
                        written += read;
                    }
                    if (written == 0) return null;
                    if (written != pcm.Length) Array.Resize(ref pcm, written);
                    return AudioConverter.PcmToWav(pcm, sampleRate, channels);
                }
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
