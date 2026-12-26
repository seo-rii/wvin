#include "config.h"

#include <algorithm>
#include <cmath>
#include <cstring>

namespace wvin {

double BandFrequency(size_t index) {
    return 20.0 * std::pow(1000.0, static_cast<double>(index) / (kBandCount - 1));
}

uint32_t Crc32(const void* data, size_t size) {
    auto bytes = static_cast<const uint8_t*>(data);
    uint32_t crc = ~0u;
    for (size_t i = 0; i < size; ++i) {
        crc ^= bytes[i];
        for (int bit = 0; bit < 8; ++bit)
            crc = (crc >> 1) ^ (0xEDB88320u & (0u - (crc & 1)));
    }
    return ~crc;
}

bool ParseConfig(const void* data, size_t size, Config& out) {
    if (size != sizeof(Config))
        return false;
    Config c;
    std::memcpy(&c, data, sizeof c);
    constexpr size_t body = offsetof(Config, flags);
    if (c.magic != kConfigMagic || c.version != kConfigVersion || c.size != sizeof(Config) ||
        c.crc != Crc32(static_cast<const uint8_t*>(data) + body, size - body))
        return false;

    bool finite = true;
    auto clamp = [&](float& value, float low, float high) {
        finite &= std::isfinite(value);
        value = std::clamp(value, low, high);
    };
    clamp(c.preampDb, -60, 12);
    clamp(c.leftDb, -60, 0);
    clamp(c.rightDb, -60, 0);
    clamp(c.ceilingDb, -30, 0);
    clamp(c.releaseMs, 5, 1000);
    for (float& band : c.bandsDb)
        clamp(band, -40, 24);
    if (!finite)
        return false;
    out = c;
    return true;
}

} // namespace wvin
