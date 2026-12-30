#include <windows.h>
#include <memory>
#include <mmdeviceapi.h>
#include <audioclient.h>
#include <wrl/client.h>
#include <ksmedia.h>
using Microsoft::WRL::ComPtr;
#define API extern "C" __declspec(dllexport)
#define CHECK(x) if(HRESULT e=(x);FAILED(e)) return e
struct Endpoint {
    ComPtr<IAudioClient> client;
    ComPtr<IAudioCaptureClient> capture;
    WAVEFORMATEX* fmt{};
    ~Endpoint(){if(client)client->Stop(); CoTaskMemFree(fmt);}
};
API HRESULT audioOpen(int mic,Endpoint** out,int* rate,int* channels,int* bits,int* floating){
    CHECK(CoInitializeEx(nullptr,COINIT_MULTITHREADED));
    struct Balance {bool release=true; ~Balance(){if(release)CoUninitialize();}} balance;
    auto endpoint=std::make_unique<Endpoint>();
    ComPtr<IMMDeviceEnumerator> enumerator;
    ComPtr<IMMDevice> device;
    CHECK(CoCreateInstance(__uuidof(MMDeviceEnumerator),nullptr,CLSCTX_ALL,IID_PPV_ARGS(&enumerator)));
    CHECK(enumerator->GetDefaultAudioEndpoint(mic?eCapture:eRender,eConsole,&device));
    CHECK(device->Activate(__uuidof(IAudioClient),CLSCTX_ALL,nullptr,&endpoint->client));
    CHECK(endpoint->client->GetMixFormat(&endpoint->fmt));
    auto f=endpoint->fmt;
    auto sub=reinterpret_cast<WAVEFORMATEXTENSIBLE*>(f);
    *floating=f->wFormatTag==WAVE_FORMAT_IEEE_FLOAT||
        (f->wFormatTag==WAVE_FORMAT_EXTENSIBLE && sub->SubFormat==KSDATAFORMAT_SUBTYPE_IEEE_FLOAT);
    if(!*floating && f->wFormatTag!=WAVE_FORMAT_PCM &&
        !(f->wFormatTag==WAVE_FORMAT_EXTENSIBLE && sub->SubFormat==KSDATAFORMAT_SUBTYPE_PCM))return E_NOTIMPL;
    *rate=f->nSamplesPerSec; *channels=f->nChannels; *bits=f->wBitsPerSample;
    if(!out)return S_OK;
    CHECK(endpoint->client->Initialize(AUDCLNT_SHAREMODE_SHARED,mic?0:AUDCLNT_STREAMFLAGS_LOOPBACK,
        1000000,0,f,nullptr));
    CHECK(endpoint->client->GetService(IID_PPV_ARGS(&endpoint->capture)));
    CHECK(endpoint->client->Start());
    *out=endpoint.release();
    balance.release=false;
    return S_OK;
}
API HRESULT audioGet(Endpoint* e,BYTE** data, UINT* samples,DWORD* flags,UINT64* time100ns){
    return e->capture->GetBuffer(data,samples,flags,nullptr,time100ns);
}
API HRESULT audioRelease(Endpoint* e,UINT samples){return e->capture->ReleaseBuffer(samples);}
API void audioClose(Endpoint* e){delete e;CoUninitialize();}
