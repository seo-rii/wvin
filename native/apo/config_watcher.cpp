#include "config_watcher.h"

#include <cstdio>

namespace wvin {
namespace {

std::wstring ConfigDirectory() {
    wchar_t root[MAX_PATH];
    const DWORD length = GetEnvironmentVariableW(L"ProgramData", root, MAX_PATH);
    return (length && length < MAX_PATH ? std::wstring(root, length) : L"C:\\ProgramData") + L"\\wvin\\endpoints";
}

} // namespace

ConfigWatcher::ConfigWatcher(Engine& engine, std::wstring endpoint, double sampleRate, size_t channels)
    : engine_(engine), endpoint_(std::move(endpoint)), sampleRate_(sampleRate), channels_(channels),
      directory_(ConfigDirectory()) {
    Load(); // the first buffer should already be corrected
    stop_ = CreateEventW(nullptr, TRUE, FALSE, nullptr);
    if (stop_)
        thread_ = std::thread([this] { Run(); });
}

ConfigWatcher::~ConfigWatcher() {
    if (thread_.joinable()) {
        SetEvent(stop_);
        thread_.join();
    }
    if (stop_)
        CloseHandle(stop_);
}

void ConfigWatcher::Run() {
    Report(true);
    HANDLE change = INVALID_HANDLE_VALUE;
    for (;;) {
        // The folder may appear later, or be recreated by a reinstall.
        if (change == INVALID_HANDLE_VALUE)
            change = FindFirstChangeNotificationW(directory_.c_str(), FALSE,
                                                  FILE_NOTIFY_CHANGE_FILE_NAME | FILE_NOTIFY_CHANGE_LAST_WRITE);
        const bool watching = change != INVALID_HANDLE_VALUE;
        const HANDLE handles[] = {stop_, change};
        const DWORD result = WaitForMultipleObjects(watching ? 2 : 1, handles, FALSE, 2000);
        if (result == WAIT_OBJECT_0)
            break;
        if (result == WAIT_OBJECT_0 + 1 && !FindNextChangeNotification(change)) {
            FindCloseChangeNotification(change);
            change = INVALID_HANDLE_VALUE;
        }
        engine_.Collect();
        // Also polls every 2 s, so a missed notification only delays a change.
        if (Load())
            Report(true);
    }
    if (change != INVALID_HANDLE_VALUE)
        FindCloseChangeNotification(change);
    Report(false);
}

bool ConfigWatcher::Load() {
    const std::wstring path = directory_ + L"\\" + endpoint_ + L".wvin";
    HANDLE file = CreateFileW(path.c_str(), GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE,
                              nullptr, OPEN_EXISTING, 0, nullptr);
    if (file == INVALID_HANDLE_VALUE)
        return false;
    char data[sizeof(Config) + 1];
    DWORD read = 0;
    const BOOL ok = ReadFile(file, data, sizeof data, &read, nullptr);
    CloseHandle(file);

    Config config;
    if (!ok || !ParseConfig(data, read, config) || config.crc == loadedCrc_)
        return false;
    engine_.SetConfig(config);
    loadedCrc_ = config.crc;
    return true;
}

// Lets the app show whether Windows really loaded us. Failure is harmless.
void ConfigWatcher::Report(bool active) const {
    char text[256];
    const int length = std::snprintf(text, sizeof text,
                                     "{\"active\":%s,\"pid\":%lu,\"sampleRate\":%.0f,\"channels\":%zu,\"crc\":%u}\n",
                                     active ? "true" : "false", GetCurrentProcessId(), sampleRate_, channels_,
                                     loadedCrc_);
    const std::wstring path = directory_ + L"\\" + endpoint_ + L".status";
    HANDLE file = CreateFileW(path.c_str(), GENERIC_WRITE, FILE_SHARE_READ, nullptr, CREATE_ALWAYS, 0, nullptr);
    if (file == INVALID_HANDLE_VALUE)
        return;
    DWORD written;
    WriteFile(file, text, static_cast<DWORD>(length), &written, nullptr);
    CloseHandle(file);
}

} // namespace wvin
