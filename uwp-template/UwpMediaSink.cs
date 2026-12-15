using System;
using System.Collections.Generic;
using System.IO;
using Windows.Storage.Streams;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using MicroEmu.Interp;
using MicroEmu.Media;

namespace LumiaApp
{
    internal sealed class UwpMediaSink : IPlayerMediaSink
    {
        private const int MaxActivePlayers = 8;

        private sealed class PlayerSlot
        {
            public MediaElement Element;
            public MemoryStream BackingStream;
            public IRandomAccessStream RandomStream;
            public byte[] SourceBytes;
            public byte[] PreparedBytes;
            public string PreparedMime;
            public int RemainingLoops;
        }

        private readonly CoreDispatcher _dispatcher;
        private readonly Panel _hostPanel;
        private readonly Dictionary<Player, PlayerSlot> _slots = new Dictionary<Player, PlayerSlot>();
        private readonly List<Player> _order = new List<Player>();

        private MediaElement _toneElement;
        private MemoryStream _toneStream;
        private IRandomAccessStream _toneRandomStream;

        public UwpMediaSink(CoreDispatcher dispatcher, Panel hostPanel)
        {
            _dispatcher = dispatcher;
            _hostPanel = hostPanel;
        }

        public void PlayTone(int note, int durationMs, int volume)
        {
            byte[] wav = ToneSynth.BuildToneWav(note, durationMs, volume);
            if (wav == null) return;
            RunOnUi(() =>
            {
                if (_hostPanel == null) return;
                if (_toneElement == null)
                {
                    _toneElement = new MediaElement { AutoPlay = true };
                    _toneElement.MediaFailed += (s, e) =>
                        Vm.Log("[Media] Tone playback failed: " + e.ErrorMessage);
                    _hostPanel.Children.Add(_toneElement);
                }
                else
                {
                    _toneElement.Stop();
                }

                DisposeStreamPair(ref _toneRandomStream, ref _toneStream);
                _toneStream = new MemoryStream();
                _toneStream.Write(wav, 0, wav.Length);
                _toneStream.Position = 0;
                _toneRandomStream = _toneStream.AsRandomAccessStream();
                _toneElement.Volume = Math.Max(0.0, Math.Min(1.0, volume / 100.0));
                _toneElement.IsLooping = false;
                _toneElement.SetSource(_toneRandomStream, "audio/wav");
                _toneElement.Play();
            });
        }

        public void StartStream(Stream stream, string locator, string contentType)
        {
            byte[] data = null;
            if (stream != null && stream != Stream.Null)
            {
                try
                {
                    if (stream.CanSeek) stream.Position = 0;
                    var ms = new MemoryStream();
                    stream.CopyTo(ms);
                    data = ms.ToArray();
                }
                catch { }
            }
            StartPlayer(null, data, locator, contentType, 1, 80, false);
        }

        public void StopStream()
        {
            StopAll();
        }

        public void StartPlayer(Player player, byte[] data, string locator, string contentType, int loopCount, int volume, bool muted)
        {
            if (data == null && string.IsNullOrEmpty(locator)) return;

            byte[] playBytes = data;
            string mime = DetectMimeType(data, locator, contentType);
            string hdr = data != null && data.Length > 0
                ? BitConverter.ToString(data, 0, Math.Min(8, data.Length))
                : "none";
            int scanOffset;
            AudioKind scanned = AudioFormatScanner.Scan(data, contentType, out scanOffset);
            Vm.Log("[Media] Start: mime=" + (mime ?? "null") + " req=" + (contentType ?? "null") +
                   " scan=" + AudioFormatScanner.Name(scanned) + "@" + scanOffset +
                   " loc=" + (locator ?? "stream") + " len=" + (data != null ? data.Length : 0) +
                   " hdr=" + hdr + " loop=" + loopCount);

            PlayerSlot existingSlot = null;
            if (player != null) _slots.TryGetValue(player, out existingSlot);

            if (existingSlot != null && existingSlot.PreparedBytes != null && ReferenceEquals(data, existingSlot.SourceBytes))
            {
                playBytes = existingSlot.PreparedBytes;
                mime = existingSlot.PreparedMime;
            }
            else if (playBytes != null)
            {
                // Formats Windows 10 Mobile cannot play (tone sequences, MIDI, AMR,
                // Vorbis, raw ADTS AAC) are converted into a playable format here.
                AudioConversionResult converted = AudioConverter.Convert(playBytes, mime, contentType);
                if (converted != null)
                {
                    Vm.Log("[Media] Convert " + (contentType ?? "?") + " -> " + converted.Format +
                           " (" + playBytes.Length + " -> " + converted.Bytes.Length + " bytes)");
                    playBytes = converted.Bytes;
                    mime = converted.Mime;
                }
            }

            RunOnUi(() =>
            {
                if (_hostPanel == null) return;

                PlayerSlot slot = null;
                if (player != null) _slots.TryGetValue(player, out slot);

                if (slot == null)
                {
                    if (player != null && _order.Count >= MaxActivePlayers)
                    {
                        Player oldest = _order[0];
                        _order.RemoveAt(0);
                        RemoveSlot(oldest);
                    }
                    var el = new MediaElement { AutoPlay = true };
                    slot = new PlayerSlot { Element = el };
                    el.MediaFailed += (s, e) =>
                        Vm.Log("[Media] Playback failed (" + (mime ?? "unknown") + "): " + e.ErrorMessage);
                    el.MediaEnded += (s, e) =>
                    {
                        if (slot.RemainingLoops > 1)
                        {
                            slot.RemainingLoops--;
                            el.Position = TimeSpan.Zero;
                            el.Play();
                            return;
                        }
                        if (player != null) player.RaiseEvent("endOfMedia");
                    };
                    _hostPanel.Children.Add(el);
                    if (player != null)
                    {
                        _slots[player] = slot;
                        _order.Add(player);
                    }
                }
                else
                {
                    slot.Element.Stop();
                }

                slot.Element.Volume = Math.Max(0.0, Math.Min(1.0, volume / 100.0));
                slot.Element.IsMuted = muted;
                slot.Element.IsLooping = (loopCount == -1);
                slot.RemainingLoops = loopCount > 1 ? loopCount : 1;

                if (playBytes != null)
                {
                    DisposeStreamPair(ref slot.RandomStream, ref slot.BackingStream);
                    slot.SourceBytes = data;
                    slot.PreparedBytes = playBytes;
                    slot.PreparedMime = mime;
                    // A writable, rewound MemoryStream is the most reliable input for
                    // MediaElement.SetSource on Windows 10 Mobile.
                    slot.BackingStream = new MemoryStream();
                    slot.BackingStream.Write(playBytes, 0, playBytes.Length);
                    slot.BackingStream.Position = 0;
                    slot.RandomStream = slot.BackingStream.AsRandomAccessStream();
                    slot.Element.SetSource(slot.RandomStream, mime ?? "audio/wav");
                    slot.Element.Play();
                }
                else if (!string.IsNullOrEmpty(locator))
                {
                    Uri uri;
                    if (Uri.TryCreate(locator, UriKind.Absolute, out uri))
                    {
                        slot.Element.Source = uri;
                        slot.Element.Play();
                    }
                }
            });
        }

        public void StopPlayer(Player player)
        {
            if (player == null) return;
            RunOnUi(() =>
            {
                PlayerSlot slot;
                if (_slots.TryGetValue(player, out slot) && slot.Element != null)
                {
                    slot.RemainingLoops = 1;
                    slot.Element.Stop();
                }
            });
        }

        public void UpdatePlayerVolume(Player player, int volume, bool muted)
        {
            if (player == null) return;
            RunOnUi(() =>
            {
                PlayerSlot slot;
                if (_slots.TryGetValue(player, out slot) && slot.Element != null)
                {
                    slot.Element.Volume = Math.Max(0.0, Math.Min(1.0, volume / 100.0));
                    slot.Element.IsMuted = muted;
                }
            });
        }

        public void ClosePlayer(Player player)
        {
            if (player == null) return;
            RunOnUi(() =>
            {
                _order.Remove(player);
                RemoveSlot(player);
            });
        }

        public void StopAll()
        {
            RunOnUi(() =>
            {
                if (_toneElement != null)
                {
                    _toneElement.Stop();
                    if (_hostPanel != null) _hostPanel.Children.Remove(_toneElement);
                    _toneElement = null;
                }
                DisposeStreamPair(ref _toneRandomStream, ref _toneStream);

                foreach (var kv in _slots)
                {
                    if (kv.Value.Element != null)
                    {
                        kv.Value.Element.Stop();
                        if (_hostPanel != null) _hostPanel.Children.Remove(kv.Value.Element);
                    }
                    DisposeStreamPair(ref kv.Value.RandomStream, ref kv.Value.BackingStream);
                }
                _slots.Clear();
                _order.Clear();
            });
        }

        private void RemoveSlot(Player player)
        {
            PlayerSlot slot;
            if (!_slots.TryGetValue(player, out slot)) return;
            _slots.Remove(player);
            if (slot.Element != null)
            {
                slot.Element.Stop();
                if (_hostPanel != null) _hostPanel.Children.Remove(slot.Element);
            }
            DisposeStreamPair(ref slot.RandomStream, ref slot.BackingStream);
        }

        private static void DisposeStreamPair(ref IRandomAccessStream randomStream, ref MemoryStream backing)
        {
            if (randomStream != null)
            {
                try { randomStream.Dispose(); } catch { }
                randomStream = null;
            }
            if (backing != null)
            {
                try { backing.Dispose(); } catch { }
                backing = null;
            }
        }

        private void RunOnUi(DispatchedHandler action)
        {
            if (_dispatcher == null || _dispatcher.HasThreadAccess)
            {
                action();
                return;
            }
            var _ = _dispatcher.RunAsync(CoreDispatcherPriority.Normal, action);
        }

        private static string DetectMimeType(byte[] data, string locator, string contentType)
        {
            if (data != null && data.Length >= 4)
            {
                if (data[0] == 'R' && data[1] == 'I' && data[2] == 'F' && data[3] == 'F')
                    return "audio/wav";
                if (data[0] == 'M' && data[1] == 'T' && data[2] == 'h' && data[3] == 'd')
                    return "audio/midi";
                if ((data[0] == 'I' && data[1] == 'D' && data[2] == '3') ||
                    (data[0] == 0xFF && (data[1] & 0xE0) == 0xE0 && (data[1] & 0x06) != 0))
                    return "audio/mpeg";
                if ((data[0] == 'A' && data[1] == 'D' && data[2] == 'I' && data[3] == 'F') ||
                    (data[0] == 0xFF && (data[1] & 0xF6) == 0xF0))
                    return "audio/aac";
                if (data[0] == 'O' && data[1] == 'g' && data[2] == 'g' && data[3] == 'S')
                    return "audio/ogg";
                if (data.Length >= 8 && data[4] == 'f' && data[5] == 't' && data[6] == 'y' && data[7] == 'p')
                    return "audio/mp4";
                if (data[0] == '#' && data[1] == '!' && data[2] == 'A' && data[3] == 'M')
                    return "audio/amr";
            }
            if (!string.IsNullOrEmpty(contentType))
            {
                if (contentType.Equals("audio/x-wav", StringComparison.OrdinalIgnoreCase) ||
                    contentType.Equals("audio/wave", StringComparison.OrdinalIgnoreCase))
                    return "audio/wav";
                if (contentType.Equals("audio/mp3", StringComparison.OrdinalIgnoreCase))
                    return "audio/mpeg";
                if (contentType.Equals("audio/x-aac", StringComparison.OrdinalIgnoreCase))
                    return "audio/aac";
                return contentType;
            }
            if (!string.IsNullOrEmpty(locator))
            {
                string lower = locator.ToLowerInvariant();
                if (lower.EndsWith(".wav")) return "audio/wav";
                if (lower.EndsWith(".mp3")) return "audio/mpeg";
                if (lower.EndsWith(".aac")) return "audio/aac";
                if (lower.EndsWith(".m4a") || lower.EndsWith(".mp4")) return "audio/mp4";
                if (lower.EndsWith(".ogg")) return "audio/ogg";
                if (lower.EndsWith(".mid") || lower.EndsWith(".midi")) return "audio/midi";
                if (lower.EndsWith(".amr")) return "audio/amr";
            }
            return "audio/wav";
        }
    }
}
