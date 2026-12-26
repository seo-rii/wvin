#include "fft.h"

#include <cmath>
#include <utility>

namespace wvin {

template <typename T>
Fft<T>::Fft(size_t size) : size_(size), twiddles_(size / 2), reversed_(size) {
    const double step = -2.0 * 3.14159265358979323846 / static_cast<double>(size);
    for (size_t i = 0; i < size / 2; ++i)
        twiddles_[i] = {static_cast<T>(std::cos(step * i)), static_cast<T>(std::sin(step * i))};
    for (size_t i = 1; i < size; ++i)
        reversed_[i] = (reversed_[i >> 1] >> 1) | ((i & 1) ? size >> 1 : 0);
}

template <typename T>
void Fft<T>::Transform(std::complex<T>* data, bool inverse) const {
    for (size_t i = 0; i < size_; ++i)
        if (i < reversed_[i])
            std::swap(data[i], data[reversed_[i]]);
    for (size_t half = 1; half < size_; half *= 2) {
        const size_t stride = size_ / (2 * half);
        for (size_t start = 0; start < size_; start += 2 * half) {
            for (size_t k = 0; k < half; ++k) {
                const T wr = twiddles_[k * stride].real();
                const T wi = inverse ? -twiddles_[k * stride].imag() : twiddles_[k * stride].imag();
                auto& a = data[start + k];
                auto& b = data[start + k + half];
                const std::complex<T> t{b.real() * wr - b.imag() * wi, b.real() * wi + b.imag() * wr};
                b = a - t;
                a += t;
            }
        }
    }
}

template <typename T>
void Fft<T>::Inverse(std::complex<T>* data) const {
    Transform(data, true);
    const T scale = T(1) / static_cast<T>(size_);
    for (size_t i = 0; i < size_; ++i)
        data[i] *= scale;
}

template class Fft<float>;
template class Fft<double>;

} // namespace wvin
