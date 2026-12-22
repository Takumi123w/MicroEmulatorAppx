#include "media/vorbis/ring_buffer.hpp"

#include <algorithm>
#include <stdexcept>

namespace microemu::media::vorbis {

RingBuffer::RingBuffer(int size) : buffer_(static_cast<std::size_t>(size), 0.0f), start_(0), end_(0), buf_len_(size) {}

void RingBuffer::ensure_size(int size) {
    // end == start means "no data", and end is always one past the data, so reserve one slot per channel.
    size += channels;
    if (buf_len_ < size) {
        std::vector<float> temp(static_cast<std::size_t>(size), 0.0f);
        // Copy from start to the old end of the storage.
        std::copy(buffer_.begin() + start_, buffer_.begin() + buf_len_, temp.begin());
        if (end_ < start_) {
            std::copy(buffer_.begin(), buffer_.begin() + end_, temp.begin() + (buf_len_ - start_));
        }
        const int end = length();
        start_ = 0;
        end_ = end;
        buffer_.swap(temp);
        buf_len_ = size;
    }
}

void RingBuffer::copy_to(std::vector<float>& buffer, int index, int count) {
    if (index < 0 || static_cast<std::size_t>(index) + static_cast<std::size_t>(count) > buffer.size()) {
        throw std::out_of_range("index");
    }
    const int start = start_;
    remove_items(count);

    // remove_items has moved start_, but the data still begins at the old start.
    const int len = (end_ - start + buf_len_) % buf_len_;
    if (count > len) throw std::out_of_range("count");

    const int cnt = std::min(count, buf_len_ - start);
    std::copy(buffer_.begin() + start, buffer_.begin() + start + cnt, buffer.begin() + index);
    if (cnt < count) {
        std::copy(buffer_.begin(), buffer_.begin() + (count - cnt), buffer.begin() + index + cnt);
    }
}

void RingBuffer::remove_items(int count) {
    const int cnt = (count + start_) % buf_len_;
    if (end_ > start_) {
        if (cnt > end_ || cnt < start_) throw std::out_of_range("remove_items");
    } else {
        // wrap-around
        if (cnt < start_ && cnt > end_) throw std::out_of_range("remove_items");
    }
    start_ = cnt;
}

void RingBuffer::clear() {
    start_ = end_ = 0;
}

int RingBuffer::length() const {
    int temp = end_ - start_;
    if (temp < 0) temp += buf_len_;
    return temp;
}

void RingBuffer::write(int channel, int index, int start, int switch_point, int end, const float* pcm, const float* window) {
    // Index of the first sample to merge.
    int idx = (index + start) * channels + channel + start_;
    while (idx >= buf_len_) idx -= buf_len_;

    // The first packet's pointers need fixing up.
    if (idx < 0) {
        start -= index;
        idx = channel;
    }

    // Overlap-add up to the switch point.
    for (; idx < buf_len_ && start < switch_point; idx += channels, ++start) {
        buffer_[idx] += pcm[start] * window[start];
    }
    if (idx >= buf_len_) {
        idx -= buf_len_;
        for (; start < switch_point; idx += channels, ++start) {
            buffer_[idx] += pcm[start] * window[start];
        }
    }

    // Write the rest.
    for (; idx < buf_len_ && start < end; idx += channels, ++start) {
        buffer_[idx] = pcm[start] * window[start];
    }
    if (idx >= buf_len_) {
        idx -= buf_len_;
        for (; start < end; idx += channels, ++start) {
            buffer_[idx] = pcm[start] * window[start];
        }
    }

    end_ = idx;
}

}  // namespace microemu::media::vorbis
