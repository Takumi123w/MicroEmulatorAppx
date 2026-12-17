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
        // Bound cached MediaElement/stream slots so low-RAM phones (512 MB Lumia 520) don't run out of memory.
        private const int MaxCachedSounds = 16;

        // Identifies a sound by its bytes. Games (Gameloft especially) create a fresh
        // Player for the same short WAV on every effect, so identical buffers must
        // share one MediaElement instead of creating/destroying one each time.
        private struct AudioKey : IEquatable<AudioKey>
        {
            public uint Hash;
            public int Length;
            public bool Equals(AudioKey other) { return Hash == other.Hash && Length == other.Length; }
            public override bool Equals(object obj) { return obj is AudioKey && Equals((AudioKey)obj); }
            public override int GetHashCode() { return Length ^ (int)Hash; }

            public static AudioKey Of(byte[] data)
            {
                // 32-bit FNV-1a hash (faster on 32-bit ARM W10M).
                uint h = 2166136261u;
                for (int i = 0; i < data.Length; i++)
                {
                    h ^= data[i];
                    h *= 16777619u;
                }
                return new AudioKey { Hash = h, Length = data.Length };
            }
        }

        private sealed class PlayerSlot
        {
            public MediaElement Element;
            public MemoryStream BackingStream;
            public IRandomAccessStream RandomStream;
            public byte[] SourceBytes;
            public byte[] PreparedBytes;
            public string PreparedMime;
            public int RemainingLoops;
            public AudioKey Key;
            public bool Cached;
            public Player Owner;
            public MidiStream Midi;
            public NativeMidiPlayer NativeMidi;
        }

        private readonly CoreDispatcher _dispatcher;
        private readonly Panel _hostPanel;
        private readonly Dictionary<Player, PlayerSlot> _slots = new Dictionary<Player, PlayerSlot>();
        private readonly List<Player> _order = new List<Player>();
        private readonly Dictionary<AudioKey, PlayerSlot> _soundCache = new Dictionary<AudioKey, PlayerSlot>();
        private readonly List<AudioKey> _soundCacheOrder = new List<AudioKey>();
        private readonly HashSet<AudioKey> _loggedSounds = new HashSet<AudioKey>();

        private MediaElement _toneElement;
        private MemoryStream _toneStream;
        private IRandomAccessStream _toneRandomStream;

        public UwpMediaSink(CoreDispatcher dispatcher, Panel hostPanel)
        {
            _dispatcher = dispatcher;
            _hostPanel = hostPanel;
            NativeMidiPlayer.EnsureInitialized();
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
            int scanOffset;
            AudioKind scanned = AudioFormatScanner.Scan(data, contentType, out scanOffset);

            AudioKey key = data != null && data.Length <= 256 * 1024 ? AudioKey.Of(data) : default(AudioKey);
            bool isSound = data != null && key.Length > 0;

            // Games create a new Player for each effect; logging every one used to
            // flood the log (and the UI dispatcher) with hundreds of lines a second.
            if (isSound)
            {
                bool firstTime;
                lock (_loggedSounds) firstTime = _loggedSounds.Add(key);
                if (firstTime)
                {
                    string hdr = BitConverter.ToString(data, 0, Math.Min(8, data.Length));
                    Vm.Log("[Media] sound len=" + data.Length + " hdr=" + hdr);
                }
            }

            PlayerSlot existingSlot = null;
            if (player != null) _slots.TryGetValue(player, out existingSlot);

            PlayerSlot cachedSlot = null;
            if (isSound) lock (_soundCache) { _soundCache.TryGetValue(key, out cachedSlot); }

            // Play both SMF MIDI and headless raw MIDI with the incremental C# synth
            // instead of converting the whole file to a multi-megabyte WAV on the interpreter thread.
            bool isMidi = scanned == AudioKind.Midi || scanned == AudioKind.RawMidi;
            MidiStream midiStream = null;
            // Preferred: send the file's messages to the system synth (no audio rendered or converted).
            // Fallback when that synth is unavailable: MidiStream renders PCM on demand.
            List<NativeMidiPlayer.TimedMsg> nativeEvents = null;
            if (isMidi && data != null)
            {
                byte[] midiBytes = data;
                if (scanned == AudioKind.RawMidi)
                {
                    midiBytes = MidiSynth.WrapHeadlessSmf(data, scanOffset);
                }
                else if (scanOffset > 0 && scanOffset < data.Length)
                {
                    midiBytes = new byte[data.Length - scanOffset];
                    System.Buffer.BlockCopy(data, scanOffset, midiBytes, 0, midiBytes.Length); // qualified: Windows.Storage.Streams.Buffer clashes
                }
                if (midiBytes != null && NativeMidiPlayer.IsAvailable)
                    nativeEvents = NativeMidiPlayer.Parse(midiBytes);
                if (nativeEvents == null && midiBytes != null &&
                    (cachedSlot == null || cachedSlot.Midi == null) &&
                    (existingSlot == null || existingSlot.Midi == null))
                    midiStream = new MidiStream(midiBytes, 90);
            }

            if (existingSlot != null && existingSlot.PreparedBytes != null && ReferenceEquals(data, existingSlot.SourceBytes))
            {
                playBytes = existingSlot.PreparedBytes;
                mime = existingSlot.PreparedMime;
            }
            else if (cachedSlot != null && cachedSlot.PreparedBytes != null)
            {
                // Same sound already prepared: reuse its MediaElement and stream.
                playBytes = cachedSlot.PreparedBytes;
                mime = cachedSlot.PreparedMime;
            }
            else if (playBytes != null && !isMidi)
            {
                // Formats Windows 10 Mobile cannot play (tone sequences, AMR,
                // Vorbis, raw ADTS AAC) are converted into a playable format here.
                // SMF and raw MIDI are streamed by MidiStream instead.
                AudioConversionResult converted = AudioConverter.Convert(playBytes, mime, contentType);
                if (converted != null)
                {
                    playBytes = converted.Bytes;
                    mime = converted.Mime;
                }
            }

            RunOnUi(() =>
            {
                if (_hostPanel == null) return;

                PlayerSlot slot = null;
                bool reused = false;
                if (cachedSlot != null && cachedSlot.Element != null)
                {
                    slot = cachedSlot;
                    reused = true;
                    slot.Element.Stop();
                    slot.Element.Position = TimeSpan.Zero;
                }
                else if (existingSlot != null && existingSlot.Element != null)
                {
                    slot = existingSlot;
                    slot.Element.Stop();
                }
                else
                {
                    if (player != null && _order.Count >= MaxActivePlayers)
                    {
                        Player oldest = _order[0];
                        _order.RemoveAt(0);
                        RemoveSlot(oldest);
                    }
                    var el = new MediaElement { AutoPlay = true };
                    slot = new PlayerSlot { Element = el, Key = key, Cached = isSound, Midi = midiStream };
                    el.MediaFailed += (s, e) =>
                        Vm.Log("[Media] Playback failed: " + e.ErrorMessage);
                    el.MediaEnded += (s, e) =>
                    {
                        if (slot.RemainingLoops > 1)
                        {
                            slot.RemainingLoops--;
                            el.Position = TimeSpan.Zero;
                            el.Play();
                            return;
                        }
                        if (slot.Owner != null) slot.Owner.RaiseEvent("endOfMedia");
                    };
                    _hostPanel.Children.Add(el);
                    if (isSound)
                    {
                        PlayerSlot evicted = null;
                        lock (_soundCache)
                        {
                            if (_soundCacheOrder.Count >= MaxCachedSounds)
                            {
                                AudioKey oldKey = _soundCacheOrder[0];
                                _soundCacheOrder.RemoveAt(0);
                                if (_soundCache.TryGetValue(oldKey, out evicted))
                                    _soundCache.Remove(oldKey);
                            }
                            _soundCache[key] = slot;
                            _soundCacheOrder.Add(key);
                        }
                        if (evicted != null)
                        {
                            evicted.Cached = false;
                            if (evicted.Midi != null) { evicted.Midi.Dispose(); evicted.Midi = null; }
                            if (evicted.Element != null)
                            {
                                evicted.Element.Stop();
                                _hostPanel.Children.Remove(evicted.Element);
                            }
                            DisposeStreamPair(ref evicted.RandomStream, ref evicted.BackingStream);
                        }
                    }
                }

                if (slot.NativeMidi != null) { slot.NativeMidi.Dispose(); slot.NativeMidi = null; }
                slot.Owner = player;
                slot.Element.Volume = Math.Max(0.0, Math.Min(1.0, volume / 100.0));
                slot.Element.IsMuted = muted;
                slot.Element.IsLooping = (loopCount == -1);
                slot.RemainingLoops = loopCount > 1 ? loopCount : 1;

                if (nativeEvents != null)
                {
                    Player owner = player;
                    slot.NativeMidi = new NativeMidiPlayer(nativeEvents, () => RunOnUi(() =>
                    {
                        if (owner != null) owner.RaiseEvent("endOfMedia");
                    }));
                    slot.NativeMidi.Start(loopCount, volume, muted);
                    if (player != null)
                    {
                        _slots[player] = slot;
                        _order.Add(player);
                    }
                    return;
                }

                if (slot.Midi != null)
                {
                    slot.Midi.Position = 0;
                    slot.Element.SetSource(slot.Midi, "audio/wav");
                }
                else if (!reused && playBytes != null)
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
                }
                else if (playBytes == null && !string.IsNullOrEmpty(locator))
                {
                    Uri uri;
                    if (Uri.TryCreate(locator, UriKind.Absolute, out uri))
                        slot.Element.Source = uri;
                }
                slot.Element.Play();

                if (player != null)
                {
                    _slots[player] = slot;
                    _order.Add(player);
                }
            });
        }

        public void StopPlayer(Player player)
        {
            if (player == null) return;
            RunOnUi(() =>
            {
                PlayerSlot slot;
                if (_slots.TryGetValue(player, out slot))
                {
                    if (slot.NativeMidi != null) slot.NativeMidi.Stop();
                    if (slot.Element != null)
                    {
                        slot.RemainingLoops = 1;
                        slot.Element.Stop();
                    }
                }
            });
        }

        public void UpdatePlayerVolume(Player player, int volume, bool muted)
        {
            if (player == null) return;
            RunOnUi(() =>
            {
                PlayerSlot slot;
                if (_slots.TryGetValue(player, out slot))
                {
                    if (slot.NativeMidi != null) slot.NativeMidi.SetVolume(volume, muted);
                    if (slot.Element != null)
                    {
                        slot.Element.Volume = Math.Max(0.0, Math.Min(1.0, volume / 100.0));
                        slot.Element.IsMuted = muted;
                    }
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

                var slots = new HashSet<PlayerSlot>(_slots.Values);
                lock (_soundCache) foreach (var kv in _soundCache) slots.Add(kv.Value);
                foreach (var slot in slots)
                {
                    if (slot.Element != null)
                    {
                        slot.Element.Stop();
                        if (_hostPanel != null) _hostPanel.Children.Remove(slot.Element);
                    }
                    DisposeStreamPair(ref slot.RandomStream, ref slot.BackingStream);
                    if (slot.Midi != null) { slot.Midi.Dispose(); slot.Midi = null; }
                    if (slot.NativeMidi != null) { slot.NativeMidi.Dispose(); slot.NativeMidi = null; }
                }
                lock (_soundCache)
                {
                    _soundCache.Clear();
                    _soundCacheOrder.Clear();
                }
                lock (_loggedSounds) _loggedSounds.Clear();
                _slots.Clear();
                _order.Clear();
            });
        }

        private void RemoveSlot(Player player)
        {
            PlayerSlot slot;
            if (!_slots.TryGetValue(player, out slot)) return;
            _slots.Remove(player);
            // Cached sound elements are shared by every Player for that buffer;
            // closing one Player must not destroy the reusable element.
            if (slot.Cached) return;
            if (slot.Midi != null) { slot.Midi.Dispose(); slot.Midi = null; }
            if (slot.NativeMidi != null) { slot.NativeMidi.Dispose(); slot.NativeMidi = null; }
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
