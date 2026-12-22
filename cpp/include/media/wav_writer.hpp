// Canonical PCM WAV writer (C# ToneSynth.WrapPcm16MonoWav and AudioConverter.PcmToWav).
#pragma once

#include "media/media_common.hpp"

#include <cstddef>
#include <cstdint>

namespace microemu::media {

// RIFF/WAVE with a 16-byte fmt chunk (format 1), then little-endian 16-bit samples.
// Header fields use 32-bit wrap-around, as the C# int arithmetic does.
Bytes build_pcm16_wav(const std::int16_t* samples, std::size_t count,
                      std::int32_t sample_rate, std::int32_t channels);

}  // namespace microemu::media
