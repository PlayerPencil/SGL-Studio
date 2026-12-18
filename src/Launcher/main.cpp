// Portable Windows entry point. Keep the original argv and working directory for
// relative project paths, but always resolve the private .NET host beside the app.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <cwchar>
#include <cstdio>
#include <string>
#include <hostfxr.h>

static int fail(const wchar_t *message)
{
    MessageBoxW(nullptr, message, L"SGL Studio", MB_ICONERROR | MB_OK);
    return 1;
}

// Run only from the prepared folder. All moves are on the same volume.
static int apply(const wchar_t *host, const wchar_t *pid)
{
    using std::wstring;
    wstring stage(host);
    stage.resize(stage.find_last_of(L'\\'));
    auto split=stage.find_last_of(L'\\');
    if (split==wstring::npos || stage.substr(split+1,11)!=L".sgl-ready-" || stage.size()!=split+44) return 2;
    wstring root=stage.substr(0,split), backup=stage+L"\\previous";
    HANDLE parent=OpenProcess(SYNCHRONIZE,FALSE,wcstoul(pid,nullptr,10));
    if(parent){
        DWORD result=WaitForSingleObject(parent,30000);
        CloseHandle(parent);
        if(result!=WAIT_OBJECT_0)return fail(L"程序尚未退出，更新取消。");
    }
    const wstring app=L"\\app", exe=L"\\SglStudio.exe";
    auto move=[](const wstring &a,const wstring &b){return MoveFileW(a.c_str(),b.c_str())!=0;};
    if(!CreateDirectoryW(backup.c_str(),nullptr))return fail(L"无法建立备份，更新取消。");
    bool saved=move(root+exe,backup+exe);
    bool archived=saved&&move(root+app,backup+app);
    bool installed=archived&&move(stage+app,root+app);
    if(!installed||!move(stage+exe,root+exe)){
        bool ok=true;
        if(installed)ok=move(root+app,stage+app);
        if(archived)ok=move(backup+app,root+app)&&ok;
        if(saved)ok=move(backup+exe,root+exe)&&ok;
        if(!ok)return fail((L"请从此目录手动恢复旧文件：\n"+backup).c_str());
        return fail(L"更新未安装，已保留原版。请关闭其他工作台和 MCP 客户端后重试。");
    }
    STARTUPINFOW si{}; si.cb=sizeof(si);
    PROCESS_INFORMATION pi{};
    if(!CreateProcessW((root+exe).c_str(),nullptr,nullptr,nullptr,FALSE,0,nullptr,root.c_str(),&si,&pi))
        return fail(L"更新完成，请手动启动 SglStudio.exe。");
    CloseHandle(pi.hThread); CloseHandle(pi.hProcess);
    return 0;
}

int wmain(int argc, wchar_t **argv)
{
    static wchar_t host[32768], root[32768], fxr[32768], app[32768];
    DWORD n = GetModuleFileNameW(nullptr, host, ARRAYSIZE(host));
    if (!n || n >= ARRAYSIZE(host)-40) return fail(L"无法确定安装路径，请使用较短的目录。");
    wcscpy(root, host);
    wchar_t *end = wcsrchr(root, L'\\');
    if (!end) return fail(L"无法定位软件目录。");
    if(argc==2 && !_wcsicmp(end+1,L"Apply.exe"))return apply(host,argv[1]);
    wcscpy(end + 1, L"app");
    swprintf(fxr, ARRAYSIZE(fxr), L"%ls\\hostfxr.dll", root);
    swprintf(app, ARRAYSIZE(app), L"%ls\\SglStudio.dll", root);
    HMODULE lib = LoadLibraryExW(fxr, nullptr, LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_SYSTEM32);
    if (!lib || GetFileAttributesW(app)==INVALID_FILE_ATTRIBUTES)
        return fail(L"未找到完整运行环境。请解压整个发行包，并将 app 文件夹保留在 SglStudio.exe 旁。");
    auto run = reinterpret_cast<hostfxr_main_startupinfo_fn>(GetProcAddress(lib, "hostfxr_main_startupinfo"));
    if (!run) return fail(L"运行环境版本不匹配，请重新解压完整发行包。");
    return run(argc, const_cast<const wchar_t **>(argv), host, root, app);
}
