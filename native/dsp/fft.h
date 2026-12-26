#pragma once
#include <complex>
#include <cstddef>
#include <vector>

namespace wvin {

// In-place radix-2 complex FFT. Construction allocates; transforms do not.
template <typename T>
class Fft {
public:
    explicit Fft(size_t size);
    size_t size() const { return size_; }
    void Forward(std::complex<T>* data) const { Transform(data, false); }
    void Inverse(std::complex<T>* data) const; // scaled by 1/size

private:
    void Transform(std::complex<T>* data, bool inverse) const;
    size_t size_;
    std::vector<std::complex<T>> twiddles_;
    std::vector<size_t> reversed_;
};

} // namespace wvin
