// Interleaved float ring buffer used for overlap-add output. Port of uwp-template/Media/Vorbis/RingBuffer.cs.
#pragma once

#include <cstddef>
#include <vector>

namespace microemu::media::vorbis {

class RingBuffer {
public:
    explicit RingBuffer(int size);

    // Grows the buffer so it can hold `size` samples per channel (plus one slot per channel).
    void ensure_size(int size);

    // Copies `count` samples out into buffer[index...] and removes them. Throws std::out_of_range.
    void copy_to(std::vector<float>& buffer, int index, int count);
    // Drops `count` samples from the front. Throws std::out_of_range when that is more than is buffered.
    void remove_items(int count);
    void clear();

    int length() const;

    // Overlap-adds the windowed PCM for one channel and sets the end position.
    void write(int channel, int index, int start, int switch_point, int end, const float* pcm, const float* window);

    int channels = 0;

private:
    std::vector<float> buffer_;
    int start_ = 0;
    int end_ = 0;
    int buf_len_ = 0;
};

}  // namespace microemu::media::vorbis
