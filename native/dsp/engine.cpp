#include "engine.h"

#include <algorithm>
#include <cmath>
#include <cstring>
#include <limits>
#include <utility>

namespace wvin {
namespace {

constexpr float kNoCeiling = std::numeric_limits<float>::infinity();

float FromDb(float db) { return std::pow(10.0f, db / 20.0f); }

// Keeps ~85 ms of response at any rate, so bass resolution does not depend on it.
size_t TapsFor(double sampleRate) {
    size_t taps = 4096;
    while (taps < sampleRate * 0.0853 && taps < 32768)
        taps *= 2;
    return taps;
}

} // namespace

std::vector<float> DesignFilter(const Config& config, double sampleRate, size_t taps) {
    const size_t size = taps * 4;
    const Fft<double> fft(size);
    std::vector<std::complex<double>> x(size);

    // Log magnitude, interpolated on the log-frequency axis and held flat outside it.
    const double toLog = std::log(10.0) / 20.0;
    const double perBand = (kBandCount - 1) / std::log(1000.0);
    for (size_t i = 0; i <= size / 2; ++i) {
        const double hz = static_cast<double>(i) * sampleRate / static_cast<double>(size);
        const double at = std::clamp(std::log(std::max(hz, 1.0) / 20.0) * perBand, 0.0, kBandCount - 1.0);
        const size_t low = std::min(static_cast<size_t>(at), kBandCount - 2);
        const double mix = at - static_cast<double>(low);
        const double db = config.bandsDb[low] * (1 - mix) + config.bandsDb[low + 1] * mix;
        x[i] = db * toLog;
        x[(size - i) % size] = x[i];
    }

    // Folding the real cepstrum onto positive time yields the minimum-phase spectrum.
    fft.Inverse(x.data());
    for (size_t i = 1; i < size / 2; ++i) {
        x[i] *= 2.0;
        x[size - i] = 0;
    }
    fft.Forward(x.data());
    for (auto& value : x)
        value = std::exp(value);
    fft.Inverse(x.data());

    std::vector<float> response(taps);
    const size_t fade = taps / 4;
    for (size_t i = 0; i < taps; ++i) {
        double gain = 1;
        if (i >= taps - fade)
            gain = 0.5 + 0.5 * std::cos(3.14159265358979323846 * static_cast<double>(i - (taps - fade)) / fade);
        response[i] = static_cast<float>(x[i].real() * gain);
    }
    return response;
}

Engine::Engine(double sampleRate, size_t channels)
    : sampleRate_(sampleRate), channels_(channels), pairs_((channels + 1) / 2), taps_(TapsFor(sampleRate)),
      partitions_(taps_ / kBlock), delayFrames_(std::max<size_t>(1, std::lround(sampleRate * 0.0015))),
      fadeFrames_(std::max<size_t>(1, std::lround(sampleRate * 0.02))), fft_(kFftSize),
      window_(pairs_ * kFftSize), history_(pairs_ * partitions_ * kFftSize), sums_(pairs_ * kFftSize),
      nextSums_(pairs_ * kFftSize), scratchA_(kFftSize), scratchB_(kFftSize), delay_(delayFrames_ * channels),
      minQueueGain_(delayFrames_ + 1), minQueueTime_(delayFrames_ + 1), box_(delayFrames_, 1.0f),
      boxSum_(static_cast<double>(delayFrames_)) {
    current_ = Build(Config{});
    ceiling_ = current_->ceiling;
    release_ = current_->release;
}

Engine::~Engine() {
    delete pending_.exchange(nullptr);
    delete retired_.exchange(nullptr);
}

std::unique_ptr<Engine::Settings> Engine::Build(const Config& config) const {
    auto settings = std::make_unique<Settings>();
    const bool enabled = config.flags & kEnabled;
    const float preamp = enabled ? FromDb(config.preampDb) : 1.0f;
    settings->left = enabled ? preamp * FromDb(config.leftDb) : 1.0f;
    settings->right = enabled ? preamp * FromDb(config.rightDb) : 1.0f;
    settings->ceiling = enabled && (config.flags & kLimiter) ? FromDb(config.ceilingDb) : kNoCeiling;
    settings->release = static_cast<float>(1.0 - std::exp(-1000.0 / (config.releaseMs * sampleRate_)));

    std::vector<float> response(taps_);
    if (enabled)
        response = DesignFilter(config, sampleRate_, taps_);
    else
        response[0] = 1;
    settings->spectra.assign(partitions_ * kFftSize, {});
    for (size_t p = 0; p < partitions_; ++p) {
        Complex* spectrum = settings->spectra.data() + p * kFftSize;
        for (size_t i = 0; i < kBlock; ++i)
            spectrum[i] = response[p * kBlock + i];
        fft_.Forward(spectrum);
    }
    return settings;
}

void Engine::SetConfig(const Config& config) {
    Collect();
    delete pending_.exchange(Build(config).release(), std::memory_order_acq_rel);
}

void Engine::Collect() { delete retired_.exchange(nullptr, std::memory_order_acq_rel); }

void Engine::Process(const float* input, float* output, size_t frames) {
    while (frames > 0) {
        // Only pick up new settings when the old ones can be handed back.
        if (!next_ && !retired_.load(std::memory_order_acquire)) {
            next_.reset(pending_.exchange(nullptr, std::memory_order_acq_rel));
            if (next_) {
                fadePosition_ = 0;
                ceiling_ = next_->ceiling;
                release_ = next_->release;
                Accumulate(*next_, nextSums_);
            }
        }
        const size_t chunk = std::min(frames, kBlock - position_);
        ProcessChunk(input, output, chunk);
        if (input)
            input += chunk * channels_;
        output += chunk * channels_;
        frames -= chunk;
    }
}

// Sums input history * filter for every completed block. The current block is excluded.
void Engine::Accumulate(const Settings& settings, std::vector<Complex>& sums) const {
    std::fill(sums.begin(), sums.end(), Complex{});
    for (size_t pair = 0; pair < pairs_; ++pair) {
        float* sum = reinterpret_cast<float*>(sums.data() + pair * kFftSize);
        for (size_t p = 1; p < partitions_; ++p) {
            const size_t slot = (head_ + partitions_ - p) % partitions_;
            auto x = reinterpret_cast<const float*>(history_.data() + (pair * partitions_ + slot) * kFftSize);
            auto h = reinterpret_cast<const float*>(settings.spectra.data() + p * kFftSize);
            for (size_t i = 0; i < 2 * kFftSize; i += 2) {
                sum[i] += x[i] * h[i] - x[i + 1] * h[i + 1];
                sum[i + 1] += x[i] * h[i + 1] + x[i + 1] * h[i];
            }
        }
    }
}

void Engine::Convolve(const Settings& settings, const std::vector<Complex>& sums, size_t pair, Complex* out) {
    auto x = reinterpret_cast<const float*>(history_.data() + (pair * partitions_ + head_) * kFftSize);
    auto h = reinterpret_cast<const float*>(settings.spectra.data());
    auto sum = reinterpret_cast<const float*>(sums.data() + pair * kFftSize);
    auto y = reinterpret_cast<float*>(out);
    for (size_t i = 0; i < 2 * kFftSize; i += 2) {
        y[i] = sum[i] + x[i] * h[i] - x[i + 1] * h[i + 1];
        y[i + 1] = sum[i + 1] + x[i] * h[i + 1] + x[i + 1] * h[i];
    }
    fft_.Inverse(out);
}

// Overlap-save with a partially filled block: samples not received yet are zero and
// cannot affect earlier output, so any callback size works without added latency.
void Engine::ProcessChunk(const float* input, float* output, size_t frames) {
    for (size_t pair = 0; pair < pairs_; ++pair) {
        const size_t left = pair * 2, right = left + 1;
        Complex* window = window_.data() + pair * kFftSize;
        Complex* fresh = window + kBlock + position_;
        for (size_t i = 0; i < frames; ++i)
            fresh[i] = input ? Complex{input[i * channels_ + left],
                                       right < channels_ ? input[i * channels_ + right] : 0.0f}
                             : Complex{};
        Complex* spectrum = history_.data() + (pair * partitions_ + head_) * kFftSize;
        std::copy(window, window + kFftSize, spectrum);
        fft_.Forward(spectrum);

        Convolve(*current_, sums_, pair, scratchA_.data());
        if (next_)
            Convolve(*next_, nextSums_, pair, scratchB_.data());
        for (size_t i = 0; i < frames; ++i) {
            const Complex a = scratchA_[kBlock + position_ + i];
            float l = a.real() * current_->left, r = a.imag() * current_->right;
            if (next_) {
                const Complex b = scratchB_[kBlock + position_ + i];
                const float mix = std::min(1.0f, static_cast<float>(fadePosition_ + i + 1) / fadeFrames_);
                l += (b.real() * next_->left - l) * mix;
                r += (b.imag() * next_->right - r) * mix;
            }
            output[i * channels_ + left] = l;
            if (right < channels_)
                output[i * channels_ + right] = r;
        }
    }
    for (size_t i = 0; i < frames; ++i)
        Limit(output + i * channels_);

    if (next_ && (fadePosition_ += frames) >= fadeFrames_) {
        retired_.store(current_.release(), std::memory_order_release);
        current_ = std::move(next_);
        sums_.swap(nextSums_);
    }

    position_ += frames;
    if (position_ == kBlock) {
        position_ = 0;
        head_ = (head_ + 1) % partitions_;
        for (size_t pair = 0; pair < pairs_; ++pair) {
            Complex* window = window_.data() + pair * kFftSize;
            std::copy(window + kBlock, window + kFftSize, window);
            std::fill(window + kBlock, window + kFftSize, Complex{});
        }
        Accumulate(*current_, sums_);
        if (next_)
            Accumulate(*next_, nextSums_);
    }
}

// Sliding minimum of the required gain, then a moving average of the same length:
// the gain reaches its target exactly when the delayed peak comes out.
void Engine::Limit(float* frame) {
    float peak = 0;
    for (size_t c = 0; c < channels_; ++c)
        peak = std::max(peak, std::fabs(frame[c]));
    const float wanted = peak > ceiling_ ? ceiling_ / peak : 1.0f;

    const size_t capacity = minQueueGain_.size();
    while (queueSize_ && minQueueGain_[(queueHead_ + queueSize_ - 1) % capacity] >= wanted)
        --queueSize_;
    const size_t tail = (queueHead_ + queueSize_++) % capacity;
    minQueueGain_[tail] = wanted;
    minQueueTime_[tail] = time_;
    if (time_ - minQueueTime_[queueHead_] > delayFrames_) {
        queueHead_ = (queueHead_ + 1) % capacity;
        --queueSize_;
    }
    ++time_;

    const float held = minQueueGain_[queueHead_];
    envelope_ = held < envelope_ ? held : envelope_ + (held - envelope_) * release_;
    if (envelope_ > 0.99999f && held == 1.0f)
        envelope_ = 1;

    float* slot = delay_.data() + delayIndex_ * channels_;
    boxSum_ += static_cast<double>(envelope_) - box_[delayIndex_];
    box_[delayIndex_] = envelope_;
    const float gain = static_cast<float>(boxSum_ / static_cast<double>(delayFrames_));
    for (size_t c = 0; c < channels_; ++c)
        frame[c] = std::exchange(slot[c], frame[c]) * gain;
    delayIndex_ = (delayIndex_ + 1) % delayFrames_;
}

} // namespace wvin
