#include <windows.h>
#include <d3d11.h>
#include <wrl/client.h>
#include <cstdio>
#include <algorithm>
#include <vector>
#include <numeric>
using Microsoft::WRL::ComPtr;
#define TRY(x) if(FAILED(x))return 1
static long long ticks(){LARGE_INTEGER t; QueryPerformanceCounter(&t);return t.QuadPart;}
static void report(const char* name,std::vector<double>& times){
    std::sort(times.begin(),times.end());
    printf("%s,%zu,%.4f,%.4f,%.4f\n",name,times.size(),std::accumulate(times.begin(),times.end(),0.)/times.size(),
        times[times.size()/2],times[times.size()*95/100]);
}
int main(){
    ComPtr<IDXGIFactory1> factory;
    TRY(CreateDXGIFactory1(IID_PPV_ARGS(&factory)));
    ComPtr<IDXGIAdapter1> adapter;
    DXGI_ADAPTER_DESC1 gpu{};
    for(UINT i=0;;i++){
        if(factory->EnumAdapters1(i,adapter.ReleaseAndGetAddressOf())!=S_OK)return 1;
        TRY(adapter->GetDesc1(&gpu));
        if(gpu.VendorId==0x10de)break;
    }
    ComPtr<ID3D11Device> device;
    ComPtr<ID3D11DeviceContext> ctx;
    TRY(D3D11CreateDevice(adapter.Get(),D3D_DRIVER_TYPE_UNKNOWN,nullptr,0,nullptr,0,D3D11_SDK_VERSION,&device,nullptr,&ctx));
    constexpr UINT w=2560,h=1440;
    D3D11_TEXTURE2D_DESC d{w,h,1,1,DXGI_FORMAT_B8G8R8A8_UNORM,{1,0},D3D11_USAGE_DEFAULT,D3D11_BIND_SHADER_RESOURCE};
    ComPtr<ID3D11Texture2D> tex,stage;
    TRY(device->CreateTexture2D(&d,nullptr,&tex));
    d.BindFlags=0;d.Usage=D3D11_USAGE_STAGING;d.CPUAccessFlags=D3D11_CPU_ACCESS_READ;
    TRY(device->CreateTexture2D(&d,nullptr,&stage));
    D3D11_QUERY_DESC desc{D3D11_QUERY_EVENT};
    ComPtr<ID3D11Query> done;
    TRY(device->CreateQuery(&desc,&done));
    std::vector<unsigned> a(w*h),b(w*h);
    std::iota(a.begin(),a.end(),0u);
    std::vector<double> up,down,copy;
    LARGE_INTEGER freq; QueryPerformanceFrequency(&freq);
    double ms=1000./freq.QuadPart;
    for(unsigned i=0;i<190;i++){
        a[0]=i;
        auto start=ticks();
        ctx->UpdateSubresource(tex.Get(),0,nullptr,a.data(),w*4,0);
        ctx->End(done.Get());ctx->Flush();
        HRESULT hr;
        while((hr=ctx->GetData(done.Get(),nullptr,0,D3D11_ASYNC_GETDATA_DONOTFLUSH))==S_FALSE)SwitchToThread();
        TRY(hr);
        auto middle=ticks();
        ctx->CopyResource(stage.Get(),tex.Get());
        D3D11_MAPPED_SUBRESOURCE map{};
        TRY(ctx->Map(stage.Get(),0,D3D11_MAP_READ,0,&map));
        auto read=ticks();
        for(unsigned y=0;y<h;y++)memcpy(b.data()+y*w,(char*)map.pData+y*map.RowPitch,w*4);
        auto end=ticks();
        ctx->Unmap(stage.Get(),0);
        if(a!=b)return 2;
        if(i>=10){up.push_back((middle-start)*ms);down.push_back((read-middle)*ms);copy.push_back((end-read)*ms);}
    }
    printf("synthetic_2560x1440_BGRA,samples,mean_ms,p50_ms,p95_ms\n");
    report("UpdateSubresource_to_GPU_event",up);
    report("GPU_to_staging_Map",down);
    report("mapped_to_CPU_memcpy",copy);
}
