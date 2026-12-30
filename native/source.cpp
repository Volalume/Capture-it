#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <d3d11.h>
#include <wrl/client.h>
#include <nvapi.h>
#include <cstdio>
#include <vector>
#include <filesystem>
using Microsoft::WRL::ComPtr;
namespace fs=std::filesystem;

// DCH drivers may keep nvapi64 in the active driver's package only.
static HMODULE loadNv() {
    if(auto m=LoadLibraryExW(L"nvapi64.dll",nullptr,LOAD_LIBRARY_SEARCH_SYSTEM32))return m;
    wchar_t sys[MAX_PATH]{};
    GetSystemDirectoryW(sys,MAX_PATH);
    auto root=(fs::path(sys)/L"DriverStore"/L"FileRepository").wstring()+L"\\";
    for(DWORD n=0;;n++){
        DISPLAY_DEVICEW d{sizeof(d)};
        if(!EnumDisplayDevicesW(nullptr,n,&d,0))break;
        if(!wcsstr(d.DeviceID,L"VEN_10DE"))continue;
        constexpr auto prefix=L"\\Registry\\Machine\\";
        if(_wcsnicmp(d.DeviceKey,prefix,wcslen(prefix)))continue;
        wchar_t paths[8192]{}; DWORD size=sizeof(paths);
        if(RegGetValueW(HKEY_LOCAL_MACHINE,d.DeviceKey+wcslen(prefix),L"UserModeDriverName",
            RRF_RT_REG_MULTI_SZ|RRF_RT_REG_SZ,nullptr,paths,&size))continue;
        auto file=(fs::path(paths).parent_path()/L"nvapi64.dll").lexically_normal();
        if(_wcsnicmp(file.c_str(),root.c_str(),root.size()))continue;
        if(auto m=LoadLibraryExW(file.c_str(),nullptr,LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR|LOAD_LIBRARY_SEARCH_SYSTEM32))return m;
    }
    return nullptr;
}

// Experimental Windows x64 ABI described by TheCruZ/nvidiaCapture. Ordinary
// OS render buffer only. No queue selection, retry on denial or elevation.
struct Request {
    unsigned version,target;
    NvPhysicalGpuHandle gpu;
    RECT rect;
    unsigned long long flags;
    unsigned format,pad;
    void** data;
};
static_assert(sizeof(Request)==56 && offsetof(Request,data)==48);
using ReadFn=int(__cdecl*)(ID3D11Device*,Request*);
struct Frame {
    void* data;
    long long bytes;
    int width,height,format;
    unsigned flags;
    long long ticks,elapsed;
};
struct Source {
    ComPtr<ID3D11Device> device;
    NvPhysicalGpuHandle gpu{};
    UINT target{};
    ReadFn read{};
    HANDLE timer{};
};
static HMODULE mod;
static ReadFn readFn;
#define API extern "C" __declspec(dllexport)
API int initNv(){
    if(!mod)mod=loadNv();
    if(!mod)return -2;
    int st=NvAPI_Initialize();
    if(st)return st;
    auto query=(void*(__cdecl*)(unsigned))GetProcAddress(mod,"nvapi_QueryInterface");
    if(query)readFn=(ReadFn)query(0xBCB1C536);
    return 0;
}
API void stopNv(){ NvAPI_Unload(); }
API void closeSource(Source* s){if(s&&s->timer)CloseHandle(s->timer);delete s;}
API void freeFrame(void* p){if(p) VirtualFree(p,0,MEM_RELEASE);}
API int openSource(const wchar_t* name, Source** out) {
    *out=nullptr;
    NvU32 id{};
    char ascii[64]{};
    if(!WideCharToMultiByte(CP_ACP,0,name,-1,ascii,sizeof ascii,nullptr,nullptr))return -5;
    int st=NvAPI_DISP_GetDisplayIdByDisplayName(ascii,&id);
    if(st)return st;
    if(!readFn)return -3;
    UINT pc=0,mc=0;
    if(GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS,&pc,&mc))return -10001;
    std::vector<DISPLAYCONFIG_PATH_INFO> paths(pc);
    std::vector<DISPLAYCONFIG_MODE_INFO> modes(mc);
    if(QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS,&pc,paths.data(),&mc,modes.data(),nullptr))return -10002;
    ComPtr<IDXGIFactory1> factory;
    if(FAILED(CreateDXGIFactory1(IID_PPV_ARGS(&factory))))return -10003;
    for(UINT i=0;i<pc;i++){
        auto& p=paths[i];
        DISPLAYCONFIG_SOURCE_DEVICE_NAME info{};
        info.header={DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME,sizeof(info),p.sourceInfo.adapterId,p.sourceInfo.id};
        if(DisplayConfigGetDeviceInfo(&info.header)||_wcsicmp(name,info.viewGdiDeviceName))continue;
        for(UINT j=0;;j++){
            ComPtr<IDXGIAdapter1> adapter;
            if(factory->EnumAdapters1(j,&adapter)!=S_OK)break;
            DXGI_ADAPTER_DESC1 desc{};
            if(FAILED(adapter->GetDesc1(&desc))||desc.VendorId!=0x10de||
                memcmp(&desc.AdapterLuid,&p.targetInfo.adapterId,sizeof(LUID)))continue;
            Source s{};
            s.target=p.targetInfo.id;
            s.read=readFn;
            st=NvAPI_SYS_GetPhysicalGpuFromDisplayId(id,&s.gpu);
            if(st)return st;
            HRESULT hr=D3D11CreateDevice(adapter.Get(),D3D_DRIVER_TYPE_UNKNOWN,nullptr,
                D3D11_CREATE_DEVICE_BGRA_SUPPORT,nullptr,0,D3D11_SDK_VERSION,&s.device,nullptr,nullptr);
            if(FAILED(hr))return hr;
            s.timer=CreateWaitableTimerExW(nullptr,nullptr,CREATE_WAITABLE_TIMER_HIGH_RESOLUTION,TIMER_ALL_ACCESS);
            *out=new Source(std::move(s));
            return 0;
        }
    }
    return -10004;
}
API void waitSource(Source* s,long long remaining100ns){
    LARGE_INTEGER due;
    due.QuadPart=-remaining100ns;
    if(s->timer && SetWaitableTimer(s->timer,&due,0,nullptr,nullptr,FALSE))
        WaitForSingleObject(s->timer,25);
    else Sleep(1);
}
API int acquire(Source* s,Frame* f){
    *f={};
    Request req{sizeof(Request)|(1u<<16),s->target,s->gpu};
    void* ptr=nullptr;
    req.data=&ptr;
    LARGE_INTEGER a,b;
    QueryPerformanceCounter(&a);
    int st=s->read(s->device.Get(),&req);
    QueryPerformanceCounter(&b);
    f->ticks=b.QuadPart;
    f->elapsed=b.QuadPart-a.QuadPart;
    if(st)return st;
    MEMORY_BASIC_INFORMATION mem{};
    if(!ptr||!VirtualQuery(ptr,&mem,sizeof mem)||mem.AllocationBase!=ptr||mem.State!=MEM_COMMIT||
        mem.Type!=MEM_PRIVATE||!(mem.Protect&(PAGE_READONLY|PAGE_READWRITE))||(mem.Protect&PAGE_GUARD))return -10005;
    f->data=ptr;
    f->bytes=mem.RegionSize;
    f->width=req.rect.right-req.rect.left;
    f->height=req.rect.bottom-req.rect.top;
    f->format=req.format;
    f->flags=(unsigned)req.flags;
    return 0;
}
#ifdef PROBE
int main(){
    int st=initNv();
    printf("NvAPI_Initialize=%d\n",st);
    if(st)return 1;
    wchar_t file[MAX_PATH]{};
    GetModuleFileNameW(mod,file,MAX_PATH);
    NvU32 driver=0; NvAPI_ShortString branch{};
    NvAPI_SYS_GetDriverAndBranchVersion(&driver,branch);
    printf("module=%ls driver=%u %s read_interface=%d\n",file,driver,branch,readFn!=nullptr);
    int ok=0;
    for(unsigned i=0;;++i){
        DISPLAY_DEVICEW d{sizeof(d)};
        if(!EnumDisplayDevicesW(nullptr,i,&d,0))break;
        if(!(d.StateFlags & DISPLAY_DEVICE_ATTACHED_TO_DESKTOP))continue;
        Source* s=nullptr;
        st=openSource(d.DeviceName,&s);
        printf("%ls %ls open=%d\n",d.DeviceName,d.DeviceString,st);
        if(!st){
            Frame f{};
            st=acquire(s,&f);
            NvAPI_ShortString msg{}; NvAPI_GetErrorMessage((NvAPI_Status)st,msg);
            printf("target=%u read=%d (%s) size=%dx%d format=%d memory_region=%lld flags=%u\n",s->target,st,msg,f.width,f.height,f.format,f.bytes,f.flags);
            if(!st)++ok;
            freeFrame(f.data);
            closeSource(s);
        }
    }
    stopNv();
    return ok?0:2;
}
#endif
