#pragma once
#include <array>
#include <cstddef>
#include <cstdint>

// Binary contract between the app and the audio engine module.
// Mirrored by src/Wvin.Core/ConfigBlob.cs. Bump kConfigVersion on any layout change.
namespace wvin {

inline constexpr uint32_t kConfigMagic = 0x4E495657; // "WVIN"
inline constexpr uint32_t kConfigVersion = 1;
inline constexpr size_t kBandCount = 127;

enum ConfigFlags : uint32_t {
    kEnabled = 1u << 0,
    kLimiter = 1u << 1,
};

struct Config {
    uint32_t magic = kConfigMagic;
    uint32_t version = kConfigVersion;
    uint32_t size = 0;
    uint32_t crc = 0; // CRC-32 of every byte after this field
    uint32_t flags = 0;
    float preampDb = 0;
    float leftDb = 0;
    float rightDb = 0;
    float ceilingDb = -1;
    float releaseMs = 80;
    std::array<float, kBandCount> bandsDb{};
};
static_assert(sizeof(Config) == 40 + 4 * kBandCount);

// Bands are spaced evenly on a log axis from 20 Hz to 20 kHz.
double BandFrequency(size_t index);

uint32_t Crc32(const void* data, size_t size);

// Accepts only a complete, intact blob, then clamps every value to a safe range.
// The file is user-writable, so nothing in it is trusted.
bool ParseConfig(const void* data, size_t size, Config& out);

} // namespace wvin
