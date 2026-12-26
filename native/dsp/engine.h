#pragma once
#include <atomic>
#include <complex>
#include <cstddef>
#include <memory>
#include <vector>

#include "config.h"
#include "fft.h"

namespace wvin {

// Minimum-phase impulse response whose magnitude follows the config's bands.
std::vector<float> DesignFilter(const Config& config, double sampleRate, size_t taps);

// Preamp -> EQ (convolution) -> balance -> look-ahead limiter.
//
// Threading: SetConfig/Collect run on one control thread, Process on the audio thread.
// Process never allocates, locks or frees. Settings are exchanged through two atomic
// slots, and every change is faded in over ~20 ms.
class Engine {
public:
    Engine(double sampleRate, size_t channels);
    ~Engine();
    Engine(const Engine&) = delete;
    Engine& operator=(const Engine&) = delete;

    void SetConfig(const Config& config);
    // Frees settings the audio thread has finished with.
    void Collect();

    // Interleaved float audio. input may equal output, and may be null for silence.
    void Process(const float* input, float* output, size_t frames);

    size_t LatencyFrames() const { return delayFrames_; }
    size_t TailFrames() const { return taps_ + delayFrames_; }

private:
    using Complex = std::complex<float>;
    struct Settings {
        std::vector<Complex> spectra; // partitions * fft size
        float left, right;            // linear, preamp included
        float ceiling;                // linear; infinity when the limiter is off
        float release;                // per-sample coefficient
    };

    std::unique_ptr<Settings> Build(const Config& config) const;
    void ProcessChunk(const float* input, float* output, size_t frames);
    void Accumulate(const Settings& settings, std::vector<Complex>& sums) const;
    void Convolve(const Settings& settings, const std::vector<Complex>& sums, size_t pair, Complex* out);
    void Limit(float* frame);

    static constexpr size_t kBlock = 512;
    static constexpr size_t kFftSize = 2 * kBlock;

    const double sampleRate_;
    const size_t channels_;
    const size_t pairs_; // two real channels travel through one complex FFT
    const size_t taps_;
    const size_t partitions_;
    const size_t delayFrames_;
    const size_t fadeFrames_;
    const Fft<float> fft_;

    std::atomic<Settings*> pending_{nullptr};
    std::atomic<Settings*> retired_{nullptr};

    // Audio thread state.
    std::unique_ptr<Settings> current_;
    std::unique_ptr<Settings> next_;
    size_t fadePosition_ = 0;
    size_t position_ = 0; // filled part of the current block
    size_t head_ = 0;     // partition index of the current block
    std::vector<Complex> window_;  // pairs * fft size: previous block, current block
    std::vector<Complex> history_; // pairs * partitions * fft size
    std::vector<Complex> sums_, nextSums_; // contribution of completed blocks
    std::vector<Complex> scratchA_, scratchB_;

    std::vector<float> delay_; // interleaved ring
    size_t delayIndex_ = 0;
    std::vector<float> minQueueGain_;
    std::vector<size_t> minQueueTime_;
    size_t queueHead_ = 0, queueSize_ = 0, time_ = 0;
    std::vector<float> box_;
    double boxSum_ = 0;
    float envelope_ = 1;
    float ceiling_, release_;
};

} // namespace wvin
