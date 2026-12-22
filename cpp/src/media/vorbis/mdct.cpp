#include "media/vorbis/mdct.hpp"

#include <cmath>
#include <map>
#include <memory>
#include <mutex>

#include "media/vorbis/utils.hpp"

namespace microemu::media::vorbis {
namespace {
// Same float constant as the C# code; the twiddle arithmetic below is done in float as well.
constexpr float kPi = 3.14159265358979323846264f;

// C# passes the float angle to Math.Cos/Math.Sin, which take a double, then casts back to float.
float fcos(float x) { return static_cast<float>(std::cos(static_cast<double>(x))); }
float fsin(float x) { return static_cast<float>(std::sin(static_cast<double>(x))); }
}  // namespace

void Mdct::reverse(float* samples, int sample_count) {
    static std::mutex cache_mu;
    static std::map<int, std::unique_ptr<Mdct>> cache;
    Mdct* setup = nullptr;
    {
        std::lock_guard<std::mutex> lk(cache_mu);
        auto& slot = cache[sample_count];
        if (!slot) slot.reset(new Mdct(sample_count));
        setup = slot.get();
    }
    setup->calc_reverse(samples);
}

Mdct::Mdct(int n) : n_(n) {
    n2_ = n >> 1;
    n4_ = n2_ >> 1;
    n8_ = n4_ >> 1;
    ld_ = ilog(n) - 1;

    // Twiddle factors. The C# code evaluates the angles in float, so this does too.
    a_.assign(static_cast<std::size_t>(n2_), 0.0f);
    b_.assign(static_cast<std::size_t>(n2_), 0.0f);
    c_.assign(static_cast<std::size_t>(n4_), 0.0f);
    int k, k2;
    for (k = k2 = 0; k < n4_; ++k, k2 += 2) {
        a_[k2] = fcos(static_cast<float>(4 * k) * kPi / static_cast<float>(n));
        a_[k2 + 1] = -fsin(static_cast<float>(4 * k) * kPi / static_cast<float>(n));
        b_[k2] = fcos(static_cast<float>(k2 + 1) * kPi / static_cast<float>(n) / 2.0f) * 0.5f;
        b_[k2 + 1] = fsin(static_cast<float>(k2 + 1) * kPi / static_cast<float>(n) / 2.0f) * 0.5f;
    }
    for (k = k2 = 0; k < n8_; ++k, k2 += 2) {
        c_[k2] = fcos(static_cast<float>(2 * (k2 + 1)) * kPi / static_cast<float>(n));
        c_[k2 + 1] = -fsin(static_cast<float>(2 * (k2 + 1)) * kPi / static_cast<float>(n));
    }

    bitrev_.assign(static_cast<std::size_t>(n8_), 0);
    for (int i = 0; i < n8_; ++i) {
        bitrev_[i] = static_cast<std::uint16_t>(bit_reverse(static_cast<std::uint32_t>(i), ld_ - 3) << 2);
    }
    buf2_.assign(static_cast<std::size_t>(n2_), 0.0f);
}

void Mdct::calc_reverse(float* buffer) {
    float* buf2 = buf2_.data();
    const float* A = a_.data();
    const float* B = b_.data();
    const float* C = c_.data();
    float* u;
    float* v;

    // Copy and reflect the spectral data (step 0).
    {
        int d = n2_ - 2;  // buf2
        int AA = 0;       // A
        int e = 0;        // buffer
        const int e_stop = n2_;
        while (e != e_stop) {
            buf2[d + 1] = (buffer[e] * A[AA] - buffer[e + 2] * A[AA + 1]);
            buf2[d] = (buffer[e] * A[AA + 1] + buffer[e + 2] * A[AA]);
            d -= 2;
            AA += 2;
            e += 4;
        }

        e = n2_ - 3;
        while (d >= 0) {
            buf2[d + 1] = (-buffer[e + 2] * A[AA] - -buffer[e] * A[AA + 1]);
            buf2[d] = (-buffer[e + 2] * A[AA + 1] + -buffer[e] * A[AA]);
            d -= 2;
            AA += 2;
            e -= 4;
        }
    }

    // Symbolic names.
    u = buffer;
    v = buf2;

    // Step 2.
    {
        int AA = n2_ - 8;
        int e0 = n4_;
        int e1 = 0;
        int d0 = n4_;
        int d1 = 0;

        while (AA >= 0) {
            float v40_20, v41_21;

            v41_21 = v[e0 + 1] - v[e1 + 1];
            v40_20 = v[e0] - v[e1];
            u[d0 + 1] = v[e0 + 1] + v[e1 + 1];
            u[d0] = v[e0] + v[e1];
            u[d1 + 1] = v41_21 * A[AA + 4] - v40_20 * A[AA + 5];
            u[d1] = v40_20 * A[AA + 4] + v41_21 * A[AA + 5];

            v41_21 = v[e0 + 3] - v[e1 + 3];
            v40_20 = v[e0 + 2] - v[e1 + 2];
            u[d0 + 3] = v[e0 + 3] + v[e1 + 3];
            u[d0 + 2] = v[e0 + 2] + v[e1 + 2];
            u[d1 + 3] = v41_21 * A[AA] - v40_20 * A[AA + 1];
            u[d1 + 2] = v40_20 * A[AA] + v41_21 * A[AA + 1];

            AA -= 8;

            d0 += 4;
            d1 += 4;
            e0 += 4;
            e1 += 4;
        }
    }

    // Step 3.
    // Iteration 0.
    step3_iter0_loop(n_ >> 4, u, n2_ - 1 - n4_ * 0, -n8_);
    step3_iter0_loop(n_ >> 4, u, n2_ - 1 - n4_ * 1, -n8_);

    // Iteration 1.
    step3_inner_r_loop(n_ >> 5, u, n2_ - 1 - n8_ * 0, -(n_ >> 4), 16);
    step3_inner_r_loop(n_ >> 5, u, n2_ - 1 - n8_ * 1, -(n_ >> 4), 16);
    step3_inner_r_loop(n_ >> 5, u, n2_ - 1 - n8_ * 2, -(n_ >> 4), 16);
    step3_inner_r_loop(n_ >> 5, u, n2_ - 1 - n8_ * 3, -(n_ >> 4), 16);

    // Iterations 2 onwards.
    int l = 2;
    for (; l < ((ld_ - 3) >> 1); ++l) {
        const int k0 = n_ >> (l + 2);
        const int k0_2 = k0 >> 1;
        const int lim = 1 << (l + 1);
        for (int i = 0; i < lim; ++i) {
            step3_inner_r_loop(n_ >> (l + 4), u, n2_ - 1 - k0 * i, -k0_2, 1 << (l + 3));
        }
    }

    // Remaining iterations.
    for (; l < ld_ - 6; ++l) {
        const int k0 = n_ >> (l + 2);
        const int k1 = 1 << (l + 3);
        const int k0_2 = k0 >> 1;
        const int rlim = n_ >> (l + 6);
        const int lim = 1 << (l + 1);
        int i_off = n2_ - 1;
        int A0 = 0;

        for (int r = rlim; r > 0; --r) {
            step3_inner_s_loop(lim, u, i_off, -k0_2, A0, k1, k0);
            A0 += k1 * 4;
            i_off -= 8;
        }
    }

    // Combine some iteration steps.
    step3_inner_s_loop_ld654(n_ >> 5, u, n2_ - 1, n_);

    // Steps 4, 5 and 6.
    {
        int bit = 0;
        int d0 = n4_ - 4;  // v
        int d1 = n2_ - 4;  // v
        while (d0 >= 0) {
            int k4;

            k4 = bitrev_[bit];
            v[d1 + 3] = u[k4];
            v[d1 + 2] = u[k4 + 1];
            v[d0 + 3] = u[k4 + 2];
            v[d0 + 2] = u[k4 + 3];

            k4 = bitrev_[bit + 1];
            v[d1 + 1] = u[k4];
            v[d1] = u[k4 + 1];
            v[d0 + 1] = u[k4 + 2];
            v[d0] = u[k4 + 3];

            d0 -= 4;
            d1 -= 4;
            bit += 2;
        }
    }

    // Step 7.
    {
        int c = 0;
        int d = 0;
        int e = n2_ - 4;

        while (d < e) {
            float a02, a11, b0, b1, b2, b3;

            a02 = v[d] - v[e + 2];
            a11 = v[d + 1] + v[e + 3];

            b0 = C[c + 1] * a02 + C[c] * a11;
            b1 = C[c + 1] * a11 - C[c] * a02;

            b2 = v[d] + v[e + 2];
            b3 = v[d + 1] - v[e + 3];

            v[d] = b2 + b0;
            v[d + 1] = b3 + b1;
            v[e + 2] = b2 - b0;
            v[e + 3] = b1 - b3;

            a02 = v[d + 2] - v[e];
            a11 = v[d + 3] + v[e + 1];

            b0 = C[c + 3] * a02 + C[c + 2] * a11;
            b1 = C[c + 3] * a11 - C[c + 2] * a02;

            b2 = v[d + 2] + v[e];
            b3 = v[d + 3] - v[e + 1];

            v[d + 2] = b2 + b0;
            v[d + 3] = b3 + b1;
            v[e] = b2 - b0;
            v[e + 1] = b1 - b3;

            c += 4;
            d += 4;
            e -= 4;
        }
    }

    // Step 8 and decode.
    {
        int b = n2_ - 8;  // B
        int e = n2_ - 8;  // buf2
        int d0 = 0;       // buffer
        int d1 = n2_ - 4; // buffer
        int d2 = n2_;     // buffer
        int d3 = n_ - 4;  // buffer
        while (e >= 0) {
            float p0, p1, p2, p3;

            p3 = buf2[e + 6] * B[b + 7] - buf2[e + 7] * B[b + 6];
            p2 = -buf2[e + 6] * B[b + 6] - buf2[e + 7] * B[b + 7];

            buffer[d0] = p3;
            buffer[d1 + 3] = -p3;
            buffer[d2] = p2;
            buffer[d3 + 3] = p2;

            p1 = buf2[e + 4] * B[b + 5] - buf2[e + 5] * B[b + 4];
            p0 = -buf2[e + 4] * B[b + 4] - buf2[e + 5] * B[b + 5];

            buffer[d0 + 1] = p1;
            buffer[d1 + 2] = -p1;
            buffer[d2 + 1] = p0;
            buffer[d3 + 2] = p0;

            p3 = buf2[e + 2] * B[b + 3] - buf2[e + 3] * B[b + 2];
            p2 = -buf2[e + 2] * B[b + 2] - buf2[e + 3] * B[b + 3];

            buffer[d0 + 2] = p3;
            buffer[d1 + 1] = -p3;
            buffer[d2 + 2] = p2;
            buffer[d3 + 1] = p2;

            p1 = buf2[e] * B[b + 1] - buf2[e + 1] * B[b];
            p0 = -buf2[e] * B[b] - buf2[e + 1] * B[b + 1];

            buffer[d0 + 3] = p1;
            buffer[d1] = -p1;
            buffer[d2 + 3] = p0;
            buffer[d3] = p0;

            b -= 8;
            e -= 8;
            d0 += 4;
            d2 += 4;
            d1 -= 4;
            d3 -= 4;
        }
    }
}

void Mdct::step3_iter0_loop(int n, float* e, int i_off, int k_off) {
    const float* A = a_.data();
    int ee0 = i_off;
    int ee2 = ee0 + k_off;
    int a = 0;
    float k00_20, k01_21;
    for (int i = n >> 2; i > 0; --i) {
        k00_20 = e[ee0] - e[ee2];
        k01_21 = e[ee0 - 1] - e[ee2 - 1];
        e[ee0] += e[ee2];
        e[ee0 - 1] += e[ee2 - 1];
        e[ee2] = k00_20 * A[a] - k01_21 * A[a + 1];
        e[ee2 - 1] = k01_21 * A[a] + k00_20 * A[a + 1];
        a += 8;

        k00_20 = e[ee0 - 2] - e[ee2 - 2];
        k01_21 = e[ee0 - 3] - e[ee2 - 3];
        e[ee0 - 2] += e[ee2 - 2];
        e[ee0 - 3] += e[ee2 - 3];
        e[ee2 - 2] = k00_20 * A[a] - k01_21 * A[a + 1];
        e[ee2 - 3] = k01_21 * A[a] + k00_20 * A[a + 1];
        a += 8;

        k00_20 = e[ee0 - 4] - e[ee2 - 4];
        k01_21 = e[ee0 - 5] - e[ee2 - 5];
        e[ee0 - 4] += e[ee2 - 4];
        e[ee0 - 5] += e[ee2 - 5];
        e[ee2 - 4] = k00_20 * A[a] - k01_21 * A[a + 1];
        e[ee2 - 5] = k01_21 * A[a] + k00_20 * A[a + 1];
        a += 8;

        k00_20 = e[ee0 - 6] - e[ee2 - 6];
        k01_21 = e[ee0 - 7] - e[ee2 - 7];
        e[ee0 - 6] += e[ee2 - 6];
        e[ee0 - 7] += e[ee2 - 7];
        e[ee2 - 6] = k00_20 * A[a] - k01_21 * A[a + 1];
        e[ee2 - 7] = k01_21 * A[a] + k00_20 * A[a + 1];
        a += 8;

        ee0 -= 8;
        ee2 -= 8;
    }
}

void Mdct::step3_inner_r_loop(int lim, float* e, int d0, int k_off, int k1) {
    const float* A = a_.data();
    float k00_20, k01_21;
    int e0 = d0;
    int e2 = e0 + k_off;
    int a = 0;

    for (int i = lim >> 2; i > 0; --i) {
        k00_20 = e[e0] - e[e2];
        k01_21 = e[e0 - 1] - e[e2 - 1];
        e[e0] += e[e2];
        e[e0 - 1] += e[e2 - 1];
        e[e2] = k00_20 * A[a] - k01_21 * A[a + 1];
        e[e2 - 1] = k01_21 * A[a] + k00_20 * A[a + 1];
        a += k1;

        k00_20 = e[e0 - 2] - e[e2 - 2];
        k01_21 = e[e0 - 3] - e[e2 - 3];
        e[e0 - 2] += e[e2 - 2];
        e[e0 - 3] += e[e2 - 3];
        e[e2 - 2] = k00_20 * A[a] - k01_21 * A[a + 1];
        e[e2 - 3] = k01_21 * A[a] + k00_20 * A[a + 1];
        a += k1;

        k00_20 = e[e0 - 4] - e[e2 - 4];
        k01_21 = e[e0 - 5] - e[e2 - 5];
        e[e0 - 4] += e[e2 - 4];
        e[e0 - 5] += e[e2 - 5];
        e[e2 - 4] = k00_20 * A[a] - k01_21 * A[a + 1];
        e[e2 - 5] = k01_21 * A[a] + k00_20 * A[a + 1];
        a += k1;

        k00_20 = e[e0 - 6] - e[e2 - 6];
        k01_21 = e[e0 - 7] - e[e2 - 7];
        e[e0 - 6] += e[e2 - 6];
        e[e0 - 7] += e[e2 - 7];
        e[e2 - 6] = k00_20 * A[a] - k01_21 * A[a + 1];
        e[e2 - 7] = k01_21 * A[a] + k00_20 * A[a + 1];
        a += k1;

        e0 -= 8;
        e2 -= 8;
    }
}

void Mdct::step3_inner_s_loop(int n, float* e, int i_off, int k_off, int a, int a_off, int k0) {
    const float* A = a_.data();
    const float A0 = A[a];
    const float A1 = A[a + 1];
    const float A2 = A[a + a_off];
    const float A3 = A[a + a_off + 1];
    const float A4 = A[a + a_off * 2];
    const float A5 = A[a + a_off * 2 + 1];
    const float A6 = A[a + a_off * 3];
    const float A7 = A[a + a_off * 3 + 1];

    float k00, k11;
    int ee0 = i_off;
    int ee2 = ee0 + k_off;

    for (int i = n; i > 0; --i) {
        k00 = e[ee0] - e[ee2];
        k11 = e[ee0 - 1] - e[ee2 - 1];
        e[ee0] += e[ee2];
        e[ee0 - 1] += e[ee2 - 1];
        e[ee2] = k00 * A0 - k11 * A1;
        e[ee2 - 1] = k11 * A0 + k00 * A1;

        k00 = e[ee0 - 2] - e[ee2 - 2];
        k11 = e[ee0 - 3] - e[ee2 - 3];
        e[ee0 - 2] += e[ee2 - 2];
        e[ee0 - 3] += e[ee2 - 3];
        e[ee2 - 2] = k00 * A2 - k11 * A3;
        e[ee2 - 3] = k11 * A2 + k00 * A3;

        k00 = e[ee0 - 4] - e[ee2 - 4];
        k11 = e[ee0 - 5] - e[ee2 - 5];
        e[ee0 - 4] += e[ee2 - 4];
        e[ee0 - 5] += e[ee2 - 5];
        e[ee2 - 4] = k00 * A4 - k11 * A5;
        e[ee2 - 5] = k11 * A4 + k00 * A5;

        k00 = e[ee0 - 6] - e[ee2 - 6];
        k11 = e[ee0 - 7] - e[ee2 - 7];
        e[ee0 - 6] += e[ee2 - 6];
        e[ee0 - 7] += e[ee2 - 7];
        e[ee2 - 6] = k00 * A6 - k11 * A7;
        e[ee2 - 7] = k11 * A6 + k00 * A7;

        ee0 -= k0;
        ee2 -= k0;
    }
}

void Mdct::step3_inner_s_loop_ld654(int n, float* e, int i_off, int base_n) {
    const float* A = a_.data();
    const int a_off = base_n >> 3;
    const float A2 = A[a_off];
    int z = i_off;
    const int base = z - 16 * n;

    while (z > base) {
        float k00, k11;

        k00 = e[z] - e[z - 8];
        k11 = e[z - 1] - e[z - 9];
        e[z] += e[z - 8];
        e[z - 1] += e[z - 9];
        e[z - 8] = k00;
        e[z - 9] = k11;

        k00 = e[z - 2] - e[z - 10];
        k11 = e[z - 3] - e[z - 11];
        e[z - 2] += e[z - 10];
        e[z - 3] += e[z - 11];
        e[z - 10] = (k00 + k11) * A2;
        e[z - 11] = (k11 - k00) * A2;

        k00 = e[z - 12] - e[z - 4];
        k11 = e[z - 5] - e[z - 13];
        e[z - 4] += e[z - 12];
        e[z - 5] += e[z - 13];
        e[z - 12] = k11;
        e[z - 13] = k00;

        k00 = e[z - 14] - e[z - 6];
        k11 = e[z - 7] - e[z - 15];
        e[z - 6] += e[z - 14];
        e[z - 7] += e[z - 15];
        e[z - 14] = (k00 + k11) * A2;
        e[z - 15] = (k00 - k11) * A2;

        iter_54(e, z);
        iter_54(e, z - 8);

        z -= 16;
    }
}

void Mdct::iter_54(float* e, int z) {
    float k00, k11, k22, k33;
    float y0, y1, y2, y3;

    k00 = e[z] - e[z - 4];
    y0 = e[z] + e[z - 4];
    y2 = e[z - 2] + e[z - 6];
    k22 = e[z - 2] - e[z - 6];

    e[z] = y0 + y2;
    e[z - 2] = y0 - y2;

    k33 = e[z - 3] - e[z - 7];

    e[z - 4] = k00 + k33;
    e[z - 6] = k00 - k33;

    k11 = e[z - 1] - e[z - 5];
    y1 = e[z - 1] + e[z - 5];
    y3 = e[z - 3] + e[z - 7];

    e[z - 1] = y1 + y3;
    e[z - 3] = y1 - y3;
    e[z - 5] = k11 - k22;
    e[z - 7] = k11 + k22;
}

}  // namespace microemu::media::vorbis
