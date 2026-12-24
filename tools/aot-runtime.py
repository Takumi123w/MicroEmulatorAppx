#!/usr/bin/env python3
"""
AOT-compiles CLDC system classes in rt.jar into pure, reflection-free C# 7.3
so system classes execute natively without the bytecode interpreter loop and
the app needs no rt.jar at runtime (safe for UWP / .NET Native ARM).

Generates two files:
  - SystemClassesAot.g.cs: AOT implementations of all 225 bytecode methods + inline caches.
  - SystemClasses.g.cs: RegisterSystemClasses(ClassTable) building all 28 JClass
    definitions (fields, statics, supers, interfaces, methods) directly in memory.

Usage:
    python3 tools/aot-runtime.py [input_rt.jar] [output_aot.cs] [output_registration.cs]
"""
import os
import re
import struct
import sys
import zipfile


def cs_str(s: str) -> str:
    out = ['"']
    for ch in s:
        o = ord(ch)
        if ch == '\\':
            out.append('\\\\')
        elif ch == '"':
            out.append('\\"')
        elif ch == '\n':
            out.append('\\n')
        elif ch == '\r':
            out.append('\\r')
        elif ch == '\t':
            out.append('\\t')
        elif ch == '\0':
            out.append('\\0')
        elif 32 <= o < 127:
            out.append(ch)
        else:
            out.append(f'\\u{o:04x}')
    out.append('"')
    return ''.join(out)


def cs_float(val: float) -> str:
    import math
    if math.isnan(val):
        return 'float.NaN'
    if math.isinf(val):
        return 'float.PositiveInfinity' if val > 0 else 'float.NegativeInfinity'
    return f'{val!r}f'


def cs_double(val: float) -> str:
    import math
    if math.isnan(val):
        return 'double.NaN'
    if math.isinf(val):
        return 'double.PositiveInfinity' if val > 0 else 'double.NegativeInfinity'
    return f'{val!r}d'


def parse_desc(desc: str):
    # Returns (param_descs, ret_desc)
    assert desc[0] == '('
    i = 1
    params = []
    while desc[i] != ')':
        start = i
        while desc[i] == '[':
            i += 1
        if desc[i] == 'L':
            i = desc.index(';', i) + 1
        else:
            i += 1
        params.append(desc[start:i])
    return params, desc[i + 1:]


def safe_ident(s: str) -> str:
    return re.sub(r'[^A-Za-z0-9_]', '_', s)


def parse_cp(data: bytes):
    off = 8
    cp_count = struct.unpack_from('>H', data, off)[0]
    off += 2
    cp = [None] * cp_count
    tags = [0] * cp_count
    i = 1
    while i < cp_count:
        tag = data[off]
        off += 1
        tags[i] = tag
        if tag == 1:  # Utf8
            ln = struct.unpack_from('>H', data, off)[0]
            off += 2
            cp[i] = data[off:off + ln].decode('utf-8', 'replace')
            off += ln
        elif tag == 3:  # Integer
            cp[i] = struct.unpack_from('>i', data, off)[0]
            off += 4
        elif tag == 4:  # Float
            cp[i] = struct.unpack_from('>f', data, off)[0]
            off += 4
        elif tag == 5:  # Long
            cp[i] = struct.unpack_from('>q', data, off)[0]
            off += 8
            i += 1
        elif tag == 6:  # Double
            cp[i] = struct.unpack_from('>d', data, off)[0]
            off += 8
            i += 1
        elif tag in (7, 8, 16, 19, 20):  # Class, String, MethodType, Module, Package
            cp[i] = struct.unpack_from('>H', data, off)[0]
            off += 2
        elif tag in (9, 10, 11, 12):  # Fieldref, Methodref, InterfaceMethodref, NameAndType
            cp[i] = struct.unpack_from('>HH', data, off)
            off += 4
        elif tag == 15:  # MethodHandle
            off += 3
        elif tag in (17, 18):  # Dynamic, InvokeDynamic
            off += 4
        else:
            raise ValueError(f'Unknown CP tag {tag}')
        i += 1
    return cp, tags, off


def parse_class(data: bytes):
    cp, tags, off = parse_cp(data)
    acc, this_idx, super_idx = struct.unpack_from('>HHH', data, off)
    off += 6
    this_name = cp[cp[this_idx]]
    if_c = struct.unpack_from('>H', data, off)[0]
    off += 2 + if_c * 2
    f_c = struct.unpack_from('>H', data, off)[0]
    off += 2
    for _ in range(f_c):
        off += 6
        a_c = struct.unpack_from('>H', data, off)[0]
        off += 2
        for _ in range(a_c):
            off += 6 + struct.unpack_from('>I', data, off + 2)[0]
    m_c = struct.unpack_from('>H', data, off)[0]
    off += 2
    methods = []
    for _ in range(m_c):
        m_acc, m_name_idx, m_desc_idx, a_c = struct.unpack_from('>HHHH', data, off)
        off += 8
        m_name = cp[m_name_idx]
        m_desc = cp[m_desc_idx]
        code_info = None
        for _ in range(a_c):
            aname = cp[struct.unpack_from('>H', data, off)[0]]
            ln = struct.unpack_from('>I', data, off + 2)[0]
            off += 6
            if aname == 'Code':
                max_stack, max_locals, clen = struct.unpack_from('>HHI', data, off)
                code = data[off + 8:off + 8 + clen]
                eh_off = off + 8 + clen
                eh_len = struct.unpack_from('>H', data, eh_off)[0]
                eh_off += 2
                handlers = []
                for _ in range(eh_len):
                    s_pc, e_pc, h_pc, c_idx = struct.unpack_from('>HHHH', data, eh_off)
                    eh_off += 8
                    c_name = cp[cp[c_idx]] if c_idx != 0 else None
                    handlers.append((s_pc, e_pc, h_pc, c_name))
                code_info = (max_stack, max_locals, code, handlers)
            off += ln
        if code_info is not None:
            methods.append({
                'owner': this_name,
                'name': m_name,
                'desc': m_desc,
                'is_static': bool(m_acc & 0x0008),
                'is_sync': bool(m_acc & 0x0020),
                'max_stack': code_info[0],
                'max_locals': code_info[1],
                'code': code_info[2],
                'handlers': code_info[3],
            })
    return this_name, cp, tags, methods


def ref_parts(cp, idx):
    c_idx, nat_idx = cp[idx]
    owner = cp[cp[c_idx]]
    n_idx, d_idx = cp[nat_idx]
    return owner, cp[n_idx], cp[d_idx]


def emit_ldc(cp, tags, idx):
    t = tags[idx]
    if t == 3:
        return f'Slots.MakeInt({cp[idx]})'
    if t == 4:
        return f'Slots.MakeFloat({cs_float(cp[idx])})'
    if t == 5:
        return f'Slots.MakeLong({cp[idx]}L)'
    if t == 6:
        return f'Slots.MakeDouble({cs_double(cp[idx])})'
    if t == 8:
        return f'Slots.MakeObj({cs_str(cp[cp[idx]])})'
    if t == 7:
        cname = cp[cp[idx]]
        return f'Slots.MakeObj(JClassObj.Of({cs_str(cname)}, false))'
    raise ValueError(f'Unsupported LDC tag {t}')


def from_obj_expr(expr: str, desc: str) -> str:
    if desc in ('I', 'Z', 'B', 'S', 'C'):
        return f'Slots.MakeInt(Vm.AsInt({expr}))'
    if desc == 'J':
        return f'Slots.MakeLong(Vm.AsLong({expr}))'
    if desc == 'F':
        return f'Slots.MakeFloat(Vm.AsFloat({expr}))'
    if desc == 'D':
        return f'Slots.MakeDouble(Vm.AsDouble({expr}))'
    return f'Slots.MakeObj({expr})'


def emit_method(method_id: int, cp, tags, m, field_map, member_map, class_map):
    def get_fid(fo, fn, fd):
        key = (fo, fn, fd)
        if key not in field_map:
            field_map[key] = len(field_map)
        return field_map[key]

    def get_mid(co, cn, cd):
        key = (co, cn, cd)
        if key not in member_map:
            member_map[key] = len(member_map)
        return member_map[key]

    def get_cid(co):
        if co not in class_map:
            class_map[co] = len(class_map)
        return class_map[co]

    owner = m['owner']
    name = m['name']
    desc = m['desc']
    code = m['code']
    clen = len(code)
    max_stack = max(m['max_stack'], 2) + 2
    handlers = m['handlers']
    is_static = m['is_static']
    is_sync = m['is_sync']

    # First pass: decode instruction boundaries and collect branch/handler targets.
    pc = 0
    pcs = []
    targets = set()
    needs_cache = False
    for s_pc, e_pc, h_pc, _ in handlers:
        targets.add(h_pc)

    lens = {
        0x10: 2, 0x11: 3, 0x12: 2, 0x13: 3, 0x14: 3,
        0x15: 2, 0x16: 2, 0x17: 2, 0x18: 2, 0x19: 2,
        0x36: 2, 0x37: 2, 0x38: 2, 0x39: 2, 0x3a: 2,
        0x84: 3,
        0x99: 3, 0x9a: 3, 0x9b: 3, 0x9c: 3, 0x9d: 3, 0x9e: 3,
        0x9f: 3, 0xa0: 3, 0xa1: 3, 0xa2: 3, 0xa3: 3, 0xa4: 3,
        0xa5: 3, 0xa6: 3, 0xa7: 3, 0xa8: 3, 0xa9: 2,
        0xb2: 3, 0xb3: 3, 0xb4: 3, 0xb5: 3,
        0xb6: 3, 0xb7: 3, 0xb8: 3, 0xb9: 5,
        0xbb: 3, 0xbc: 2, 0xbd: 3, 0xc0: 3, 0xc1: 3,
        0xc6: 3, 0xc7: 3, 0xc8: 5,
    }
    while pc < clen:
        op = code[pc]
        pcs.append(pc)
        if op in (0xb2, 0xb3, 0xb4, 0xb5, 0xb6, 0xb7, 0xb8, 0xb9, 0xbb, 0xc0, 0xc1):
            needs_cache = True
        if op in (0x99, 0x9a, 0x9b, 0x9c, 0x9d, 0x9e,
                  0x9f, 0xa0, 0xa1, 0xa2, 0xa3, 0xa4,
                  0xa5, 0xa6, 0xa7, 0xc6, 0xc7):
            rel = struct.unpack_from('>h', code, pc + 1)[0]
            targets.add(pc + rel)
        elif op == 0xc8:
            rel = struct.unpack_from('>i', code, pc + 1)[0]
            targets.add(pc + rel)
        pc += lens.get(op, 1)

    lines = []
    fn_name = f'M_{method_id}_{safe_ident(owner)}_{safe_ident(name)}'
    lines.append(f'        // {owner}.{name}{desc}')
    lines.append(f'        private static object {fn_name}(Vm vm, Slot[] l)')
    lines.append('        {')
    if needs_cache:
        lines.append('            AotCache ac = AotSystemClasses.GetCache(vm);')
    lines.append(f'            Slot[] s = Exec.RentStack({max_stack});')
    lines.append('            int sp = 0;')
    if handlers:
        lines.append('            int aotPc = 0;')
    if is_sync:
        sync_expr = (f'(object)JClassObj.Of({cs_str(owner)}, false)'
                     if is_static else 'Slots.Obj(l[0])')
        lines.append(f'            object syncObj = {sync_expr};')
        lines.append('            if (syncObj != null) { Monitors.Enter(syncObj); Vm.MonitorDepth++; }')
    lines.append('            try')
    lines.append('            {')

    if handlers:
        lines.append('                while (true)')
        lines.append('                {')
        lines.append('                    try')
        lines.append('                    {')
        lines.append('                        switch (aotPc)')
        lines.append('                        {')
        lines.append('                            case 0: break;')
        for h_pc in sorted(set(h[2] for h in handlers)):
            lines.append(f'                            case {h_pc}: goto L_{h_pc};')
        lines.append('                        }')
        ind = '                        '
    else:
        ind = '                '

    def emit(stmt: str):
        lines.append(ind + stmt)

    def emit_invoke(op: int, c_owner: str, c_name: str, c_desc: str, is_static_call: bool):
        params, ret = parse_desc(c_desc)
        nargs = len(params)
        mid = get_mid(c_owner, c_name, c_desc)
        if nargs == 0:
            emit('object[] args = Exec.EmptyArgs;')
        else:
            emit(f'object[] args = Exec.RentArgs({nargs});')
            for ai in range(nargs - 1, -1, -1):
                emit(f'args[{ai}] = Slots.Obj(s[--sp]);')
        if is_static_call:
            emit(f'object r = AotRt.InvStatic(vm, ac.Members[{mid}], args);')
        else:
            emit('object recv = Slots.Obj(s[--sp]);')
            if op == 183:
                emit(f'object r = AotRt.InvSpecial(vm, ac.Members[{mid}], s, sp, l, recv, args);')
            else:
                emit(f'object r = AotRt.InvVirtual(vm, {op}, ac.Members[{mid}], recv, args);')
        if nargs > 0:
            emit('Exec.ReturnArgs(args);')
        if ret != 'V':
            emit(f's[sp++] = {from_obj_expr("r", ret)};')

    for pc in pcs:
        if pc in targets:
            lines.append(f'{ind[:-4]}L_{pc}:')
        op = code[pc]
        if handlers:
            # Keep aotPc updated before instructions that can throw.
            if op in (0x2e, 0x2f, 0x30, 0x31, 0x32, 0x33, 0x34, 0x35,
                      0x4f, 0x50, 0x51, 0x52, 0x53, 0x54, 0x55, 0x56,
                      0x6c, 0x6d, 0x70, 0x71,
                      0xb2, 0xb3, 0xb4, 0xb5,
                      0xb6, 0xb7, 0xb8, 0xb9,
                      0xbb, 0xbc, 0xbd, 0xbe, 0xbf, 0xc0, 0xc2, 0xc3):
                emit(f'aotPc = {pc};')

        # Constants
        if op == 0x00:
            pass
        elif op == 0x01:
            emit('s[sp++] = Slots.MakeObj(null);')
        elif 0x02 <= op <= 0x08:
            emit(f's[sp++] = Slots.MakeInt({op - 3});')
        elif op in (0x09, 0x0a):
            emit(f's[sp++] = Slots.MakeLong({op - 9}L);')
        elif op in (0x0b, 0x0c, 0x0d):
            emit(f's[sp++] = Slots.MakeFloat({op - 11}.0f);')
        elif op in (0x0e, 0x0f):
            emit(f's[sp++] = Slots.MakeDouble({op - 14}.0d);')
        elif op == 0x10:
            v = struct.unpack_from('>b', code, pc + 1)[0]
            emit(f's[sp++] = Slots.MakeInt({v});')
        elif op == 0x11:
            v = struct.unpack_from('>h', code, pc + 1)[0]
            emit(f's[sp++] = Slots.MakeInt({v});')
        elif op == 0x12:
            emit(f's[sp++] = {emit_ldc(cp, tags, code[pc + 1])};')
        elif op in (0x13, 0x14):
            emit(f's[sp++] = {emit_ldc(cp, tags, struct.unpack_from(">H", code, pc + 1)[0])};')
        # Loads
        elif 0x15 <= op <= 0x19:
            emit(f's[sp++] = l[{code[pc + 1]}];')
        elif 0x1a <= op <= 0x1d:
            emit(f's[sp++] = l[{op - 0x1a}];')
        elif 0x1e <= op <= 0x21:
            emit(f's[sp++] = l[{op - 0x1e}];')
        elif 0x22 <= op <= 0x25:
            emit(f's[sp++] = l[{op - 0x22}];')
        elif 0x26 <= op <= 0x29:
            emit(f's[sp++] = l[{op - 0x26}];')
        elif 0x2a <= op <= 0x2d:
            emit(f's[sp++] = l[{op - 0x2a}];')
        # Array loads
        elif op == 0x2e:
            emit('{ int i = Slots.Int(s[--sp]); var a = (int[])Slots.Obj(s[--sp]); s[sp++] = Slots.MakeInt(a[i]); }')
        elif op == 0x2f:
            emit('{ int i = Slots.Int(s[--sp]); var a = (long[])Slots.Obj(s[--sp]); s[sp++] = Slots.MakeLong(a[i]); }')
        elif op == 0x30:
            emit('{ int i = Slots.Int(s[--sp]); var a = (float[])Slots.Obj(s[--sp]); s[sp++] = Slots.MakeFloat(a[i]); }')
        elif op == 0x31:
            emit('{ int i = Slots.Int(s[--sp]); var a = (double[])Slots.Obj(s[--sp]); s[sp++] = Slots.MakeDouble(a[i]); }')
        elif op == 0x32:
            emit('{ int i = Slots.Int(s[--sp]); var a = (object[])Slots.Obj(s[--sp]); s[sp++] = Slots.MakeObj(a[i]); }')
        elif op == 0x33:
            emit('{ int i = Slots.Int(s[--sp]); var a = (byte[])Slots.Obj(s[--sp]); s[sp++] = Slots.MakeInt((sbyte)a[i]); }')
        elif op == 0x34:
            emit('{ int i = Slots.Int(s[--sp]); var a = (char[])Slots.Obj(s[--sp]); s[sp++] = Slots.MakeInt(a[i]); }')
        elif op == 0x35:
            emit('{ int i = Slots.Int(s[--sp]); var a = (short[])Slots.Obj(s[--sp]); s[sp++] = Slots.MakeInt(a[i]); }')
        # Stores
        elif 0x36 <= op <= 0x3a:
            emit(f'l[{code[pc + 1]}] = s[--sp];')
        elif 0x3b <= op <= 0x3e:
            emit(f'l[{op - 0x3b}] = s[--sp];')
        elif 0x3f <= op <= 0x42:
            emit(f'l[{op - 0x3f}] = s[--sp];')
        elif 0x43 <= op <= 0x46:
            emit(f'l[{op - 0x43}] = s[--sp];')
        elif 0x47 <= op <= 0x4a:
            emit(f'l[{op - 0x47}] = s[--sp];')
        elif 0x4b <= op <= 0x4e:
            emit(f'l[{op - 0x4b}] = s[--sp];')
        # Array stores
        elif op == 0x4f:
            emit('{ int v = Slots.Int(s[--sp]); int i = Slots.Int(s[--sp]); ((int[])Slots.Obj(s[--sp]))[i] = v; }')
        elif op == 0x50:
            emit('{ long v = Slots.Long(s[--sp]); int i = Slots.Int(s[--sp]); ((long[])Slots.Obj(s[--sp]))[i] = v; }')
        elif op == 0x51:
            emit('{ float v = Slots.Float(s[--sp]); int i = Slots.Int(s[--sp]); ((float[])Slots.Obj(s[--sp]))[i] = v; }')
        elif op == 0x52:
            emit('{ double v = Slots.Double(s[--sp]); int i = Slots.Int(s[--sp]); ((double[])Slots.Obj(s[--sp]))[i] = v; }')
        elif op == 0x53:
            emit('{ object v = Slots.Obj(s[--sp]); int i = Slots.Int(s[--sp]); ((object[])Slots.Obj(s[--sp]))[i] = v; }')
        elif op == 0x54:
            emit('{ int v = Slots.Int(s[--sp]); int i = Slots.Int(s[--sp]); ((byte[])Slots.Obj(s[--sp]))[i] = (byte)v; }')
        elif op == 0x55:
            emit('{ int v = Slots.Int(s[--sp]); int i = Slots.Int(s[--sp]); ((char[])Slots.Obj(s[--sp]))[i] = (char)v; }')
        elif op == 0x56:
            emit('{ int v = Slots.Int(s[--sp]); int i = Slots.Int(s[--sp]); ((short[])Slots.Obj(s[--sp]))[i] = (short)v; }')
        # Stack ops
        elif op == 0x57:
            emit('sp--;')
        elif op == 0x58:
            emit('{ var t = s[--sp].T; if (t != Slots.TLong && t != Slots.TDouble) sp--; }')
        elif op == 0x59:
            emit('{ s[sp] = s[sp - 1]; sp++; }')
        elif op == 0x5a:
            emit('{ var v1 = s[sp - 1]; var v2 = s[sp - 2]; s[sp - 2] = v1; s[sp - 1] = v2; s[sp] = v1; sp++; }')
        elif op == 0x5b:
            emit('{ var v1 = s[sp - 1]; var v2 = s[sp - 2]; var v3 = s[sp - 3]; s[sp - 3] = v1; s[sp - 2] = v3; s[sp - 1] = v2; s[sp] = v1; sp++; }')
        elif op == 0x5c:
            emit('{ var v1 = s[sp - 1]; if (v1.T == Slots.TLong || v1.T == Slots.TDouble) { s[sp] = v1; sp++; } else { s[sp] = s[sp - 2]; s[sp + 1] = v1; sp += 2; } }')
        elif op == 0x5f:
            emit('{ var v = s[sp - 1]; s[sp - 1] = s[sp - 2]; s[sp - 2] = v; }')
        # Arithmetic
        elif op == 0x60:
            emit('{ int b = Slots.Int(s[--sp]); int a = Slots.Int(s[--sp]); s[sp++] = Slots.MakeInt(unchecked(a + b)); }')
        elif op == 0x61:
            emit('{ long b = Slots.Long(s[--sp]); long a = Slots.Long(s[--sp]); s[sp++] = Slots.MakeLong(unchecked(a + b)); }')
        elif op == 0x62:
            emit('{ float b = Slots.Float(s[--sp]); float a = Slots.Float(s[--sp]); s[sp++] = Slots.MakeFloat(a + b); }')
        elif op == 0x63:
            emit('{ double b = Slots.Double(s[--sp]); double a = Slots.Double(s[--sp]); s[sp++] = Slots.MakeDouble(a + b); }')
        elif op == 0x64:
            emit('{ int b = Slots.Int(s[--sp]); int a = Slots.Int(s[--sp]); s[sp++] = Slots.MakeInt(unchecked(a - b)); }')
        elif op == 0x65:
            emit('{ long b = Slots.Long(s[--sp]); long a = Slots.Long(s[--sp]); s[sp++] = Slots.MakeLong(unchecked(a - b)); }')
        elif op == 0x66:
            emit('{ float b = Slots.Float(s[--sp]); float a = Slots.Float(s[--sp]); s[sp++] = Slots.MakeFloat(a - b); }')
        elif op == 0x67:
            emit('{ double b = Slots.Double(s[--sp]); double a = Slots.Double(s[--sp]); s[sp++] = Slots.MakeDouble(a - b); }')
        elif op == 0x68:
            emit('{ int b = Slots.Int(s[--sp]); int a = Slots.Int(s[--sp]); s[sp++] = Slots.MakeInt(unchecked(a * b)); }')
        elif op == 0x69:
            emit('{ long b = Slots.Long(s[--sp]); long a = Slots.Long(s[--sp]); s[sp++] = Slots.MakeLong(unchecked(a * b)); }')
        elif op == 0x6a:
            emit('{ float b = Slots.Float(s[--sp]); float a = Slots.Float(s[--sp]); s[sp++] = Slots.MakeFloat(a * b); }')
        elif op == 0x6b:
            emit('{ double b = Slots.Double(s[--sp]); double a = Slots.Double(s[--sp]); s[sp++] = Slots.MakeDouble(a * b); }')
        elif op == 0x6c:
            emit('{ int b = Slots.Int(s[--sp]); int a = Slots.Int(s[--sp]); s[sp++] = Slots.MakeInt(AotRt.IntDiv(a, b)); }')
        elif op == 0x6d:
            emit('{ long b = Slots.Long(s[--sp]); long a = Slots.Long(s[--sp]); s[sp++] = Slots.MakeLong(AotRt.LongDiv(a, b)); }')
        elif op == 0x6e:
            emit('{ float b = Slots.Float(s[--sp]); float a = Slots.Float(s[--sp]); s[sp++] = Slots.MakeFloat(a / b); }')
        elif op == 0x6f:
            emit('{ double b = Slots.Double(s[--sp]); double a = Slots.Double(s[--sp]); s[sp++] = Slots.MakeDouble(a / b); }')
        elif op == 0x70:
            emit('{ int b = Slots.Int(s[--sp]); int a = Slots.Int(s[--sp]); s[sp++] = Slots.MakeInt(AotRt.IntRem(a, b)); }')
        elif op == 0x71:
            emit('{ long b = Slots.Long(s[--sp]); long a = Slots.Long(s[--sp]); s[sp++] = Slots.MakeLong(AotRt.LongRem(a, b)); }')
        elif op == 0x72:
            emit('{ float b = Slots.Float(s[--sp]); float a = Slots.Float(s[--sp]); s[sp++] = Slots.MakeFloat(a % b); }')
        elif op == 0x73:
            emit('{ double b = Slots.Double(s[--sp]); double a = Slots.Double(s[--sp]); s[sp++] = Slots.MakeDouble(a % b); }')
        elif op == 0x74:
            emit('s[sp - 1] = Slots.MakeInt(unchecked(-Slots.Int(s[sp - 1])));')
        elif op == 0x75:
            emit('s[sp - 1] = Slots.MakeLong(unchecked(-Slots.Long(s[sp - 1])));')
        elif op == 0x76:
            emit('s[sp - 1] = Slots.MakeFloat(-Slots.Float(s[sp - 1]));')
        elif op == 0x77:
            emit('s[sp - 1] = Slots.MakeDouble(-Slots.Double(s[sp - 1]));')
        # Shifts & bitwise
        elif op == 0x78:
            emit('{ int b = Slots.Int(s[--sp]); int a = Slots.Int(s[--sp]); s[sp++] = Slots.MakeInt(a << (b & 31)); }')
        elif op == 0x79:
            emit('{ int b = Slots.Int(s[--sp]); long a = Slots.Long(s[--sp]); s[sp++] = Slots.MakeLong(a << (b & 63)); }')
        elif op == 0x7a:
            emit('{ int b = Slots.Int(s[--sp]); int a = Slots.Int(s[--sp]); s[sp++] = Slots.MakeInt(a >> (b & 31)); }')
        elif op == 0x7b:
            emit('{ int b = Slots.Int(s[--sp]); long a = Slots.Long(s[--sp]); s[sp++] = Slots.MakeLong(a >> (b & 63)); }')
        elif op == 0x7c:
            emit('{ int b = Slots.Int(s[--sp]); int a = Slots.Int(s[--sp]); s[sp++] = Slots.MakeInt((int)((uint)a >> (b & 31))); }')
        elif op == 0x7d:
            emit('{ int b = Slots.Int(s[--sp]); long a = Slots.Long(s[--sp]); s[sp++] = Slots.MakeLong((long)((ulong)a >> (b & 63))); }')
        elif op == 0x7e:
            emit('{ int b = Slots.Int(s[--sp]); int a = Slots.Int(s[--sp]); s[sp++] = Slots.MakeInt(a & b); }')
        elif op == 0x7f:
            emit('{ long b = Slots.Long(s[--sp]); long a = Slots.Long(s[--sp]); s[sp++] = Slots.MakeLong(a & b); }')
        elif op == 0x80:
            emit('{ int b = Slots.Int(s[--sp]); int a = Slots.Int(s[--sp]); s[sp++] = Slots.MakeInt(a | b); }')
        elif op == 0x81:
            emit('{ long b = Slots.Long(s[--sp]); long a = Slots.Long(s[--sp]); s[sp++] = Slots.MakeLong(a | b); }')
        elif op == 0x82:
            emit('{ int b = Slots.Int(s[--sp]); int a = Slots.Int(s[--sp]); s[sp++] = Slots.MakeInt(a ^ b); }')
        elif op == 0x83:
            emit('{ long b = Slots.Long(s[--sp]); long a = Slots.Long(s[--sp]); s[sp++] = Slots.MakeLong(a ^ b); }')
        elif op == 0x84:
            idx = code[pc + 1]
            inc = struct.unpack_from('>b', code, pc + 2)[0]
            emit(f'l[{idx}] = Slots.MakeInt(unchecked(Slots.Int(l[{idx}]) + ({inc})));')
        # Conversions
        elif op == 0x85:
            emit('s[sp - 1] = Slots.MakeLong(Slots.Int(s[sp - 1]));')
        elif op == 0x86:
            emit('s[sp - 1] = Slots.MakeFloat(Slots.Int(s[sp - 1]));')
        elif op == 0x87:
            emit('s[sp - 1] = Slots.MakeDouble(Slots.Int(s[sp - 1]));')
        elif op == 0x88:
            emit('s[sp - 1] = Slots.MakeInt((int)Slots.Long(s[sp - 1]));')
        elif op == 0x89:
            emit('s[sp - 1] = Slots.MakeFloat(Slots.Long(s[sp - 1]));')
        elif op == 0x8a:
            emit('s[sp - 1] = Slots.MakeDouble(Slots.Long(s[sp - 1]));')
        elif op == 0x8b:
            emit('s[sp - 1] = Slots.MakeInt(float.IsNaN(Slots.Float(s[sp - 1])) ? 0 : (Slots.Float(s[sp - 1]) >= int.MaxValue ? int.MaxValue : (Slots.Float(s[sp - 1]) <= int.MinValue ? int.MinValue : (int)Slots.Float(s[sp - 1]))));')
        elif op == 0x8d:
            emit('s[sp - 1] = Slots.MakeDouble(Slots.Float(s[sp - 1]));')
        elif op == 0x8e:
            emit('s[sp - 1] = Slots.MakeInt(double.IsNaN(Slots.Double(s[sp - 1])) ? 0 : (Slots.Double(s[sp - 1]) >= int.MaxValue ? int.MaxValue : (Slots.Double(s[sp - 1]) <= int.MinValue ? int.MinValue : (int)Slots.Double(s[sp - 1]))));')
        elif op == 0x90:
            emit('s[sp - 1] = Slots.MakeFloat((float)Slots.Double(s[sp - 1]));')
        elif op == 0x91:
            emit('s[sp - 1] = Slots.MakeInt((sbyte)(byte)Slots.Int(s[sp - 1]));')
        elif op == 0x92:
            emit('s[sp - 1] = Slots.MakeInt((char)Slots.Int(s[sp - 1]));')
        elif op == 0x93:
            emit('s[sp - 1] = Slots.MakeInt((short)Slots.Int(s[sp - 1]));')
        # Comparisons
        elif op == 0x94:
            emit('{ long b = Slots.Long(s[--sp]); long a = Slots.Long(s[--sp]); s[sp++] = Slots.MakeInt(Exec.CompareLongFromJit(a, b)); }')
        elif op in (0x95, 0x96):
            nan_r = -1 if op == 0x95 else 1
            emit(f'{{ float b = Slots.Float(s[--sp]); float a = Slots.Float(s[--sp]); s[sp++] = Slots.MakeInt(Exec.CompareFloatFromJit(a, b, {nan_r})); }}')
        elif op in (0x97, 0x98):
            nan_r = -1 if op == 0x97 else 1
            emit(f'{{ double b = Slots.Double(s[--sp]); double a = Slots.Double(s[--sp]); s[sp++] = Slots.MakeInt(AotRt.CmpDouble(a, b, {nan_r})); }}')
        # Branches
        elif 0x99 <= op <= 0x9e:
            rel = struct.unpack_from('>h', code, pc + 1)[0]
            cmp_op = ['==', '!=', '<', '>=', '>', '<='][op - 0x99]
            emit(f'if (Slots.Int(s[--sp]) {cmp_op} 0) goto L_{pc + rel};')
        elif 0x9f <= op <= 0xa4:
            rel = struct.unpack_from('>h', code, pc + 1)[0]
            cmp_op = ['==', '!=', '<', '>=', '>', '<='][op - 0x9f]
            emit(f'{{ int b = Slots.Int(s[--sp]); int a = Slots.Int(s[--sp]); if (a {cmp_op} b) goto L_{pc + rel}; }}')
        elif op in (0xa5, 0xa6):
            rel = struct.unpack_from('>h', code, pc + 1)[0]
            cmp_op = 'ReferenceEquals' if op == 0xa5 else '!ReferenceEquals'
            emit(f'{{ object b = Slots.Obj(s[--sp]); object a = Slots.Obj(s[--sp]); if ({cmp_op}(a, b)) goto L_{pc + rel}; }}')
        elif op == 0xa7:
            rel = struct.unpack_from('>h', code, pc + 1)[0]
            emit(f'goto L_{pc + rel};')
        elif op == 0xc8:
            rel = struct.unpack_from('>i', code, pc + 1)[0]
            emit(f'goto L_{pc + rel};')
        elif op in (0xc6, 0xc7):
            rel = struct.unpack_from('>h', code, pc + 1)[0]
            cond = '== null' if op == 0xc6 else '!= null'
            emit(f'if (Slots.Obj(s[--sp]) {cond}) goto L_{pc + rel};')
        # Returns
        elif op in (0xac, 0xad, 0xae, 0xaf, 0xb0):
            emit('return Slots.Obj(s[--sp]);')
        elif op == 0xb1:
            emit('return null;')
        # Fields
        elif op == 0xb2:
            fo, fn, fd = ref_parts(cp, struct.unpack_from('>H', code, pc + 1)[0])
            fid = get_fid(fo, fn, fd)
            emit(f's[sp++] = {from_obj_expr(f"Exec.GetStaticFromJit(vm, ac.Fields[{fid}])", fd)};')
        elif op == 0xb3:
            fo, fn, fd = ref_parts(cp, struct.unpack_from('>H', code, pc + 1)[0])
            fid = get_fid(fo, fn, fd)
            emit(f'Exec.PutStaticFromJit(vm, ac.Fields[{fid}], Slots.Obj(s[--sp]));')
        elif op == 0xb4:
            fo, fn, fd = ref_parts(cp, struct.unpack_from('>H', code, pc + 1)[0])
            fid = get_fid(fo, fn, fd)
            emit(f's[sp - 1] = {from_obj_expr(f"Exec.GetFieldFromJit(vm, ac.Fields[{fid}], Slots.Obj(s[sp - 1]))", fd)};')
        elif op == 0xb5:
            fo, fn, fd = ref_parts(cp, struct.unpack_from('>H', code, pc + 1)[0])
            fid = get_fid(fo, fn, fd)
            emit(f'{{ object v = Slots.Obj(s[--sp]); object o = Slots.Obj(s[--sp]); Exec.PutFieldFromJit(vm, ac.Fields[{fid}], o, v); }}')
        # Invokes
        elif op in (0xb6, 0xb7, 0xb8, 0xb9):
            co, cn, cd = ref_parts(cp, struct.unpack_from('>H', code, pc + 1)[0])
            emit('{')
            emit_invoke(op, co, cn, cd, op == 0xb8)
            emit('}')
        # Objects & arrays
        elif op == 0xbb:
            co = cp[cp[struct.unpack_from('>H', code, pc + 1)[0]]]
            cid = get_cid(co)
            emit(f's[sp++] = Slots.MakeObj(AotRt.NewObj(vm, ac, {cid}));')
        elif op == 0xbc:
            emit(f's[sp - 1] = Slots.MakeObj(Exec.NewPrimArrayFromJit({code[pc + 1]}, Slots.Int(s[sp - 1])));')
        elif op == 0xbd:
            emit('s[sp - 1] = Slots.MakeObj(Exec.NewObjectArrayFromJit(Slots.Int(s[sp - 1])));')
        elif op == 0xbe:
            emit('s[sp - 1] = Slots.MakeInt(AotRt.ArrayLen(Slots.Obj(s[sp - 1])));')
        elif op == 0xbf:
            emit('{ object exObj = Slots.Obj(s[--sp]); if (exObj == null) throw new JavaThrow(new JThrowable("java/lang/NullPointerException", "athrow")); throw new JavaThrow(exObj); }')
        elif op == 0xc0:
            co = cp[cp[struct.unpack_from('>H', code, pc + 1)[0]]]
            cid = get_cid(co)
            emit(f's[sp - 1] = Slots.MakeObj(AotRt.CheckCast(vm, ac, {cid}, Slots.Obj(s[sp - 1])));')
        elif op == 0xc1:
            co = cp[cp[struct.unpack_from('>H', code, pc + 1)[0]]]
            cid = get_cid(co)
            emit(f's[sp - 1] = Slots.MakeInt(AotRt.IsInstance(vm, ac, {cid}, Slots.Obj(s[sp - 1])));')
        # Monitors
        elif op == 0xc2:
            emit('{ object mo = Slots.Obj(s[--sp]); if (mo == null) throw new JavaThrow(new JThrowable("java/lang/NullPointerException", "monitorenter")); Monitors.Enter(mo); Vm.MonitorDepth++; }')
        elif op == 0xc3:
            emit('{ object mo = Slots.Obj(s[--sp]); if (mo == null) throw new JavaThrow(new JThrowable("java/lang/NullPointerException", "monitorexit")); Vm.MonitorDepth--; Monitors.Exit(mo); }')
        else:
            raise ValueError(f'Unsupported opcode 0x{op:02x} at {owner}.{name}{desc}+{pc}')

    if handlers:
        lines.append('                    }')
        lines.append('                    catch (Exception ex)')
        lines.append('                    {')
        lines.append('                        if (ex is VmStoppedException) throw;')
        lines.append('                        object exObj = AotRt.WrapException(ex);')
        for s_pc, e_pc, h_pc, c_name in handlers:
            cond = f'aotPc >= {s_pc} && aotPc < {e_pc}'
            if c_name:
                cond += f' && vm.IsInstance(exObj, {cs_str(c_name)})'
            lines.append(f'                        if ({cond}) {{ s[0] = Slots.MakeObj(exObj); sp = 1; aotPc = {h_pc}; continue; }}')
        lines.append('                        throw;')
        lines.append('                    }')
        lines.append('                }')

    lines.append('            }')
    lines.append('            finally')
    lines.append('            {')
    if is_sync:
        lines.append('                if (syncObj != null) { Vm.MonitorDepth--; Monitors.Exit(syncObj); }')
    lines.append('                Exec.ReturnStack(s, sp);')
    lines.append('            }')
    lines.append('        }')
    return fn_name, '\n'.join(lines)


def cs_const(cp, tags, idx):
    """Raw C# value for a ConstantValue attribute (unboxed, unlike emit_ldc)."""
    t = tags[idx]
    if t == 3:
        return str(cp[idx])
    if t == 4:
        return cs_float(cp[idx])
    if t == 5:
        return f'{cp[idx]}L'
    if t == 6:
        return cs_double(cp[idx])
    if t == 8:
        return cs_str(cp[cp[idx]])
    raise ValueError(f'Unsupported ConstantValue tag {t}')


def default_value(desc):
    if desc == 'J':
        return '0L'
    if desc == 'F':
        return '0f'
    if desc == 'D':
        return '0d'
    if desc[0] in ('L', '['):
        return 'null'
    return '0'


def parse_class_meta(data: bytes):
    cp, tags, off = parse_cp(data)
    acc, this_idx, super_idx = struct.unpack_from('>HHH', data, off)
    off += 6
    name = cp[cp[this_idx]]
    super_name = cp[cp[super_idx]] if super_idx != 0 else None
    ni = struct.unpack_from('>H', data, off)[0]
    off += 2
    interfaces = [cp[cp[struct.unpack_from('>H', data, off + 2 * k)[0]]] for k in range(ni)]
    off += 2 * ni
    nf = struct.unpack_from('>H', data, off)[0]
    off += 2
    inst_fields = []
    static_fields = []
    for _ in range(nf):
        f_acc, fn_idx, fd_idx = struct.unpack_from('>HHH', data, off)
        off += 6
        fname, fdesc = cp[fn_idx], cp[fd_idx]
        cv = None
        na = struct.unpack_from('>H', data, off)[0]
        off += 2
        for _ in range(na):
            aname = cp[struct.unpack_from('>H', data, off)[0]]
            ln = struct.unpack_from('>I', data, off + 2)[0]
            ab = data[off + 6:off + 6 + ln]
            off += 6 + ln
            if aname == 'ConstantValue':
                cv = cs_const(cp, tags, (ab[0] << 8) | ab[1])
        if f_acc & 0x0008:
            static_fields.append((fname, fdesc, cv if cv is not None else default_value(fdesc)))
        else:
            inst_fields.append((fname, fdesc))
    nm = struct.unpack_from('>H', data, off)[0]
    off += 2
    methods = []
    for _ in range(nm):
        m_acc, mn_idx, md_idx, a_c = struct.unpack_from('>HHHH', data, off)
        off += 8
        max_stack, max_locals, has_code = 0, 0, False
        for _ in range(a_c):
            aname = cp[struct.unpack_from('>H', data, off)[0]]
            ln = struct.unpack_from('>I', data, off + 2)[0]
            if aname == 'Code':
                max_stack, max_locals = struct.unpack_from('>HH', data, off + 6)
                has_code = True
            off += 6 + ln
        methods.append((cp[mn_idx], cp[md_idx], bool(m_acc & 0x0008), bool(m_acc & 0x0020),
                        max_stack, max_locals, has_code))
    return {
        'name': name,
        'super': super_name,
        'interfaces': interfaces,
        'is_interface': bool(acc & 0x0200),
        'is_abstract': bool(acc & 0x0400),
        'is_enum': bool(acc & 0x4000),
        'inst_fields': inst_fields,
        'static_fields': static_fields,
        'methods': methods,
    }


def generate_registration(rt_jar: str, out_cs: str):
    """Emit RegisterSystemClasses(ClassTable) with all 28 JClass definitions in memory."""
    z = zipfile.ZipFile(rt_jar)
    classes = [parse_class_meta(z.read(n)) for n in sorted(z.namelist()) if n.endswith('.class')]
    nmethods = sum(len(c['methods']) for c in classes)

    out = []
    out.append('// <auto-generated>')
    out.append('// Generated by tools/aot-runtime.py from uwp-template/Runtime/rt.jar.')
    out.append(f'// In-memory CLDC system classes: {len(classes)} classes, {nmethods} AOT methods.')
    out.append('// Replaces the embedded rt.jar so the UWP app never opens a jar for system classes.')
    out.append('// Do not edit by hand; run tools/build-runtime.sh to regenerate.')
    out.append('// </auto-generated>')
    out.append('using System;')
    out.append('')
    out.append('namespace MicroEmu.Interp')
    out.append('{')
    out.append('    public static partial class AotSystemClasses')
    out.append('    {')
    out.append('        private static readonly byte[] EmptyCode = new byte[0];')
    out.append('')
    out.append('        private static JClass DefineSystemClass(ClassTable table, string name, string superName,')
    out.append('            bool isInterface, bool isAbstract, bool isEnum, string[] interfaces,')
    out.append('            string[][] instFields, object[] staticValues, string[] staticNames, string[] staticDescs)')
    out.append('        {')
    out.append('            var c = new JClass(name)')
    out.append('            {')
    out.append('                SuperName = superName,')
    out.append('                IsInterface = isInterface,')
    out.append('                IsAbstract = isAbstract,')
    out.append('                IsEnum = isEnum,')
    out.append('            };')
    out.append('            for (int i = 0; i < interfaces.Length; i++) c.Interfaces.Add(interfaces[i]);')
    out.append('            for (int i = 0; i < instFields.Length; i++) c.InstFields.Add(instFields[i]);')
    out.append('            for (int i = 0; i < staticNames.Length; i++)')
    out.append('            {')
    out.append('                string tk = staticNames[i] + ":" + staticDescs[i];')
    out.append('                object val = staticValues[i];')
    out.append('                c.Statics[staticNames[i]] = val;')
    out.append('                c.TypedStatics[tk] = val;')
    out.append('                c.StaticSlotMap[tk] = i;')
    out.append('            }')
    out.append('            if (staticValues.Length > 0) c.StaticSlots = staticValues;')
    out.append('            table.Add(c);')
    out.append('            return c;')
    out.append('        }')
    out.append('')
    out.append('        private static void AddAotMethod(JClass c, string name, string desc, bool isStatic, bool isSync,')
    out.append('            int maxStack, int maxLocals, bool hasCode)')
    out.append('        {')
    out.append('            string key = c.Name + "." + name + desc;')
    out.append('            Func<Vm, Slot[], object> fn = AotNativeRt.Lookup(key);')
    out.append('            if (fn == null) Methods.TryGetValue(key, out fn);')
    out.append('            var m = new JMethod')
    out.append('            {')
    out.append('                Owner = c,')
    out.append('                Name = name,')
    out.append('                Desc = desc,')
    out.append('                IsStatic = isStatic,')
    out.append('                IsSynchronized = isSync,')
    out.append('                MaxStack = maxStack,')
    out.append('                MaxLocals = maxLocals,')
    out.append('                Params = ClassParser.ParamDescs(desc),')
    out.append('                Ret = desc.Substring(desc.IndexOf(\')\') + 1),')
    out.append('                Code = hasCode ? EmptyCode : null, // Non-null so Vm.FindMethod sees it; AotCompiled is used instead.')
    out.append('                JitState = -1,')
    out.append('                AotCompiled = fn,')
    out.append('            };')
    out.append('            c.Methods.Add(m);')
    out.append('        }')
    out.append('')
    out.append('        // Populates the 28 CLDC system classes directly into a ClassTable, in the same')
    out.append('        // order as rt.jar used to be layered under the MIDlet jar.')
    out.append('        public static void RegisterSystemClasses(ClassTable table)')
    out.append('        {')
    out.append('            if (table == null) return;')
    for c in classes:
        out.append('            {')
        out.append(f'                // {c["name"]}')
        sup = cs_str(c['super']) if c['super'] else 'null'
        ifs = ', '.join(cs_str(i) for i in c['interfaces'])
        inst = ', '.join('new string[] { ' + ', '.join(cs_str(x) for x in f) + ' }' for f in c['inst_fields'])
        svals = ', '.join(f[2] for f in c['static_fields'])
        snames = ', '.join(cs_str(f[0]) for f in c['static_fields'])
        sdescs = ', '.join(cs_str(f[1]) for f in c['static_fields'])
        flags = ', '.join('true' if c[k] else 'false' for k in ('is_interface', 'is_abstract', 'is_enum'))
        out.append(f'                var c = DefineSystemClass(table, {cs_str(c["name"])}, {sup},')
        out.append(f'                    {flags}, new string[] {{ {ifs} }},')
        out.append(f'                    new string[][] {{ {inst} }},')
        out.append(f'                    new object[] {{ {svals} }},')
        out.append(f'                    new string[] {{ {snames} }},')
        out.append(f'                    new string[] {{ {sdescs} }});')
        for mn, md, ms, msy, mst, mlo, mhc in c['methods']:
            out.append(f'                AddAotMethod(c, {cs_str(mn)}, {cs_str(md)}, '
                       + ('true' if ms else 'false') + ', ' + ('true' if msy else 'false')
                       + f', {mst}, {mlo}, ' + ('true' if mhc else 'false') + ');')
        out.append('            }')
    out.append('            table.ResolveSupers();')
    out.append('        }')
    out.append('    }')
    out.append('}')
    out.append('')
    with open(out_cs, 'w', encoding='utf-8') as f:
        f.write('\n'.join(out))
    print(f'Registered {len(classes)} classes, {nmethods} AOT methods -> {out_cs}')


def main():
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    rt_jar = sys.argv[1] if len(sys.argv) > 1 else os.path.join(root, 'uwp-template', 'Runtime', 'rt.jar')
    out_cs = sys.argv[2] if len(sys.argv) > 2 else os.path.join(root, 'uwp-template', 'Interp', 'SystemClassesAot.g.cs')
    reg_cs = sys.argv[3] if len(sys.argv) > 3 else os.path.join(os.path.dirname(out_cs), 'SystemClasses.g.cs')

    generate_registration(rt_jar, reg_cs)

    z = zipfile.ZipFile(rt_jar)
    all_entries = []
    all_methods_code = []
    field_map = {}
    member_map = {}
    class_map = {}
    mid = 0
    for name in sorted(z.namelist()):
        if not name.endswith('.class'):
            continue
        _, cp, tags, methods = parse_class(z.read(name))
        for m in methods:
            mid += 1
            fn_name, code = emit_method(mid, cp, tags, m, field_map, member_map, class_map)
            key = f'{m["owner"]}.{m["name"]}{m["desc"]}'
            all_entries.append((key, fn_name))
            all_methods_code.append(code)

    out = []
    out.append('// <auto-generated>')
    out.append('// Generated by tools/aot-runtime.py from uwp-template/Runtime/rt.jar.')
    out.append(f'// AOT-compiled system methods: {len(all_entries)}')
    out.append(f'// Inline-cached refs: {len(field_map)} fields, {len(member_map)} members, {len(class_map)} classes')
    out.append('// Do not edit by hand; run tools/build-runtime.sh to regenerate.')
    out.append('// </auto-generated>')
    out.append('using System;')
    out.append('using System.Collections.Generic;')
    out.append('')
    out.append('namespace MicroEmu.Interp')
    out.append('{')
    out.append('    public static partial class AotSystemClasses')
    out.append('    {')
    out.append('        private static readonly Dictionary<string, Func<Vm, Slot[], object>> Methods =')
    out.append('            new Dictionary<string, Func<Vm, Slot[], object>>(StringComparer.Ordinal)')
    out.append('        {')
    for key, fn_name in all_entries:
        out.append(f'            {{ {cs_str(key)}, {fn_name} }},')
    out.append('        };')
    out.append('')
    out.append('        private static AotCache CreateCache()')
    out.append('        {')
    out.append('            var fields = new Exec.FieldRef[]')
    out.append('            {')
    for (fo, fn, fd), _ in sorted(field_map.items(), key=lambda kv: kv[1]):
        out.append(f'                new Exec.FieldRef {{ Owner = {cs_str(fo)}, Name = {cs_str(fn)}, Desc = {cs_str(fd)} }},')
    out.append('            };')
    out.append('            var members = new Exec.MemberRef[]')
    out.append('            {')
    for (co, cn, cd), _ in sorted(member_map.items(), key=lambda kv: kv[1]):
        out.append(f'                new Exec.MemberRef {{ Owner = {cs_str(co)}, Name = {cs_str(cn)}, Desc = {cs_str(cd)} }},')
    out.append('            };')
    out.append('            var classNames = new string[]')
    out.append('            {')
    for co, _ in sorted(class_map.items(), key=lambda kv: kv[1]):
        out.append(f'                {cs_str(co)},')
    out.append('            };')
    out.append('            return new AotCache(fields, members, classNames);')
    out.append('        }')
    out.append('')
    out.extend(all_methods_code)
    out.append('    }')
    out.append('}')
    out.append('')

    with open(out_cs, 'w', encoding='utf-8') as f:
        f.write('\n'.join(out))
    print(f'AOT-compiled {len(all_entries)} methods from {rt_jar} -> {out_cs}')


if __name__ == '__main__':
    main()
