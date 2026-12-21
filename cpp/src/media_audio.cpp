#include "microemu_cxx.hpp"

#include <algorithm>
#include <cmath>

namespace microemu::cxx {

void EmulatorEngine::media_set_spec(AudioSampleSpec spec) {
    audio_spec_.sample_rate = spec.sample_rate > 0 ? spec.sample_rate : 44100;
    audio_spec_.channels = (spec.channels == 2) ? 2 : 1;
    audio_spec_.bits_per_sample = 16;
}

void EmulatorEngine::media_mix_tone(double freq_hz, double duration_sec, float gain) {
    if (duration_sec <= 0.0 || freq_hz <= 0.0) {
        return;
    }
    const std::size_t frames = static_cast<std::size_t>(duration_sec * static_cast<double>(audio_spec_.sample_rate));
    const std::size_t total = frames * static_cast<std::size_t>(audio_spec_.channels);
    pcm_.resize(total, 0);

    constexpr double kTwoPi = 6.28318530717958647692;
    const float clamped_gain = std::clamp(gain, 0.0f, 1.0f);

    for (std::size_t f = 0; f < frames; ++f) {
        const double t = static_cast<double>(f) / static_cast<double>(audio_spec_.sample_rate);
        const float sample = static_cast<float>(std::sin(kTwoPi * freq_hz * t)) * clamped_gain;
        const std::int16_t pcm_val = static_cast<std::int16_t>(std::clamp(sample * 32767.0f, -32768.0f, 32767.0f));
        for (int c = 0; c < audio_spec_.channels; ++c) {
            pcm_[f * static_cast<std::size_t>(audio_spec_.channels) + static_cast<std::size_t>(c)] = pcm_val;
        }
    }
}

}  // namespace microemu::cxx
