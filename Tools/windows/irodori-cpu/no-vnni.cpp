// AVX-VNNI の組は入れないので、呼ばれない。つなぐためだけに置く
#include <cstdlib>
#include <cstdint>
#include "kernels/avx2-products.h"
namespace irodori { namespace avx2 {
void run_int8_tile_vnni(const Product &, int64_t, int64_t, int64_t, const void *, const float *) { std::abort(); }
void run_out1_int8_vnni(const Product &, int64_t, int64_t, const void *, const float *) { std::abort(); }
} }
