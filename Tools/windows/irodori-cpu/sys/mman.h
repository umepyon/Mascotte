// Windows には mmap がないので、irodori-cpu が使う分だけを、Windows の言葉に置きかえる(読むだけのファイルの割り当て)
#pragma once
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <io.h>
#include <fcntl.h>
#include <cstddef>
#include <string>

#define PROT_READ 1
#define PROT_WRITE 2
#define MAP_PRIVATE 2
#define MAP_FAILED ((void *) -1)
#define MADV_RANDOM 1
#define MADV_WILLNEED 3
#define MADV_DONTNEED 4
#define _SC_PAGESIZE 30

inline long sysconf(int) { SYSTEM_INFO i; GetSystemInfo(&i); return (long) i.dwPageSize; }
inline void * mmap(void *, size_t, int, int, int fd, int) {
    HANDLE m = CreateFileMappingW((HANDLE) _get_osfhandle(fd), nullptr, PAGE_READONLY, 0, 0, nullptr);
    if (!m) return MAP_FAILED;
    void * p = MapViewOfFile(m, FILE_MAP_READ, 0, 0, 0);
    CloseHandle(m);
    return p ? p : MAP_FAILED;
}
inline int munmap(void * p, size_t) { return UnmapViewOfFile(p) ? 0 : -1; }
// どれも速さとメモリのための頼みごとで、断られても読める中身は変わらない。だから失敗しても 0 を返す
inline int madvise(void * p, size_t n, int how) {
    // 鍵をかけていないページの VirtualUnlock は、そのページを作業メモリから外す
    if (how == MADV_DONTNEED) VirtualUnlock(p, n);
    if (how == MADV_WILLNEED) { WIN32_MEMORY_RANGE_ENTRY r{p, n}; PrefetchVirtualMemory(GetCurrentProcess(), 1, &r, 0); }
    return 0;
}
// 日本語のフォルダでも開けるように、UTF-8 の道を広い文字にして開く
inline int open_utf8(const char * path, int) {
    const int n = MultiByteToWideChar(CP_UTF8, 0, path, -1, nullptr, 0);
    std::wstring w((size_t) n, L'\0');
    MultiByteToWideChar(CP_UTF8, 0, path, -1, w.data(), n);
    return _wopen(w.c_str(), _O_RDONLY | _O_BINARY);
}
#define open open_utf8
