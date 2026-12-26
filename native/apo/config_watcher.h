#pragma once
#include <windows.h>

#include <string>
#include <thread>

#include "../dsp/engine.h"

namespace wvin {

// Loads %ProgramData%\wvin\endpoints\<endpoint>.wvin into the engine and follows changes.
// Everything slow (files, filter design, freeing memory) happens on its own thread.
class ConfigWatcher {
public:
    ConfigWatcher(Engine& engine, std::wstring endpoint, double sampleRate, size_t channels);
    ~ConfigWatcher();

private:
    void Run();
    bool Load();
    void Report(bool active) const;

    Engine& engine_;
    const std::wstring endpoint_;
    const double sampleRate_;
    const size_t channels_;
    std::wstring directory_;
    uint32_t loadedCrc_ = 0;
    HANDLE stop_ = nullptr;
    std::thread thread_;
};

} // namespace wvin
