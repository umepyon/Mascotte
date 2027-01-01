// irodori-cpu の worker だけを、Windows で動かす入口。サーバー、更新、モデルを取ってくる所は入れない。
#include <windows.h>
#include <shellapi.h>
#include <cstdio>
#include <fcntl.h>
#include <io.h>
#include <stdexcept>
#include <string>
#include <vector>

#include "gguf.h"
#include "kernels.h"
#include "models.h"
#include "serve.h"
#include "server.h"
#include "synthesizer.h"

namespace irodori {
// tools/models.cpp と同じ答え
std::string catalog_name(const Synthesizer & s) {
    if (s.fixed_steps()) return "irodori-tts-v5-pdd" + std::to_string(s.default_steps());
    return s.guided() ? "irodori-tts-v5" : "irodori-tts-v5-mf";
}
std::string info_name(const Gguf & m, const Synthesizer & s) { return s.fixed_steps() ? catalog_name(s) : m.str("general.name"); }
std::string model_file(const std::string & a) { return a; }
std::filesystem::path fast_decoder_file(bool fetch) {
    if (fetch) throw std::runtime_error("this build has no fast-24k");
    return {};
}
int run_server(CommandLine &, const Kernels &) { throw std::runtime_error("this build has no server"); }
}  // namespace irodori

static int cores() {
    DWORD n = 0;
    GetLogicalProcessorInformationEx(RelationProcessorCore, nullptr, &n);
    std::vector<char> b(n);
    if (!n || !GetLogicalProcessorInformationEx(RelationProcessorCore, (PSYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX) b.data(), &n)) return 0;
    int all = 0, fast = 0, top = 0;
    for (DWORD at = 0; at < n;) {
        auto * i = (PSYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX) (b.data() + at);
        const int c = i->Processor.EfficiencyClass;
        if (c > top) { top = c; fast = 0; }
        if (c == top) fast++;
        all++;
        at += i->Size;
    }
    return fast ? fast : all;  // 速いコアだけを使う(遅いコアを混ぜると、待ち合わせで遅くなる)
}

int main() {
    _setmode(_fileno(stdin), _O_BINARY);
    _setmode(_fileno(stdout), _O_BINARY);
    int argc = 0;
    wchar_t ** w = CommandLineToArgvW(GetCommandLineW(), &argc);
    std::vector<std::string> a;
    for (int i = 0; i < argc; i++) {
        const int n = WideCharToMultiByte(CP_UTF8, 0, w[i], -1, nullptr, 0, nullptr, nullptr);
        std::string s((size_t) n, '\0');
        WideCharToMultiByte(CP_UTF8, 0, w[i], -1, s.data(), n, nullptr, nullptr);
        s.resize((size_t) n - 1);
        a.push_back(s);
    }
    if (argc < 3 || a[1] != "worker") { std::fputs("usage: irodori-cpu worker MODEL.gguf [options]\n", stderr); return 2; }
    if (const int n = cores()) irodori::set_threads(n);
    std::vector<char *> v;
    for (auto & s : a) v.push_back(s.data());
    v.push_back(nullptr);
    return irodori::serve(argc, v.data());
}
