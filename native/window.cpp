#define NOMINMAX
#include <windows.h>
#include <d3d11.h>
#include <dwmapi.h>
#include <wrl/client.h>
#include <imgui.h>
#include <backends/imgui_impl_win32.h>
#include <backends/imgui_impl_dx11.h>
#include <misc/freetype/imgui_freetype.h>
#include <string>
#include <filesystem>
#include <algorithm>
#include <cmath>
using Microsoft::WRL::ComPtr;
#define API extern "C" __declspec(dllexport)
static HWND hwnd;
static ComPtr<ID3D11Device> device;
static ComPtr<ID3D11DeviceContext> ctx;
static ComPtr<IDXGISwapChain> swap;
static ComPtr<ID3D11RenderTargetView> target;
static ComPtr<ID3D11Texture2D> preview;
static ComPtr<ID3D11ShaderResourceView> view;
static bool quit,resize,hiddenMode,listening;
static int keys,pressed;
static UINT dpi=96,builtDpi;
static ImFont* fonts[6];
static std::filesystem::path assets;
extern IMGUI_IMPL_API LRESULT ImGui_ImplWin32_WndProcHandler(HWND,UINT,WPARAM,LPARAM);

static int px(int logical,UINT d){return MulDiv(logical,d,96);}
static RECT outer(int w,int h,UINT d){
    RECT r{0,0,w,h};
    AdjustWindowRectExForDpi(&r,WS_OVERLAPPEDWINDOW,FALSE,0,d);
    return {0,0,r.right-r.left,r.bottom-r.top};
}
static int mods(){
    return ((GetKeyState(VK_MENU)&0x8000)?MOD_ALT:0)|
        ((GetKeyState(VK_CONTROL)&0x8000)?MOD_CONTROL:0)|
        ((GetKeyState(VK_SHIFT)&0x8000)?MOD_SHIFT:0)|
        (((GetKeyState(VK_LWIN)|GetKeyState(VK_RWIN))&0x8000)?MOD_WIN:0);
}
static LRESULT CALLBACK proc(HWND w,UINT msg,WPARAM wp,LPARAM lp){
    switch(msg){
    case WM_CLOSE: quit=true;return 0;
    case WM_GETMINMAXINFO: {
        UINT actual=GetDpiForWindow(w);
        UINT d=hiddenMode?dpi:actual;
        auto r=outer(px(738,d),px(418,d),actual);
        reinterpret_cast<MINMAXINFO*>(lp)->ptMinTrackSize={r.right,r.bottom};
        return 0;
    }
    case WM_DPICHANGED:{
        dpi=HIWORD(wp);
        RECT r=*reinterpret_cast<RECT*>(lp);
        SetWindowPos(w,nullptr,r.left,r.top,r.right-r.left,r.bottom-r.top,SWP_NOZORDER|SWP_NOACTIVATE);
        resize=true;
        return 0;
    }
    case WM_SIZE: resize=wp!=SIZE_MINIMIZED;return 0;
    case WM_HOTKEY: if(wp<3&&!listening)keys|=1<<(int)wp;return 0;
    case WM_KILLFOCUS: if(listening){pressed=-1;listening=false;}break;
    case WM_KEYDOWN: case WM_SYSKEYDOWN:
        if(listening && wp!=VK_CONTROL && wp!=VK_SHIFT && wp!=VK_MENU && wp!=VK_LWIN && wp!=VK_RWIN){
            if(!(lp&(1LL<<30))){
                pressed=wp==VK_ESCAPE?-1:(wp==VK_DELETE||wp==VK_BACK)?-2:0x10000|(mods()<<8)|(int)wp;
                listening=false;
            }
            return 0;
        }
        break;
    }
    if(ImGui_ImplWin32_WndProcHandler(w,msg,wp,lp))return 1;
    return DefWindowProcW(w,msg,wp,lp);
}
API void listenKey(int on){listening=on!=0; pressed=0;}
API int readKey(){auto k=pressed;pressed=0;return k;}
API int bindKey(int i,int key){
    UnregisterHotKey(hwnd,i);
    return !key||RegisterHotKey(hwnd,i,MOD_NOREPEAT|((key>>8)&15),key&255);
}
API HWND windowHandle(){return hwnd;}
API UINT uiDpi(){return builtDpi;}
API ImFont* uiFont(int n){return fonts[n];}
static bool rebuildFonts(){
    ImGui_ImplDX11_InvalidateDeviceObjects();
    auto& io=ImGui::GetIO();
    io.FontDefault=nullptr;
    io.Fonts->Clear();
    io.Fonts->TexDesiredWidth=dpi>144?4096:2048;
    wchar_t base[MAX_PATH]{};GetWindowsDirectoryW(base,MAX_PATH);
    auto sys=std::filesystem::path(base)/L"Fonts";
    auto load=[&](std::initializer_list<std::filesystem::path> paths,float size,ImFontConfig cfg,const ImWchar* range)->ImFont*{
        for(const auto& path:paths){
            if(GetFileAttributesW(path.c_str())==INVALID_FILE_ATTRIBUTES)continue;
            auto file=path.u8string();
            if(auto font=io.Fonts->AddFontFromFileTTF((const char*)file.c_str(),std::round(size*dpi/96.f),&cfg,range))return font;
        }
        return nullptr;
    };
    static const ImWchar latin[]={32,255,0x2000,0x206F,0x20A9,0x20A9,0xFFFD,0xFFFD,0};
    static const ImWchar kr[]={0x3131,0x318e,0xac00,0xd7a3,0};
    static const ImWchar icons[]={0xe000,0xe800,0};
    // FreeType REAL_DIM sizes include ascenders and descenders. Use a common baseline.
    for(int i=0;i<4;++i){
        float em=i==2?18.f:i==3?13.f:14.5f;
        bool bold=i==1||i==2;
        ImFontConfig cfg;cfg.PixelSnapH=true;
        auto korean=assets/(bold?"Pretendard-SemiBold.otf":"Pretendard-Regular.otf");
        auto malgun=sys/(bold?"malgunbd.ttf":"malgun.ttf");
        fonts[i]=load({sys/(bold?"seguisb.ttf":"SegUIVar.ttf"),sys/"segoeui.ttf",korean,malgun},em*1.32f,cfg,latin);
        if(!fonts[i])return false;
        cfg.MergeMode=true;cfg.GlyphOffset.y=std::round(-em*.035f*dpi/96.f);
        if(!load({korean,malgun,sys/"NotoSansKR-VF.ttf"},em*1.2f,cfg,kr))return false;
    }
    ImFontConfig ic;ic.FontBuilderFlags=ImGuiFreeTypeBuilderFlags_NoHinting;
    fonts[4]=load({assets/"lucide.ttf"},18,ic,icons);
    fonts[5]=load({assets/"lucide.ttf"},36,ic,icons);
    if(!fonts[4]||!fonts[5])return false;
    io.FontDefault=fonts[0];
    if(!io.Fonts->Build())return false;
    // Make counters tabular even when the installed fallback has proportional digits.
    for(int i=0;i<4;i++){
        auto f=fonts[i];
        float advance=0;
        for(int c=48;c<=57;c++)advance=std::max(advance,f->GetCharAdvance((ImWchar)c));
        for(auto& g:f->Glyphs)if(g.Codepoint>=48&&g.Codepoint<=57){
            const float shift=std::round((advance-g.AdvanceX)/2);
            g.X0+=shift;g.X1+=shift;
            f->IndexAdvanceX[g.Codepoint]=g.AdvanceX=advance;
        }
    }
    builtDpi=dpi;
    return ImGui_ImplDX11_CreateDeviceObjects();
}
API int createUi(int hidden,const wchar_t* assetDir){
    hiddenMode=hidden!=0;
    assets=assetDir;
    WNDCLASSW wc{};
    wc.hInstance=GetModuleHandleW(nullptr);
    wc.lpfnWndProc=proc;wc.lpszClassName=L"CaptureItWindow";
    wc.hCursor=LoadCursor(nullptr,IDC_ARROW);
    wc.hIcon=LoadIconW(wc.hInstance,MAKEINTRESOURCEW(32512));
    if(!wc.hIcon)wc.hIcon=(HICON)LoadImageW(nullptr,(assets/L"CaptureIt.ico").c_str(),IMAGE_ICON,0,0,LR_LOADFROMFILE|LR_DEFAULTSIZE);
    RegisterClassW(&wc);
    hwnd=CreateWindowW(wc.lpszClassName,L"Capture it!",WS_OVERLAPPEDWINDOW,
        CW_USEDEFAULT,CW_USEDEFAULT,1040,680,nullptr,nullptr,wc.hInstance,nullptr);
    if(!hwnd)return 0;
    dpi=GetDpiForWindow(hwnd);
    MONITORINFO mi{sizeof(mi)};
    GetMonitorInfoW(MonitorFromWindow(hwnd,MONITOR_DEFAULTTONEAREST),&mi);
    auto work=mi.rcWork;
    auto size=outer(px(1040,dpi),px(680,dpi),dpi);
    int w=std::min<int>(size.right,work.right-work.left);
    int h=std::min<int>(size.bottom,work.bottom-work.top);
    SetWindowPos(hwnd,nullptr,(work.left+work.right-w)/2,(work.top+work.bottom-h)/2,w,h,SWP_NOZORDER|SWP_NOACTIVATE);
    BOOL dark=TRUE;DwmSetWindowAttribute(hwnd,20,&dark,sizeof dark);
    COLORREF caption=RGB(32,32,32);DwmSetWindowAttribute(hwnd,35,&caption,sizeof caption);
    DXGI_SWAP_CHAIN_DESC desc{};
    desc.BufferCount=2;desc.BufferDesc.Format=DXGI_FORMAT_R8G8B8A8_UNORM;
    desc.BufferUsage=DXGI_USAGE_RENDER_TARGET_OUTPUT;desc.OutputWindow=hwnd;
    desc.SampleDesc.Count=1;desc.Windowed=TRUE;desc.SwapEffect=DXGI_SWAP_EFFECT_FLIP_DISCARD;
    if(FAILED(D3D11CreateDeviceAndSwapChain(nullptr,D3D_DRIVER_TYPE_HARDWARE,nullptr,0,
        nullptr,0,D3D11_SDK_VERSION,&desc,&swap,&device,nullptr,&ctx)))return 0;
    ImGui::CreateContext();
    auto& io=ImGui::GetIO();io.IniFilename=nullptr;
    io.ConfigFlags|=ImGuiConfigFlags_NavEnableKeyboard;
    if(!ImGui_ImplWin32_Init(hwnd)||!ImGui_ImplDX11_Init(device.Get(),ctx.Get()))return 0;
    if(!hidden)ShowWindow(hwnd,SW_SHOW);
    resize=true;
    return 1;
}
// Only hidden rendering tests may simulate a DPI transition. No OS settings change.
API void testLayout(UINT d,int width,int height){
    if(!hiddenMode)return;
    auto size=outer(width,height,GetDpiForWindow(hwnd));
    RECT r{};GetWindowRect(hwnd,&r);
    r.right=r.left+size.right;r.bottom=r.top+size.bottom;
    SendMessageW(hwnd,WM_DPICHANGED,MAKELONG(d,d),(LPARAM)&r);
}
API int beginUi(){
    MSG msg{};
    while(PeekMessageW(&msg,nullptr,0,0,PM_REMOVE)){
        if(!listening)TranslateMessage(&msg);
        DispatchMessageW(&msg);
    }
    if(quit)return -1;
    if(!hiddenMode)dpi=GetDpiForWindow(hwnd);
    if(dpi!=builtDpi&&!rebuildFonts())return -2;
    if(resize){
        ctx->OMSetRenderTargets(0,nullptr,nullptr);
        target.Reset();
        if(FAILED(swap->ResizeBuffers(0,0,0,DXGI_FORMAT_UNKNOWN,0)))return -3;
        ComPtr<ID3D11Texture2D> back;
        if(FAILED(swap->GetBuffer(0,IID_PPV_ARGS(&back)))||
           FAILED(device->CreateRenderTargetView(back.Get(),nullptr,&target)))return -3;
        resize=false;
    }
    ImGui_ImplDX11_NewFrame();ImGui_ImplWin32_NewFrame();ImGui::NewFrame();
    int k=keys;keys=0;return k;
}
API void* upload(void* pixels,int w,int h){
    D3D11_TEXTURE2D_DESC d{};
    if(preview)preview->GetDesc(&d);
    if(d.Width!=w||d.Height!=h){
        preview.Reset();view.Reset();
        d.Width=w;d.Height=h;d.ArraySize=d.MipLevels=d.SampleDesc.Count=1;
        d.Format=DXGI_FORMAT_B8G8R8X8_UNORM;d.BindFlags=D3D11_BIND_SHADER_RESOURCE;
        if(FAILED(device->CreateTexture2D(&d,nullptr,&preview))||
           FAILED(device->CreateShaderResourceView(preview.Get(),nullptr,&view)))return nullptr;
    }
    ctx->UpdateSubresource(preview.Get(),0,nullptr,pixels,w*4,0);
    return view.Get();
}
API void endUi(unsigned char* testPixels, int stride, int rows){
    ImGui::Render();
    const float color[4]={.06f,.07f,.09f,1};
    ctx->OMSetRenderTargets(1,target.GetAddressOf(),nullptr);
    ctx->ClearRenderTargetView(target.Get(),color);
    ImGui_ImplDX11_RenderDrawData(ImGui::GetDrawData());
    // Hidden smoke test only, copy our own freshly rendered UI for visual QA.
    if(testPixels){
        ComPtr<ID3D11Texture2D> back,staging;
        if(SUCCEEDED(swap->GetBuffer(0,IID_PPV_ARGS(&back)))){
            D3D11_TEXTURE2D_DESC d{};
            back->GetDesc(&d);
            d.Usage=D3D11_USAGE_STAGING;d.BindFlags=0;d.CPUAccessFlags=D3D11_CPU_ACCESS_READ;d.MiscFlags=0;
            if(stride==d.Width*4&&rows==d.Height&&SUCCEEDED(device->CreateTexture2D(&d,nullptr,&staging))){
                ctx->CopyResource(staging.Get(),back.Get());
                D3D11_MAPPED_SUBRESOURCE map{};
                if(SUCCEEDED(ctx->Map(staging.Get(),0,D3D11_MAP_READ,0,&map))){
                    for(int y=0;y<rows;y++){
                        auto src=(UINT*)((BYTE*)map.pData+y*map.RowPitch);
                        auto dst=(UINT*)(testPixels+y*stride);
                        for(int x=0;x<stride/4;x++){UINT c=src[x];dst[x]=(c&0xff00ff00)|((c&255)<<16)|((c>>16)&255);}
                    }
                    ctx->Unmap(staging.Get(),0);
                }
            }
        }
    }
    if(swap->Present(1,0)==DXGI_STATUS_OCCLUDED)Sleep(50);
}
API void destroyUi(){
    ImGui_ImplDX11_Shutdown();ImGui_ImplWin32_Shutdown();ImGui::DestroyContext();
    view.Reset();preview.Reset();target.Reset();swap.Reset();ctx.Reset();device.Reset();
    DestroyWindow(hwnd);
}
