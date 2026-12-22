// Raw DEFLATE (RFC 1951) decoder used by the JAR reader. Port of what System.IO.Compression
// provides on the C# side. Throws std::runtime_error on malformed or truncated input.
#pragma once

#include <cstddef>
#include <cstdint>
#include <vector>

namespace microemu::jar {

std::vector<std::uint8_t> inflate_raw(const std::uint8_t* data, std::size_t size, std::size_t expected_size);

}  // namespace microemu::jar
