// COM shell around wvin::Engine: one in-place, float32, single-stream audio effect.
#include <initguid.h>
#include <windows.h>

#include <mmdeviceapi.h>
#include <mmreg.h>
#include <ks.h>
#include <ksmedia.h>
#include <audioenginebaseapo.h>
#include <audiomediatype.h>

#include <atomic>
#include <memory>
#include <new>

#include "../dsp/engine.h"
#include "config_watcher.h"
#include "ids.h"

namespace {

std::atomic<long> liveObjects{0};

template <typename F>
HRESULT Guard(F&& body) noexcept {
    try {
        return body();
    } catch (const std::bad_alloc&) {
        return E_OUTOFMEMORY;
    } catch (...) {
        return E_FAIL;
    }
}

bool IsSupported(IAudioMediaType* type, UNCOMPRESSEDAUDIOFORMAT& format) {
    return type && SUCCEEDED(type->GetUncompressedAudioFormat(&format)) &&
           format.guidFormatType == KSDATAFORMAT_SUBTYPE_IEEE_FLOAT && format.dwBytesPerSampleContainer == 4 &&
           format.dwSamplesPerFrame >= 1 && format.dwSamplesPerFrame <= 8 && format.fFramesPerSecond >= 8000 &&
           format.fFramesPerSecond <= 384000;
}

class WvinApo final : public IAudioProcessingObject,
                      public IAudioProcessingObjectRT,
                      public IAudioProcessingObjectConfiguration,
                      public IAudioSystemEffects2 {
public:
    explicit WvinApo(IUnknown* outer) : inner_(*this), outer_(outer ? outer : &inner_) { ++liveObjects; }
    ~WvinApo() { --liveObjects; }
    IUnknown* Inner() { return &inner_; }

    // The audio engine may aggregate us, so identity goes through the outer object.
    STDMETHODIMP QueryInterface(REFIID iid, void** out) override { return outer_->QueryInterface(iid, out); }
    STDMETHODIMP_(ULONG) AddRef() override { return outer_->AddRef(); }
    STDMETHODIMP_(ULONG) Release() override { return outer_->Release(); }

    // IAudioProcessingObject
    STDMETHODIMP Reset() override { return S_OK; }

    STDMETHODIMP GetLatency(HNSTIME* time) override {
        if (!time)
            return E_POINTER;
        *time = engine_ ? static_cast<HNSTIME>(engine_->LatencyFrames() * 10000000.0 / sampleRate_) : 0;
        return S_OK;
    }

    STDMETHODIMP GetRegistrationProperties(APO_REG_PROPERTIES** out) override {
        if (!out)
            return E_POINTER;
        auto properties = static_cast<APO_REG_PROPERTIES*>(CoTaskMemAlloc(sizeof(APO_REG_PROPERTIES)));
        *out = properties;
        if (!properties)
            return E_OUTOFMEMORY;
        *properties = {};
        properties->clsid = CLSID_WvinApo;
        properties->Flags = static_cast<APO_FLAG>(APO_FLAG_INPLACE | APO_FLAG_DEFAULT);
        wcscpy_s(properties->szFriendlyName, L"wvin equalizer");
        wcscpy_s(properties->szCopyrightInfo, L"wvin");
        properties->u32MajorVersion = 1;
        properties->u32MinInputConnections = properties->u32MaxInputConnections = 1;
        properties->u32MinOutputConnections = properties->u32MaxOutputConnections = 1;
        properties->u32MaxInstances = 0xffffffff;
        properties->u32NumAPOInterfaces = 1;
        properties->iidAPOInterfaceList[0] = __uuidof(IAudioProcessingObject);
        return S_OK;
    }

    STDMETHODIMP Initialize(UINT32 size, BYTE* data) override {
        if (initialized_)
            return APOERR_ALREADY_INITIALIZED;
        if (!data || size < sizeof(APOInitSystemEffects))
            return E_INVALIDARG;
        auto init = reinterpret_cast<const APOInitSystemEffects*>(data);
        if (init->APOInit.clsid != CLSID_WvinApo)
            return APOERR_INVALID_APO_CLSID;
        return Guard([&] {
            if (init->pAPOEndpointProperties) {
                PROPVARIANT value;
                PropVariantInit(&value);
                if (SUCCEEDED(init->pAPOEndpointProperties->GetValue(PKEY_AudioEndpoint_GUID, &value)) &&
                    value.vt == VT_LPWSTR)
                    endpoint_ = value.pwszVal;
                PropVariantClear(&value);
            }
            for (wchar_t& c : endpoint_) {
                c = static_cast<wchar_t>(towlower(c));
                if (c == L'\\' || c == L'/' || c == L':')
                    return E_INVALIDARG; // it becomes a file name
            }
            initialized_ = true;
            return S_OK;
        });
    }

    STDMETHODIMP IsInputFormatSupported(IAudioMediaType* opposite, IAudioMediaType* requested,
                                        IAudioMediaType** supported) override {
        return CheckFormat(opposite, requested, supported);
    }
    STDMETHODIMP IsOutputFormatSupported(IAudioMediaType* opposite, IAudioMediaType* requested,
                                         IAudioMediaType** supported) override {
        return CheckFormat(opposite, requested, supported);
    }

    STDMETHODIMP GetInputChannelCount(UINT32* count) override {
        if (!count)
            return E_POINTER;
        *count = channels_;
        return S_OK;
    }

    // IAudioProcessingObjectConfiguration
    STDMETHODIMP LockForProcess(UINT32 inputs, APO_CONNECTION_DESCRIPTOR** in, UINT32 outputs,
                                APO_CONNECTION_DESCRIPTOR** out) override {
        if (!initialized_)
            return APOERR_NOT_INITIALIZED;
        if (engine_)
            return APOERR_APO_LOCKED;
        if (inputs != 1 || outputs != 1 || !in || !out || !in[0] || !out[0])
            return APOERR_NUM_CONNECTIONS_INVALID;
        UNCOMPRESSEDAUDIOFORMAT from, to;
        if (!IsSupported(in[0]->pFormat, from) || !IsSupported(out[0]->pFormat, to) ||
            from.dwSamplesPerFrame != to.dwSamplesPerFrame || from.fFramesPerSecond != to.fFramesPerSecond)
            return APOERR_INVALID_CONNECTION_FORMAT;
        if (out[0]->u32MaxFrameCount < in[0]->u32MaxFrameCount)
            return APOERR_INVALID_OUTPUT_MAXFRAMECOUNT;
        return Guard([&] {
            channels_ = from.dwSamplesPerFrame;
            sampleRate_ = from.fFramesPerSecond;
            auto engine = std::make_unique<wvin::Engine>(sampleRate_, channels_);
            if (!endpoint_.empty())
                watcher_ = std::make_unique<wvin::ConfigWatcher>(*engine, endpoint_, sampleRate_, channels_);
            silentFrames_ = engine->TailFrames();
            engine_ = std::move(engine);
            return S_OK;
        });
    }

    STDMETHODIMP UnlockForProcess() override {
        if (!engine_)
            return APOERR_ALREADY_UNLOCKED;
        watcher_.reset(); // it uses the engine
        engine_.reset();
        return S_OK;
    }

    // IAudioProcessingObjectRT: no allocation, locks or system calls from here down.
    STDMETHODIMP_(void) APOProcess(UINT32, APO_CONNECTION_PROPERTY** in, UINT32,
                                   APO_CONNECTION_PROPERTY** out) override {
        const APO_CONNECTION_PROPERTY& source = *in[0];
        APO_CONNECTION_PROPERTY& target = *out[0];
        const UINT32 frames = source.u32ValidFrameCount;
        target.u32ValidFrameCount = frames;
        if (source.u32BufferFlags == BUFFER_INVALID || !engine_) {
            target.u32BufferFlags = source.u32BufferFlags;
            return;
        }
        const bool silent = source.u32BufferFlags == BUFFER_SILENT;
        silentFrames_ = silent ? silentFrames_ + frames : 0;
        engine_->Process(silent ? nullptr : reinterpret_cast<const float*>(source.pBuffer),
                         reinterpret_cast<float*>(target.pBuffer), frames);
        // Keep playing the filter's tail before reporting silence.
        target.u32BufferFlags = silentFrames_ > engine_->TailFrames() + frames ? BUFFER_SILENT : BUFFER_VALID;
    }
    STDMETHODIMP_(UINT32) CalcInputFrames(UINT32 frames) override { return frames; }
    STDMETHODIMP_(UINT32) CalcOutputFrames(UINT32 frames) override { return frames; }

    // IAudioSystemEffects2
    STDMETHODIMP GetEffectsList(LPGUID* ids, UINT* count, HANDLE) override {
        if (!ids || !count)
            return E_POINTER;
        *count = 0;
        *ids = static_cast<LPGUID>(CoTaskMemAlloc(sizeof(GUID)));
        if (!*ids)
            return E_OUTOFMEMORY;
        **ids = EFFECT_WvinEqualizer;
        *count = 1;
        return S_OK;
    }

private:
    class InnerUnknown final : public IUnknown {
    public:
        explicit InnerUnknown(WvinApo& owner) : owner_(owner) {}
        STDMETHODIMP QueryInterface(REFIID iid, void** out) override {
            if (!out)
                return E_POINTER;
            if (iid == __uuidof(IUnknown))
                *out = static_cast<IUnknown*>(this);
            else if (iid == __uuidof(IAudioProcessingObject))
                *out = static_cast<IAudioProcessingObject*>(&owner_);
            else if (iid == __uuidof(IAudioProcessingObjectRT))
                *out = static_cast<IAudioProcessingObjectRT*>(&owner_);
            else if (iid == __uuidof(IAudioProcessingObjectConfiguration))
                *out = static_cast<IAudioProcessingObjectConfiguration*>(&owner_);
            else if (iid == __uuidof(IAudioSystemEffects) || iid == __uuidof(IAudioSystemEffects2))
                *out = static_cast<IAudioSystemEffects2*>(&owner_);
            else {
                *out = nullptr;
                return E_NOINTERFACE;
            }
            static_cast<IUnknown*>(*out)->AddRef();
            return S_OK;
        }
        STDMETHODIMP_(ULONG) AddRef() override { return ++references_; }
        STDMETHODIMP_(ULONG) Release() override {
            const ULONG left = --references_;
            if (!left)
                delete &owner_;
            return left;
        }

    private:
        WvinApo& owner_;
        std::atomic<ULONG> references_{1};
    };

    HRESULT CheckFormat(IAudioMediaType* opposite, IAudioMediaType* requested, IAudioMediaType** supported) {
        if (!requested || !supported)
            return E_POINTER;
        *supported = nullptr;
        UNCOMPRESSEDAUDIOFORMAT format, other;
        if (!IsSupported(requested, format))
            return APOERR_FORMAT_NOT_SUPPORTED;
        // We never convert, so both sides must agree. S_FALSE carries the counter-offer.
        if (opposite && IsSupported(opposite, other) &&
            (other.dwSamplesPerFrame != format.dwSamplesPerFrame || other.fFramesPerSecond != format.fFramesPerSecond)) {
            *supported = opposite;
            opposite->AddRef();
            return S_FALSE;
        }
        *supported = requested;
        requested->AddRef();
        return S_OK;
    }

    InnerUnknown inner_;
    IUnknown* const outer_; // not counted, per the aggregation rules
    bool initialized_ = false;
    std::wstring endpoint_;
    UINT32 channels_ = 2;
    double sampleRate_ = 48000;
    size_t silentFrames_ = 0;
    std::unique_ptr<wvin::Engine> engine_;
    std::unique_ptr<wvin::ConfigWatcher> watcher_;
};

class Factory final : public IClassFactory {
public:
    STDMETHODIMP QueryInterface(REFIID iid, void** out) override {
        if (!out)
            return E_POINTER;
        *out = iid == __uuidof(IUnknown) || iid == __uuidof(IClassFactory) ? this : nullptr;
        return *out ? S_OK : E_NOINTERFACE;
    }
    STDMETHODIMP_(ULONG) AddRef() override { return 2; } // static lifetime
    STDMETHODIMP_(ULONG) Release() override { return 1; }
    STDMETHODIMP CreateInstance(IUnknown* outer, REFIID iid, void** out) override {
        if (!out)
            return E_POINTER;
        *out = nullptr;
        if (outer && iid != __uuidof(IUnknown))
            return CLASS_E_NOAGGREGATION;
        return Guard([&] {
            auto object = new WvinApo(outer);
            const HRESULT result = object->Inner()->QueryInterface(iid, out);
            object->Inner()->Release();
            return result;
        });
    }
    STDMETHODIMP LockServer(BOOL lock) override {
        liveObjects += lock ? 1 : -1;
        return S_OK;
    }
};

Factory factory;

} // namespace

STDAPI DllGetClassObject(REFCLSID clsid, REFIID iid, void** out) {
    if (clsid != CLSID_WvinApo) {
        if (out)
            *out = nullptr;
        return CLASS_E_CLASSNOTAVAILABLE;
    }
    return factory.QueryInterface(iid, out);
}

STDAPI DllCanUnloadNow() { return liveObjects == 0 ? S_OK : S_FALSE; }
