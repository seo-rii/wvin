// Loads the built DLL and drives it the way the Windows audio engine does.
#include <initguid.h>
#include <windows.h>
#include <mmdeviceapi.h>
#include <mmreg.h>
#include <ks.h>
#include <ksmedia.h>
#include <audioenginebaseapo.h>
#include <audiomediatype.h>

#include <cmath>
#include <cstdio>
#include <string>
#include <vector>

#include "../apo/ids.h"
#include "../dsp/config.h"

#define REQUIRE(condition)                                                  \
    do {                                                                    \
        if (!(condition)) {                                                 \
            std::printf("FAIL line %d: %s\n", __LINE__, #condition);        \
            return 1;                                                       \
        }                                                                   \
    } while (0)

struct MediaType final : IAudioMediaType {
    UNCOMPRESSEDAUDIOFORMAT format;
    MediaType(DWORD channels, float rate, GUID type = KSDATAFORMAT_SUBTYPE_IEEE_FLOAT)
        : format{type, channels, 4, 32, rate, 0} {}
    STDMETHODIMP QueryInterface(REFIID, void**) override { return E_NOINTERFACE; }
    STDMETHODIMP_(ULONG) AddRef() override { return 2; }
    STDMETHODIMP_(ULONG) Release() override { return 1; }
    STDMETHODIMP IsCompressedFormat(BOOL* value) override { *value = FALSE; return S_OK; }
    STDMETHODIMP IsEqual(IAudioMediaType*, DWORD*) override { return E_NOTIMPL; }
    STDMETHODIMP_(const WAVEFORMATEX*) GetAudioFormat() override { return nullptr; }
    STDMETHODIMP GetUncompressedAudioFormat(UNCOMPRESSEDAUDIOFORMAT* out) override { *out = format; return S_OK; }
};

struct Endpoint final : IPropertyStore {
    STDMETHODIMP QueryInterface(REFIID, void**) override { return E_NOINTERFACE; }
    STDMETHODIMP_(ULONG) AddRef() override { return 2; }
    STDMETHODIMP_(ULONG) Release() override { return 1; }
    STDMETHODIMP GetCount(DWORD*) override { return E_NOTIMPL; }
    STDMETHODIMP GetAt(DWORD, PROPERTYKEY*) override { return E_NOTIMPL; }
    STDMETHODIMP SetValue(REFPROPERTYKEY, REFPROPVARIANT) override { return E_NOTIMPL; }
    STDMETHODIMP Commit() override { return E_NOTIMPL; }
    STDMETHODIMP GetValue(REFPROPERTYKEY key, PROPVARIANT* value) override {
        if (key.pid != PKEY_AudioEndpoint_GUID.pid || key.fmtid != PKEY_AudioEndpoint_GUID.fmtid)
            return E_FAIL;
        const wchar_t id[] = L"{AAAA-TEST}";
        value->vt = VT_LPWSTR;
        value->pwszVal = static_cast<wchar_t*>(CoTaskMemAlloc(sizeof id));
        wcscpy_s(value->pwszVal, ARRAYSIZE(id), id);
        return S_OK;
    }
};

static std::wstring directory;

static void WriteConfig(float preampDb) {
    wvin::Config c;
    c.flags = wvin::kEnabled;
    c.preampDb = preampDb;
    c.size = sizeof c;
    c.crc = wvin::Crc32(reinterpret_cast<char*>(&c) + offsetof(wvin::Config, flags),
                        sizeof c - offsetof(wvin::Config, flags));
    const std::wstring path = directory + L"\\{aaaa-test}.wvin", temporary = path + L".tmp";
    HANDLE file = CreateFileW(temporary.c_str(), GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, 0, nullptr);
    DWORD written;
    WriteFile(file, &c, sizeof c, &written, nullptr);
    CloseHandle(file);
    // Replacing fails while the watcher has the old file open for a moment, so writers retry.
    for (int i = 0; i < 50 && !MoveFileExW(temporary.c_str(), path.c_str(), MOVEFILE_REPLACE_EXISTING); ++i)
        Sleep(10);
}

int wmain(int argc, wchar_t** argv) {
    REQUIRE(argc == 2);
    CoInitializeEx(nullptr, COINIT_MULTITHREADED);
    wchar_t temp[MAX_PATH];
    GetTempPathW(MAX_PATH, temp);
    const std::wstring root = std::wstring(temp) + L"wvin-apo-test";
    CreateDirectoryW(root.c_str(), nullptr);
    CreateDirectoryW((root + L"\\wvin").c_str(), nullptr);
    directory = root + L"\\wvin\\endpoints";
    CreateDirectoryW(directory.c_str(), nullptr);
    SetEnvironmentVariableW(L"ProgramData", root.c_str());
    WriteConfig(-6.0206f);

    HMODULE dll = LoadLibraryW(argv[1]);
    REQUIRE(dll);
    auto get = reinterpret_cast<HRESULT(STDAPICALLTYPE*)(REFCLSID, REFIID, void**)>(
        reinterpret_cast<void*>(GetProcAddress(dll, "DllGetClassObject")));
    auto unload = reinterpret_cast<HRESULT(STDAPICALLTYPE*)()>(
        reinterpret_cast<void*>(GetProcAddress(dll, "DllCanUnloadNow")));
    REQUIRE(get && unload);
    IClassFactory* classes = nullptr;
    REQUIRE(SUCCEEDED(get(CLSID_WvinApo, __uuidof(IClassFactory), reinterpret_cast<void**>(&classes))));

    IAudioProcessingObject* apo = nullptr;
    IAudioProcessingObjectRT* rt = nullptr;
    IAudioProcessingObjectConfiguration* configuration = nullptr;
    IAudioSystemEffects2* effects = nullptr;
    REQUIRE(SUCCEEDED(classes->CreateInstance(nullptr, __uuidof(IAudioProcessingObject), reinterpret_cast<void**>(&apo))));
    REQUIRE(SUCCEEDED(apo->QueryInterface(&rt)));
    REQUIRE(SUCCEEDED(apo->QueryInterface(&configuration)));
    REQUIRE(SUCCEEDED(apo->QueryInterface(&effects)));
    REQUIRE(unload() == S_FALSE);

    MediaType stereo(2, 48000), mono(1, 48000), pcm(2, 48000, KSDATAFORMAT_SUBTYPE_PCM);
    IAudioMediaType* supported = nullptr;
    REQUIRE(apo->IsInputFormatSupported(nullptr, &stereo, &supported) == S_OK && supported == &stereo);
    REQUIRE(apo->IsInputFormatSupported(&stereo, &mono, &supported) == S_FALSE && supported == &stereo);
    REQUIRE(apo->IsInputFormatSupported(nullptr, &pcm, &supported) == APOERR_FORMAT_NOT_SUPPORTED);

    Endpoint endpoint;
    APOInitSystemEffects2 init{};
    init.APOInit = {sizeof init, CLSID_WvinApo};
    init.pAPOEndpointProperties = &endpoint;
    REQUIRE(apo->Initialize(sizeof init, reinterpret_cast<BYTE*>(&init)) == S_OK);
    REQUIRE(apo->Initialize(sizeof init, reinterpret_cast<BYTE*>(&init)) == APOERR_ALREADY_INITIALIZED);

    APO_CONNECTION_DESCRIPTOR descriptor{APO_CONNECTION_BUFFER_TYPE_EXTERNAL, 0, 480, &stereo,
                                         APO_CONNECTION_DESCRIPTOR_SIGNATURE};
    APO_CONNECTION_DESCRIPTOR* descriptors[] = {&descriptor};
    REQUIRE(configuration->LockForProcess(1, descriptors, 1, descriptors) == S_OK);
    HNSTIME latency = 0;
    REQUIRE(apo->GetLatency(&latency) == S_OK && latency == 15000);

    std::vector<float> buffer(960);
    APO_CONNECTION_PROPERTY connection{reinterpret_cast<UINT_PTR>(buffer.data()), 480, BUFFER_VALID,
                                       APO_CONNECTION_PROPERTY_SIGNATURE};
    APO_CONNECTION_PROPERTY* connections[] = {&connection};
    auto run = [&](int blocks) {
        for (int i = 0; i < blocks; ++i) {
            std::fill(buffer.begin(), buffer.end(), 0.5f);
            connection.u32BufferFlags = BUFFER_VALID;
            rt->APOProcess(1, connections, 1, connections);
        }
        return buffer.back();
    };
    REQUIRE(std::fabs(run(100) - 0.25f) < 1e-3f);

    WriteConfig(-12.0412f); // live change, as the app does it
    float level = 0;
    for (int i = 0; i < 60 && std::fabs(level - 0.125f) > 1e-3f; ++i) {
        Sleep(50);
        level = run(5);
    }
    REQUIRE(std::fabs(level - 0.125f) < 1e-3f);

    int silentAfter = 0;
    for (connection.u32BufferFlags = BUFFER_VALID; connection.u32BufferFlags != BUFFER_SILENT; ++silentAfter) {
        REQUIRE(silentAfter < 100);
        connection.u32BufferFlags = BUFFER_SILENT;
        rt->APOProcess(1, connections, 1, connections);
    }
    REQUIRE(silentAfter > 8);

    REQUIRE(GetFileAttributesW((directory + L"\\{aaaa-test}.status").c_str()) != INVALID_FILE_ATTRIBUTES);
    REQUIRE(configuration->UnlockForProcess() == S_OK);
    REQUIRE(configuration->LockForProcess(1, descriptors, 1, descriptors) == S_OK); // format change
    REQUIRE(configuration->UnlockForProcess() == S_OK);
    effects->Release();
    configuration->Release();
    rt->Release();
    REQUIRE(apo->Release() == 0);
    REQUIRE(unload() == S_OK);
    std::puts("APO host test passed");
    return 0;
}
