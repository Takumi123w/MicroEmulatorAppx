#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdint.h>
#include "JitBridge.h"

namespace {

enum ChunkKind { CHUNK_NONE = 0, CHUNK_MAPPING = 1, CHUNK_VIRTUAL = 2 };

struct ChunkInfo {
    void* base;
    size_t size;
    ChunkKind kind;
    HANDLE mapping;
};

static const int kMaxChunks = 32;
static ChunkInfo g_chunks[kMaxChunks] = {};
static volatile LONG g_exec_mode = -1; // -1 unknown, 0 none, 1 mapping, 2 VirtualProtectFromApp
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

// RegisterIR opcodes matching uwp-template/Interp/Jit.cs (pure int/branch subset).
enum RegOp : uint8_t {
    R_NOP = 0,
    R_MOV_I = 1,
    R_CONST_I = 6,
    R_IADD = 11, R_ISUB = 12, R_IMUL = 13, R_IDIV = 14, R_IREM = 15,
    R_IAND = 16, R_IOR = 17, R_IXOR = 18, R_ISHL = 19, R_ISHR = 20, R_IUSHR = 21,
    R_IADDC = 22, R_ISUBC = 23, R_IMULC = 24, R_IANDC = 25, R_ISHLC = 26, R_ISHRC = 27, R_IUSHRC = 28,
    R_IINC = 29, R_IINC_GOTO = 30,
    R_INEG = 52,
    R_I2B = 68, R_I2C = 69, R_I2S = 70,
    R_GOTO = 97,
    R_IFZ_BASE = 98,
    R_IFICMP_BASE = 104,
    R_IFICMPC_BASE = 110,
    R_RET_I = 122,
    R_RET_V = 127,
    R_CHKSTOP = 133
};

} // namespace

JB_API int32_t jit_probe_exec_memory(void) {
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

JB_API void* jit_alloc_exec(size_t size) {
    if (size == 0) return nullptr;
    int32_t mode = jit_probe_exec_memory();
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

JB_API void jit_free_exec(void* ptr) {
    if (!ptr) return;
    EnsureLock();
    ChunkInfo ci = { nullptr, 0, CHUNK_NONE, nullptr };
    EnterCriticalSection(&g_lock);
    for (int i = 0; i < kMaxChunks; ++i) {
        if (g_chunks[i].base == ptr) {
            ci = g_chunks[i];
            g_chunks[i].base = nullptr;
            g_chunks[i].mapping = nullptr;
            g_chunks[i].size = 0;
            g_chunks[i].kind = CHUNK_NONE;
            break;
        }
    }
    LeaveCriticalSection(&g_lock);
    if (!ci.base) return;
    if (ci.kind == CHUNK_MAPPING) {
        UnmapViewOfFile(ci.base);
        CloseHandle(ci.mapping);
    } else if (ci.kind == CHUNK_VIRTUAL) {
        VirtualFree(ci.base, 0, MEM_RELEASE);
    }
}

JB_API void jit_flush_icache(void* ptr, size_t size) {
    FlushInstructionCache(GetCurrentProcess(), ptr, size);
}

JB_API int32_t jit_test_thumb2_exec(void) {
#if defined(_M_ARM)
    void* mem = jit_alloc_exec(64 * 1024);
    if (!mem) return -1;
    // Thumb-2 machine code:
    //   movs r0, #42  (0x202A)
    //   bx   lr       (0x4770)
    uint16_t* code = (uint16_t*)mem;
    code[0] = 0x202A;
    code[1] = 0x4770;
    jit_flush_icache(mem, 4);
    typedef int32_t (*ThumbFn)(void);
    ThumbFn fn = (ThumbFn)((uintptr_t)mem | 1u);
    int32_t res = fn();
    jit_free_exec(mem);
    return res;
#else
    return -2; // Not ARM32
#endif
}

JB_API int32_t jit_exec_int_ir(
    const NativeIrInsn* code,
    int32_t count,
    int32_t* ir,
    int32_t ir_len,
    int32_t* out_ret,
    int32_t* step_budget)
{
    if (!code || count <= 0 || !ir || ir_len <= 0 || !out_ret) return 0;
    int32_t budget = step_budget ? *step_budget : 0x7FFFFFFF;
    int32_t ip = 0;

    while ((uint32_t)ip < (uint32_t)count) {
        const NativeIrInsn& insn = code[ip];
        switch (insn.Op) {
            case R_NOP: ip++; continue;
            case R_CHKSTOP:
                if (--budget <= 0) {
                    if (step_budget) *step_budget = 0;
                    return 0; // yield back to managed VM for stop check
                }
                ip++; continue;
            case R_MOV_I: ir[insn.D] = ir[insn.A]; ip++; continue;
            case R_CONST_I: ir[insn.D] = insn.Imm; ip++; continue;
            case R_IADD: ir[insn.D] = (int32_t)((uint32_t)ir[insn.A] + (uint32_t)ir[insn.B]); ip++; continue;
            case R_ISUB: ir[insn.D] = (int32_t)((uint32_t)ir[insn.A] - (uint32_t)ir[insn.B]); ip++; continue;
            case R_IMUL: ir[insn.D] = (int32_t)((uint32_t)ir[insn.A] * (uint32_t)ir[insn.B]); ip++; continue;
            case R_IDIV:
                if (ir[insn.B] == 0) return 0;
                if (ir[insn.A] == (int32_t)0x80000000 && ir[insn.B] == -1) ir[insn.D] = ir[insn.A];
                else ir[insn.D] = ir[insn.A] / ir[insn.B];
                ip++; continue;
            case R_IREM:
                if (ir[insn.B] == 0) return 0;
                if (ir[insn.A] == (int32_t)0x80000000 && ir[insn.B] == -1) ir[insn.D] = 0;
                else ir[insn.D] = ir[insn.A] % ir[insn.B];
                ip++; continue;
            case R_IAND: ir[insn.D] = ir[insn.A] & ir[insn.B]; ip++; continue;
            case R_IOR: ir[insn.D] = ir[insn.A] | ir[insn.B]; ip++; continue;
            case R_IXOR: ir[insn.D] = ir[insn.A] ^ ir[insn.B]; ip++; continue;
            case R_ISHL: ir[insn.D] = (int32_t)((uint32_t)ir[insn.A] << (ir[insn.B] & 31)); ip++; continue;
            case R_ISHR: ir[insn.D] = ir[insn.A] >> (ir[insn.B] & 31); ip++; continue;
            case R_IUSHR: ir[insn.D] = (int32_t)((uint32_t)ir[insn.A] >> (ir[insn.B] & 31)); ip++; continue;
            case R_IADDC: ir[insn.D] = (int32_t)((uint32_t)ir[insn.A] + (uint32_t)insn.Imm); ip++; continue;
            case R_ISUBC: ir[insn.D] = (int32_t)((uint32_t)ir[insn.A] - (uint32_t)insn.Imm); ip++; continue;
            case R_IMULC: ir[insn.D] = (int32_t)((uint32_t)ir[insn.A] * (uint32_t)insn.Imm); ip++; continue;
            case R_IANDC: ir[insn.D] = ir[insn.A] & insn.Imm; ip++; continue;
            case R_ISHLC: ir[insn.D] = (int32_t)((uint32_t)ir[insn.A] << (insn.Imm & 31)); ip++; continue;
            case R_ISHRC: ir[insn.D] = ir[insn.A] >> (insn.Imm & 31); ip++; continue;
            case R_IUSHRC: ir[insn.D] = (int32_t)((uint32_t)ir[insn.A] >> (insn.Imm & 31)); ip++; continue;
            case R_IINC: ir[insn.D] = (int32_t)((uint32_t)ir[insn.D] + (uint32_t)insn.Imm); ip++; continue;
            case R_IINC_GOTO:
                ir[insn.D] = (int32_t)((uint32_t)ir[insn.D] + (uint32_t)insn.A);
                ip = insn.Imm;
                continue;
            case R_INEG: ir[insn.D] = (int32_t)(0u - (uint32_t)ir[insn.A]); ip++; continue;
            case R_I2B: ir[insn.D] = (int32_t)(int8_t)ir[insn.A]; ip++; continue;
            case R_I2C: ir[insn.D] = (int32_t)(uint16_t)ir[insn.A]; ip++; continue;
            case R_I2S: ir[insn.D] = (int32_t)(int16_t)ir[insn.A]; ip++; continue;
            case R_GOTO: ip = insn.Imm; continue;
            case R_IFZ_BASE:     ip = (ir[insn.A] == 0) ? insn.Imm : ip + 1; continue;
            case R_IFZ_BASE + 1: ip = (ir[insn.A] != 0) ? insn.Imm : ip + 1; continue;
            case R_IFZ_BASE + 2: ip = (ir[insn.A] < 0) ? insn.Imm : ip + 1; continue;
            case R_IFZ_BASE + 3: ip = (ir[insn.A] >= 0) ? insn.Imm : ip + 1; continue;
            case R_IFZ_BASE + 4: ip = (ir[insn.A] > 0) ? insn.Imm : ip + 1; continue;
            case R_IFZ_BASE + 5: ip = (ir[insn.A] <= 0) ? insn.Imm : ip + 1; continue;
            case R_IFICMP_BASE:     ip = (ir[insn.A] == ir[insn.B]) ? insn.Imm : ip + 1; continue;
            case R_IFICMP_BASE + 1: ip = (ir[insn.A] != ir[insn.B]) ? insn.Imm : ip + 1; continue;
            case R_IFICMP_BASE + 2: ip = (ir[insn.A] < ir[insn.B]) ? insn.Imm : ip + 1; continue;
            case R_IFICMP_BASE + 3: ip = (ir[insn.A] >= ir[insn.B]) ? insn.Imm : ip + 1; continue;
            case R_IFICMP_BASE + 4: ip = (ir[insn.A] > ir[insn.B]) ? insn.Imm : ip + 1; continue;
            case R_IFICMP_BASE + 5: ip = (ir[insn.A] <= ir[insn.B]) ? insn.Imm : ip + 1; continue;
            case R_IFICMPC_BASE:     ip = (ir[insn.A] == insn.Imm2) ? insn.Imm : ip + 1; continue;
            case R_IFICMPC_BASE + 1: ip = (ir[insn.A] != insn.Imm2) ? insn.Imm : ip + 1; continue;
            case R_IFICMPC_BASE + 2: ip = (ir[insn.A] < insn.Imm2) ? insn.Imm : ip + 1; continue;
            case R_IFICMPC_BASE + 3: ip = (ir[insn.A] >= insn.Imm2) ? insn.Imm : ip + 1; continue;
            case R_IFICMPC_BASE + 4: ip = (ir[insn.A] > insn.Imm2) ? insn.Imm : ip + 1; continue;
            case R_IFICMPC_BASE + 5: ip = (ir[insn.A] <= insn.Imm2) ? insn.Imm : ip + 1; continue;
            case R_RET_I:
                *out_ret = ir[insn.A];
                if (step_budget) *step_budget = budget;
                return 1;
            case R_RET_V:
                *out_ret = 0;
                if (step_budget) *step_budget = budget;
                return 1;
            default:
                return 0;
        }
    }
    return 0;
}
