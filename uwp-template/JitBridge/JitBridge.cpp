// Native ARM Thumb-2 execution bridge & UWP executable memory allocator.
// Executable memory strategy ported from J2ME-for-WP os_uwp_memory.cpp:
//   1. CreateFileMappingFromApp(PAGE_EXECUTE_READWRITE) + MapViewOfFileFromApp(FILE_MAP_EXECUTE)
//   2. VirtualAllocFromApp(PAGE_READWRITE) + VirtualProtectFromApp(PAGE_EXECUTE_READWRITE)
//   3. Fallback to 0 (managed RegisterIR interpreter)
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <math.h>
#include <stdint.h>
#include <string.h>
#include <limits.h>
#include "JitBridge.h"

#if defined(_M_ARM)
static_assert(sizeof(Thumb2Context) == 64, "Thumb2Context must be 64 bytes on ARM32");
#endif

namespace {

enum ChunkKind { CHUNK_NONE = 0, CHUNK_MAPPING = 1, CHUNK_VIRTUAL = 2 };

struct ChunkInfo {
    void* base;
    size_t size;
    ChunkKind kind;
    HANDLE mapping;
};

static const int kMaxChunks = 128;
static ChunkInfo g_chunks[kMaxChunks] = {};
static volatile LONG g_exec_mode = -1;
static CRITICAL_SECTION g_lock;
static INIT_ONCE g_lock_once = INIT_ONCE_STATIC_INIT;

static BOOL CALLBACK InitLock(PINIT_ONCE, PVOID, PVOID*) {
    InitializeCriticalSectionEx(&g_lock, 0, 0);
    return TRUE;
}

static void EnsureLock() {
    InitOnceExecuteOnce(&g_lock_once, InitLock, nullptr, nullptr);
}

static void* AllocMapping(size_t size, HANDLE* out_map) {
    HANDLE m = CreateFileMappingFromApp(
        INVALID_HANDLE_VALUE, nullptr, PAGE_EXECUTE_READWRITE, (ULONG64)size, nullptr);
    if (!m) return nullptr;
    void* p = MapViewOfFileFromApp(
        m, FILE_MAP_READ | FILE_MAP_WRITE | FILE_MAP_EXECUTE, 0, size);
    if (!p) {
        CloseHandle(m);
        return nullptr;
    }
    *out_map = m;
    return p;
}

static void* AllocVirtual(size_t size, bool want_exec, bool* got_exec) {
    void* p = VirtualAllocFromApp(nullptr, size, MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE);
    *got_exec = false;
    if (!p) return nullptr;
    if (want_exec) {
        ULONG old_prot = 0;
        *got_exec = (VirtualProtectFromApp(p, size, PAGE_EXECUTE_READWRITE, &old_prot) != FALSE);
    }
    return p;
}

// ---------- Bump arena inside RWX chunks (reduces syscall count) ----------
static uint8_t* g_arena_cur = nullptr;
static uint8_t* g_arena_end = nullptr;
static const size_t kArenaChunkSize = 256 * 1024;

// ---------- Java-exact math helpers (called directly from emitted Thumb-2) ----------

static int32_t h_idiv(int32_t a, int32_t b, Thumb2Context* ctx) {
    if (b == 0) {
        ctx->exception_flag = 2;
        return 0;
    }
    if (a == INT32_MIN && b == -1) return INT32_MIN;
    return a / b;
}

static int32_t h_irem(int32_t a, int32_t b, Thumb2Context* ctx) {
    if (b == 0) {
        ctx->exception_flag = 2;
        return 0;
    }
    if (a == INT32_MIN && b == -1) return 0;
    return a % b;
}

static void h_lmul(Thumb2Context* ctx, int32_t dst, int32_t a, int32_t b) {
    ctx->lr[dst] = ctx->lr[a] * ctx->lr[b];
}

static void h_ldiv(Thumb2Context* ctx, int32_t dst, int32_t a, int32_t b) {
    int64_t bv = ctx->lr[b];
    if (bv == 0) {
        ctx->exception_flag = 2;
        return;
    }
    int64_t av = ctx->lr[a];
    if (av == INT64_MIN && bv == -1) {
        ctx->lr[dst] = INT64_MIN;
        return;
    }
    ctx->lr[dst] = av / bv;
}

static void h_lrem(Thumb2Context* ctx, int32_t dst, int32_t a, int32_t b) {
    int64_t bv = ctx->lr[b];
    if (bv == 0) {
        ctx->exception_flag = 2;
        return;
    }
    int64_t av = ctx->lr[a];
    if (av == INT64_MIN && bv == -1) {
        ctx->lr[dst] = 0;
        return;
    }
    ctx->lr[dst] = av % bv;
}

static void h_lshl(Thumb2Context* ctx, int32_t dst, int32_t a, int32_t s) {
    ctx->lr[dst] = (int64_t)((uint64_t)ctx->lr[a] << (s & 63));
}

static void h_lshr(Thumb2Context* ctx, int32_t dst, int32_t a, int32_t s) {
    ctx->lr[dst] = ctx->lr[a] >> (s & 63);
}

static void h_lushr(Thumb2Context* ctx, int32_t dst, int32_t a, int32_t s) {
    ctx->lr[dst] = (int64_t)((uint64_t)ctx->lr[a] >> (s & 63));
}

static int32_t h_lcmp(Thumb2Context* ctx, int32_t a, int32_t b) {
    int64_t x = ctx->lr[a], y = ctx->lr[b];
    return x < y ? -1 : (x == y ? 0 : 1);
}

static void h_fadd(Thumb2Context* ctx, int32_t dst, int32_t a, int32_t b) { ctx->fr[dst] = ctx->fr[a] + ctx->fr[b]; }
static void h_fsub(Thumb2Context* ctx, int32_t dst, int32_t a, int32_t b) { ctx->fr[dst] = ctx->fr[a] - ctx->fr[b]; }
static void h_fmul(Thumb2Context* ctx, int32_t dst, int32_t a, int32_t b) { ctx->fr[dst] = ctx->fr[a] * ctx->fr[b]; }
static void h_fdiv(Thumb2Context* ctx, int32_t dst, int32_t a, int32_t b) { ctx->fr[dst] = ctx->fr[a] / ctx->fr[b]; }
static void h_frem(Thumb2Context* ctx, int32_t dst, int32_t a, int32_t b) { ctx->fr[dst] = fmodf(ctx->fr[a], ctx->fr[b]); }

static void h_dadd(Thumb2Context* ctx, int32_t dst, int32_t a, int32_t b) { ctx->dr[dst] = ctx->dr[a] + ctx->dr[b]; }
static void h_dsub(Thumb2Context* ctx, int32_t dst, int32_t a, int32_t b) { ctx->dr[dst] = ctx->dr[a] - ctx->dr[b]; }
static void h_dmul(Thumb2Context* ctx, int32_t dst, int32_t a, int32_t b) { ctx->dr[dst] = ctx->dr[a] * ctx->dr[b]; }
static void h_ddiv(Thumb2Context* ctx, int32_t dst, int32_t a, int32_t b) { ctx->dr[dst] = ctx->dr[a] / ctx->dr[b]; }
static void h_drem(Thumb2Context* ctx, int32_t dst, int32_t a, int32_t b) { ctx->dr[dst] = fmod(ctx->dr[a], ctx->dr[b]); }

static void h_i2f(Thumb2Context* ctx, int32_t dst, int32_t val) { ctx->fr[dst] = (float)val; }
static void h_i2d(Thumb2Context* ctx, int32_t dst, int32_t val) { ctx->dr[dst] = (double)val; }
static void h_l2f(Thumb2Context* ctx, int32_t dst, int32_t src) { ctx->fr[dst] = (float)ctx->lr[src]; }
static void h_l2d(Thumb2Context* ctx, int32_t dst, int32_t src) { ctx->dr[dst] = (double)ctx->lr[src]; }

static int32_t h_f2i(Thumb2Context* ctx, int32_t src) {
    float v = ctx->fr[src];
    if (isnan(v)) return 0;
    if (v >= (float)INT32_MAX) return INT32_MAX;
    if (v <= (float)INT32_MIN) return INT32_MIN;
    return (int32_t)v;
}

static void h_f2l(Thumb2Context* ctx, int32_t dst, int32_t src) {
    float v = ctx->fr[src];
    if (isnan(v)) { ctx->lr[dst] = 0; return; }
    if (v >= 9223372036854775808.0f) { ctx->lr[dst] = INT64_MAX; return; }
    if (v <= -9223372036854775808.0f) { ctx->lr[dst] = INT64_MIN; return; }
    ctx->lr[dst] = (int64_t)v;
}

static void h_f2d(Thumb2Context* ctx, int32_t dst, int32_t src) { ctx->dr[dst] = (double)ctx->fr[src]; }

static int32_t h_d2i(Thumb2Context* ctx, int32_t src) {
    double v = ctx->dr[src];
    if (isnan(v)) return 0;
    if (v >= (double)INT32_MAX) return INT32_MAX;
    if (v <= (double)INT32_MIN) return INT32_MIN;
    return (int32_t)v;
}

static void h_d2l(Thumb2Context* ctx, int32_t dst, int32_t src) {
    double v = ctx->dr[src];
    if (isnan(v)) { ctx->lr[dst] = 0; return; }
    if (v >= 9223372036854775808.0) { ctx->lr[dst] = INT64_MAX; return; }
    if (v <= -9223372036854775808.0) { ctx->lr[dst] = INT64_MIN; return; }
    ctx->lr[dst] = (int64_t)v;
}

static void h_d2f(Thumb2Context* ctx, int32_t dst, int32_t src) { ctx->fr[dst] = (float)ctx->dr[src]; }

static int32_t h_fcmpl(Thumb2Context* ctx, int32_t a, int32_t b) {
    float x = ctx->fr[a], y = ctx->fr[b];
    if (isnan(x) || isnan(y)) return -1;
    return x < y ? -1 : (x == y ? 0 : 1);
}

static int32_t h_fcmpg(Thumb2Context* ctx, int32_t a, int32_t b) {
    float x = ctx->fr[a], y = ctx->fr[b];
    if (isnan(x) || isnan(y)) return 1;
    return x < y ? -1 : (x == y ? 0 : 1);
}

static int32_t h_dcmpl(Thumb2Context* ctx, int32_t a, int32_t b) {
    double x = ctx->dr[a], y = ctx->dr[b];
    if (isnan(x) || isnan(y)) return -1;
    return x < y ? -1 : (x == y ? 0 : 1);
}

static int32_t h_dcmpg(Thumb2Context* ctx, int32_t a, int32_t b) {
    double x = ctx->dr[a], y = ctx->dr[b];
    if (isnan(x) || isnan(y)) return 1;
    return x < y ? -1 : (x == y ? 0 : 1);
}

static void* g_helpers[48] = {
    (void*)&h_idiv, (void*)&h_irem,
    (void*)&h_lmul, (void*)&h_ldiv, (void*)&h_lrem,
    (void*)&h_lshl, (void*)&h_lshr, (void*)&h_lushr, (void*)&h_lcmp,
    (void*)&h_fadd, (void*)&h_fsub, (void*)&h_fmul, (void*)&h_fdiv, (void*)&h_frem,
    (void*)&h_dadd, (void*)&h_dsub, (void*)&h_dmul, (void*)&h_ddiv, (void*)&h_drem,
    (void*)&h_i2f, (void*)&h_i2d, (void*)&h_l2f, (void*)&h_l2d,
    (void*)&h_f2i, (void*)&h_f2l, (void*)&h_f2d,
    (void*)&h_d2i, (void*)&h_d2l, (void*)&h_d2f,
    (void*)&h_fcmpl, (void*)&h_fcmpg, (void*)&h_dcmpl, (void*)&h_dcmpg,
    nullptr, nullptr, nullptr, nullptr, nullptr,
    nullptr, nullptr, nullptr, nullptr, nullptr,
    nullptr, nullptr, nullptr, nullptr, nullptr
};

} // namespace

JB_API int32_t jb_probe_exec_memory(void) {
    LONG m = InterlockedCompareExchange(&g_exec_mode, -1, -1);
    if (m >= 0) return (int32_t)m;

    const size_t probe_size = 64 * 1024;
    HANDLE hm = nullptr;
    void* p = AllocMapping(probe_size, &hm);
    int32_t mode = 0;
    if (p) {
        UnmapViewOfFile(p);
        CloseHandle(hm);
        mode = 1;
    } else {
        bool ex = false;
        p = AllocVirtual(probe_size, true, &ex);
        if (p) VirtualFree(p, 0, MEM_RELEASE);
        mode = ex ? 2 : 0;
    }
    InterlockedExchange(&g_exec_mode, mode);
    return mode;
}

JB_API void* jb_alloc_exec(size_t size) {
    if (size == 0) return nullptr;
    int32_t mode = jb_probe_exec_memory();
    if (mode == 0) return nullptr;

    ChunkInfo ci = { nullptr, size, CHUNK_NONE, nullptr };
    if (mode == 1) {
        ci.base = AllocMapping(size, &ci.mapping);
        ci.kind = CHUNK_MAPPING;
    }
    if (!ci.base && mode == 2) {
        bool ex = false;
        ci.base = AllocVirtual(size, true, &ex);
        if (ci.base && ex) {
            ci.kind = CHUNK_VIRTUAL;
        } else if (ci.base) {
            VirtualFree(ci.base, 0, MEM_RELEASE);
            ci.base = nullptr;
        }
    }
    if (!ci.base) return nullptr;

    EnsureLock();
    EnterCriticalSection(&g_lock);
    for (int i = 0; i < kMaxChunks; ++i) {
        if (g_chunks[i].base == nullptr) {
            g_chunks[i] = ci;
            break;
        }
    }
    LeaveCriticalSection(&g_lock);
    return ci.base;
}

JB_API void jb_free_exec(void* ptr) {
    if (!ptr) return;
    EnsureLock();
    ChunkInfo ci = { nullptr, 0, CHUNK_NONE, nullptr };
    EnterCriticalSection(&g_lock);
    for (int i = 0; i < kMaxChunks; ++i) {
        if (g_chunks[i].base == ptr) {
            ci = g_chunks[i];
            g_chunks[i] = {};
            break;
        }
    }
    LeaveCriticalSection(&g_lock);
    if (ci.kind == CHUNK_MAPPING) {
        UnmapViewOfFile(ci.base);
        if (ci.mapping) CloseHandle(ci.mapping);
    } else if (ci.kind == CHUNK_VIRTUAL) {
        VirtualFree(ci.base, 0, MEM_RELEASE);
    }
}

JB_API void* jb_upload_code(const uint8_t* bytes, size_t size) {
    if (!bytes || size == 0) return nullptr;
    size_t aligned = (size + 7u) & ~7u;
    EnsureLock();
    EnterCriticalSection(&g_lock);
    uint8_t* dst = nullptr;
    if (g_arena_cur && (size_t)(g_arena_end - g_arena_cur) >= aligned) {
        dst = g_arena_cur;
        g_arena_cur += aligned;
    }
    LeaveCriticalSection(&g_lock);

    if (!dst) {
        size_t chunk_sz = aligned > kArenaChunkSize ? aligned : kArenaChunkSize;
        uint8_t* chunk = (uint8_t*)jb_alloc_exec(chunk_sz);
        if (!chunk) return nullptr;
        EnterCriticalSection(&g_lock);
        dst = chunk;
        g_arena_cur = chunk + aligned;
        g_arena_end = chunk + chunk_sz;
        LeaveCriticalSection(&g_lock);
    }

    memcpy(dst, bytes, size);
    FlushInstructionCache(GetCurrentProcess(), dst, size);
    return dst;
}

JB_API void** jb_get_helpers(void) {
    return g_helpers;
}

JB_API void jb_set_managed_callbacks(
    void* fn_aload, void* fn_astore, void* fn_arraylen,
    void* fn_newarray, void* fn_anewarray, void* fn_checkcast,
    void* fn_instanceof, void* fn_getstatic, void* fn_putstatic,
    void* fn_getfield, void* fn_putfield, void* fn_invoke,
    void* fn_objcmp, void* fn_objmov, void* fn_consto) {
    g_helpers[33] = fn_aload;
    g_helpers[34] = fn_astore;
    g_helpers[35] = fn_arraylen;
    g_helpers[36] = fn_newarray;
    g_helpers[37] = fn_anewarray;
    g_helpers[38] = fn_checkcast;
    g_helpers[39] = fn_instanceof;
    g_helpers[40] = fn_getstatic;
    g_helpers[41] = fn_putstatic;
    g_helpers[42] = fn_getfield;
    g_helpers[43] = fn_putfield;
    g_helpers[44] = fn_invoke;
    g_helpers[45] = fn_objcmp;
    g_helpers[46] = fn_objmov;
    g_helpers[47] = fn_consto;
}

JB_API int32_t jb_call_thumb2(void* entry, Thumb2Context* ctx) {
#if defined(_M_ARM)
    if (!entry || !ctx) return -1;
    typedef int32_t (*EntryFn)(Thumb2Context*);
    uintptr_t addr = ((uintptr_t)entry) | 1u; // Thumb state interworking bit
    return ((EntryFn)addr)(ctx);
#else
    (void)entry; (void)ctx;
    return -1;
#endif
}

JB_API int32_t jb_selftest_thumb2(void) {
#if defined(_M_ARM)
    // movs r0, #42 (0x202A); bx lr (0x4770)
    static const uint8_t code[4] = { 0x2A, 0x20, 0x70, 0x47 };
    void* p = jb_upload_code(code, sizeof(code));
    if (!p) return -2;
    typedef int32_t (*Fn)(void);
    return ((Fn)(((uintptr_t)p) | 1u))();
#else
    return -1;
#endif
}
