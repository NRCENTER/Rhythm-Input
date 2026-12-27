#include <windows.h>
#include <wincrypt.h>
#include <vector>
#include <string>
#pragma comment(lib,"crypt32.lib")
using Factory=HRESULT(WINAPI*)(void*,void**);
static Factory factory;
static void* context;
static BOOL CALLBACK Setup(PINIT_ONCE,void*,void**){
 wchar_t dir[MAX_PATH];
 if(!GetSystemDirectoryW(dir,MAX_PATH))return FALSE;
 auto path=std::wstring(dir)+L"\\GameInputInbox.dll";
 HANDLE file=CreateFileW(path.c_str(),GENERIC_READ,FILE_SHARE_READ,nullptr,OPEN_EXISTING,0,nullptr);
 if(file==INVALID_HANDLE_VALUE)return FALSE;
 DWORD n=0,len=32;
 BYTE hash[32],expected[]={0xA2,0xF2,0x82,0xF0,0x2A,0x49,0x00,0x7B,0xE0,0xF4,0xF8,0x42,0x7F,0x5A,0xB7,0x42,0xE2,0x09,0xDA,0x3B,0xB8,0x49,0x73,0x87,0xFC,0x0A,0xB7,0x1F,0x15,0x50,0x70,0x0F};
 std::vector<BYTE> bytes(420200);
 bool ok=GetFileSize(file,nullptr)==bytes.size() && ReadFile(file,bytes.data(),420200,&n,nullptr) && n==420200 &&
 CryptHashCertificate2(L"SHA256",0,nullptr,bytes.data(),n,hash,&len) && !memcmp(hash,expected,32);
 HMODULE lib=ok?LoadLibraryW(path.c_str()):nullptr;
 CloseHandle(file);
 if(!lib)return FALSE;
 auto entry=(BYTE*)GetProcAddress(lib,"GameInputCreate");
 const BYTE fallback[]={0x48,0x8B,0xD3,0x48,0x8D,0x0D,0xDC,0x99,0x05,0x00,0x48,0x83,0xC4,0x20,0x5B,0xE9,0x5A,0x04,0x00,0x00};
 if(entry!=(BYTE*)lib+0x2620 || memcmp(entry+66,fallback,sizeof fallback))return FALSE;
 // Same two arguments as the inbox fallback in this specific build.
 context=entry+76+0x599dc;
 factory=(Factory)(entry+86+0x45a);
 return TRUE;
}
extern "C" __declspec(dllexport) HRESULT WINAPI GameInputCreate(void** out){
 if(!out)return E_POINTER;
 *out=nullptr;
 static INIT_ONCE once=INIT_ONCE_STATIC_INIT;
 if(!InitOnceExecuteOnce(&once,Setup,nullptr,nullptr))return HRESULT_FROM_WIN32(ERROR_REVISION_MISMATCH);
 return factory(context,out);
}
