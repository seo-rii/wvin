#define _CRT_SECURE_NO_WARNINGS
#include <cmath>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <chrono>
#include <limits>
#include <random>
#include <vector>

#include "../dsp/engine.h"

using namespace wvin;

static int failures = 0;
#define CHECK(condition, ...)                                              \
    do {                                                                   \
        if (!(condition)) {                                                \
            ++failures;                                                    \
            std::printf("FAIL %s:%d %s ", __FILE__, __LINE__, #condition); \
            std::printf(__VA_ARGS__);                                      \
            std::puts("");                                                 \
        }                                                                  \
    } while (0)

static Config Seal(Config c) {
    c.size = sizeof c;
    c.crc = Crc32(reinterpret_cast<char*>(&c) + offsetof(Config, flags), sizeof c - offsetof(Config, flags));
    return c;
}

static Config Bumpy() {
    Config c;
    c.flags = kEnabled;
    for (size_t i = 0; i < kBandCount; ++i)
        c.bandsDb[i] = static_cast<float>(6 * std::sin(i * 0.15) - 2);
    return c;
}

static std::vector<float> Noise(size_t count, float level) {
    std::mt19937 random(7);
    std::uniform_real_distribution<float> range(-level, level);
    std::vector<float> data(count);
    for (float& v : data)
        v = range(random);
    return data;
}

// Runs long enough for the initial fade and the filter's history to settle.
static void Settle(Engine& engine, size_t channels) {
    std::vector<float> out(480 * channels);
    for (int i = 0; i < 200; ++i)
        engine.Process(nullptr, out.data(), 480);
    engine.Collect();
}

static void ConfigParsing() {
    Config parsed, good = Seal(Bumpy());
    CHECK(ParseConfig(&good, sizeof good, parsed), "valid blob");
    CHECK(!ParseConfig(&good, sizeof good - 1, parsed), "truncated");
    Config bad = good;
    bad.bandsDb[3] += 1;
    CHECK(!ParseConfig(&bad, sizeof bad, parsed), "crc mismatch");
    bad = good;
    bad.bandsDb[3] = std::numeric_limits<float>::quiet_NaN();
    bad = Seal(bad);
    CHECK(!ParseConfig(&bad, sizeof bad, parsed), "nan");
    bad = good;
    bad.preampDb = 500;
    bad = Seal(bad);
    CHECK(ParseConfig(&bad, sizeof bad, parsed) && parsed.preampDb == 12, "clamped");
    CHECK(Crc32("123456789", 9) == 0xCBF43926, "crc vector");
}

static void MagnitudeResponse() {
    for (double rate : {44100.0, 48000.0, 96000.0, 192000.0}) {
        const Config c = Bumpy();
        size_t taps = 4096;
        while (taps < rate * 0.0853) taps *= 2;
        const auto h = DesignFilter(c, rate, taps);
        double worst = 0, worstHz = 0;
        for (size_t band = 8; band < kBandCount; ++band) { // 31 Hz and up
            const double hz = BandFrequency(band);
            std::complex<double> sum = 0;
            for (size_t i = 0; i < h.size(); ++i)
                sum += static_cast<double>(h[i]) * std::polar(1.0, -2 * 3.14159265358979 * hz * i / rate);
            const double error = std::fabs(20 * std::log10(std::abs(sum)) - c.bandsDb[band]);
            if (error > worst) worst = error, worstHz = hz;
        }
        std::printf("response %6.0f Hz: worst error %.3f dB at %.0f Hz\n", rate, worst, worstHz);
        CHECK(worst < 0.5, "rate %.0f error %.3f", rate, worst);
    }
}

// Every callback size must give the same result as direct convolution.
static void ConvolutionMatchesDirect() {
    const size_t channels = 3, frames = 6000;
    const Config c = Bumpy();
    const auto h = DesignFilter(c, 48000, 4096);
    const auto in = Noise(frames * channels, 0.25f);
    for (size_t callback : {1, 64, 441, 480, 512, 1056, 6000}) {
        Engine engine(48000, channels);
        engine.SetConfig(c);
        Settle(engine, channels);
        std::vector<float> out = in; // in place
        for (size_t at = 0; at < frames; at += callback)
            engine.Process(&out[at * channels], &out[at * channels], std::min(callback, frames - at));
        double worst = 0;
        for (size_t n = engine.LatencyFrames(); n < frames; n += 7)
            for (size_t ch = 0; ch < channels; ++ch) {
                double want = 0;
                const size_t t = n - engine.LatencyFrames();
                for (size_t k = 0; k <= std::min<size_t>(t, 4095); ++k)
                    want += static_cast<double>(h[k]) * in[(t - k) * channels + ch];
                worst = std::max(worst, std::fabs(want - out[n * channels + ch]));
            }
        CHECK(worst < 1e-5, "callback %zu error %g", callback, worst);
    }
}

static void DisabledIsTransparent() {
    Engine engine(48000, 2);
    auto in = Noise(9600 * 2, 1.0f), out = in;
    engine.Process(in.data(), out.data(), 9600);
    double worst = 0;
    for (size_t n = engine.LatencyFrames(); n < 9600; ++n)
        worst = std::max<double>(worst, std::fabs(out[n * 2] - in[(n - engine.LatencyFrames()) * 2]));
    CHECK(worst < 1e-5, "error %g", worst);
}

static void LimiterHoldsCeiling() {
    Config c;
    c.flags = kEnabled | kLimiter;
    c.preampDb = 12;
    c.ceilingDb = -1;
    Engine engine(48000, 2);
    engine.SetConfig(c);
    Settle(engine, 2);
    auto data = Noise(48000 * 2, 1.0f);
    engine.Process(data.data(), data.data(), 48000);
    float peak = 0;
    for (float v : data) peak = std::max(peak, std::fabs(v));
    const float ceiling = std::pow(10.0f, -1 / 20.0f);
    CHECK(peak <= ceiling * 1.0001f, "peak %f", peak);
    CHECK(peak > ceiling * 0.9f, "peak %f is too low", peak);
}

static void BalanceAndPreamp() {
    Config c;
    c.flags = kEnabled;
    c.preampDb = -6;
    c.rightDb = -6;
    Engine engine(48000, 2);
    engine.SetConfig(c);
    Settle(engine, 2);
    std::vector<float> data(9600 * 2, 0.5f);
    engine.Process(data.data(), data.data(), 9600);
    CHECK(std::fabs(data[19198] - 0.25059f) < 1e-3, "left %f", data[19198]);
    CHECK(std::fabs(data[19199] - 0.12559f) < 1e-3, "right %f", data[19199]);
}

// A setting change on a steady tone must not step.
static void ChangesDoNotClick() {
    Engine engine(48000, 2);
    std::vector<float> data(480 * 2);
    float last = 0, step = 0;
    size_t n = 0;
    Config c;
    c.flags = kEnabled;
    for (int block = 0; block < 400; ++block) {
        if (block % 10 == 0) {
            c.preampDb = block % 20 ? 0.0f : -20.0f;
            engine.SetConfig(c);
        }
        for (size_t i = 0; i < 480; ++i, ++n)
            data[i * 2] = data[i * 2 + 1] = 0.5f * static_cast<float>(std::sin(2 * 3.14159265358979 * 100 * n / 48000));
        engine.Process(data.data(), data.data(), 480);
        for (size_t i = 0; i < 480; ++i) {
            step = std::max(step, std::fabs(data[i * 2] - last));
            last = data[i * 2];
        }
    }
    CHECK(step < 0.0085f, "largest step %f (tone alone is 0.0065)", step);
}

static void Speed() {
    for (double rate : {48000.0, 192000.0}) {
        Engine engine(rate, 2);
        Config c = Bumpy();
        c.flags |= kLimiter;
        engine.SetConfig(c);
        const size_t frames = static_cast<size_t>(rate / 100);
        auto data = Noise(frames * 2, 0.5f);
        std::vector<float> out(frames * 2);
        auto start = std::chrono::steady_clock::now();
        for (int i = 0; i < 1000; ++i)
            engine.Process(data.data(), out.data(), frames);
        const double ms = std::chrono::duration<double, std::milli>(std::chrono::steady_clock::now() - start).count();
        std::printf("speed %6.0f Hz: %.2f%% of one core\n", rate, ms / 100);
    }
}

// The blob committed by the C# tests: both sides must agree on every field.
static void ReadsAppConfig(const char* path) {
    std::FILE* file = std::fopen(path, "rb");
    CHECK(file, "cannot open %s", path);
    if (!file) return;
    char data[sizeof(Config) + 1];
    const size_t size = std::fread(data, 1, sizeof data, file);
    std::fclose(file);
    Config c;
    CHECK(ParseConfig(data, size, c), "rejected");
    CHECK(c.flags == (kEnabled | kLimiter) && c.preampDb == -3 && c.leftDb == -1 && c.rightDb == -2 &&
              c.ceilingDb == -0.5f && c.releaseMs == 80, "fields");
    for (size_t i = 0; i < kBandCount; ++i)
        CHECK(c.bandsDb[i] == static_cast<float>(i) * 0.125f - 8, "band %zu", i);
}

int main(int argc, char** argv) {
    if (argc > 1) ReadsAppConfig(argv[1]);
    ConfigParsing();
    MagnitudeResponse();
    ConvolutionMatchesDirect();
    DisabledIsTransparent();
    LimiterHoldsCeiling();
    BalanceAndPreamp();
    ChangesDoNotClick();
    Speed();
    std::puts(failures ? "FAILED" : "all DSP tests passed");
    return failures ? 1 : 0;
}
