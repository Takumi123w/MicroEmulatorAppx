// Inverse MDCT used by the Vorbis decoder. Port of uwp-template/Media/Vorbis/Mdct.cs.
//
// The C# version caches one setup per size and keeps a scratch buffer per setup. The C++ port
// keeps the same cache under a mutex. The scratch buffer assumes single-threaded decoding,
// as the C# port does.
#pragma once

#include <cstdint>
#include <vector>

namespace microemu::media::vorbis {

class Mdct {
public:
    // Reverses and inverse-transforms `sample_count` spectral values in place.
    static void reverse(float* samples, int sample_count);

private:
    explicit Mdct(int n);
    void calc_reverse(float* buffer);

    void step3_iter0_loop(int n, float* e, int i_off, int k_off);
    void step3_inner_r_loop(int lim, float* e, int d0, int k_off, int k1);
    void step3_inner_s_loop(int n, float* e, int i_off, int k_off, int a, int a_off, int k0);
    void step3_inner_s_loop_ld654(int n, float* e, int i_off, int base_n);
    static void iter_54(float* e, int z);

    int n_, n2_, n4_, n8_, ld_;
    std::vector<float> a_, b_, c_;
    std::vector<std::uint16_t> bitrev_;
    std::vector<float> buf2_;
};

}  // namespace microemu::media::vorbis
