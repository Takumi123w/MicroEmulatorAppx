// Port of the FrameLock used by the Display and GameCanvas: one mutex guards the output frame so a
// flush from the game thread cannot be copied half-written by the render thread.
#pragma once

#include <mutex>

namespace microemu::lcdui {

inline std::mutex& frame_mutex() {
    static std::mutex m;
    return m;
}

}  // namespace microemu::lcdui
