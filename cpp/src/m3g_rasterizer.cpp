#include "microemu_cxx.hpp"

#include <algorithm>
#include <cmath>

namespace microemu::cxx {

void EmulatorEngine::m3g_clear_depth(float depth) {
    std::fill(depth_.begin(), depth_.end(), depth);
}

void EmulatorEngine::m3g_render_triangles(const std::vector<M3gVertex>& verts,
                                          const std::vector<std::uint32_t>& indices) {
    if (verts.empty() || indices.size() < 3) {
        return;
    }

    auto edge = [](float ax, float ay, float bx, float by, float px, float py) -> float {
        return (px - ax) * (by - ay) - (py - ay) * (bx - ax);
    };

    for (std::size_t i = 0; i + 2 < indices.size(); i += 3) {
        const std::uint32_t i0 = indices[i];
        const std::uint32_t i1 = indices[i + 1];
        const std::uint32_t i2 = indices[i + 2];
        if (i0 >= verts.size() || i1 >= verts.size() || i2 >= verts.size()) {
            continue;
        }

        const auto& v0 = verts[i0];
        const auto& v1 = verts[i1];
        const auto& v2 = verts[i2];

        const float x0 = (v0.x * 0.5f + 0.5f) * static_cast<float>(fb_.width);
        const float y0 = (0.5f - v0.y * 0.5f) * static_cast<float>(fb_.height);
        const float x1 = (v1.x * 0.5f + 0.5f) * static_cast<float>(fb_.width);
        const float y1 = (0.5f - v1.y * 0.5f) * static_cast<float>(fb_.height);
        const float x2 = (v2.x * 0.5f + 0.5f) * static_cast<float>(fb_.width);
        const float y2 = (0.5f - v2.y * 0.5f) * static_cast<float>(fb_.height);

        const float area = edge(x0, y0, x1, y1, x2, y2);
        if (std::fabs(area) < 1e-6f) {
            continue;
        }

        const int min_x = std::max(0, static_cast<int>(std::floor(std::min({x0, x1, x2}))));
        const int max_x = std::min(fb_.width - 1, static_cast<int>(std::ceil(std::max({x0, x1, x2}))));
        const int min_y = std::max(0, static_cast<int>(std::floor(std::min({y0, y1, y2}))));
        const int max_y = std::min(fb_.height - 1, static_cast<int>(std::ceil(std::max({y0, y1, y2}))));

        for (int py = min_y; py <= max_y; ++py) {
            for (int px = min_x; px <= max_x; ++px) {
                const float cx = static_cast<float>(px) + 0.5f;
                const float cy = static_cast<float>(py) + 0.5f;
                const float w0 = edge(x1, y1, x2, y2, cx, cy);
                const float w1 = edge(x2, y2, x0, y0, cx, cy);
                const float w2 = edge(x0, y0, x1, y1, cx, cy);

                const bool inside = (area > 0.0f) ? (w0 >= 0.0f && w1 >= 0.0f && w2 >= 0.0f)
                                                  : (w0 <= 0.0f && w1 <= 0.0f && w2 <= 0.0f);
                if (!inside) {
                    continue;
                }

                const float b0 = w0 / area;
                const float b1 = w1 / area;
                const float b2 = w2 / area;
                const float z = b0 * v0.z + b1 * v1.z + b2 * v2.z;

                const std::size_t idx = static_cast<std::size_t>(py) * static_cast<std::size_t>(fb_.width) +
                                        static_cast<std::size_t>(px);
                if (z < depth_[idx]) {
                    depth_[idx] = z;
                    fb_.argb[idx] = v0.rgba;
                }
            }
        }
    }
}

}  // namespace microemu::cxx
