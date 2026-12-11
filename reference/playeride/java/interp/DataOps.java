package interp;

import interp.Model.*;

/** Data opcodes: constants, locals, arrays, stack, arithmetic, conversions, compares (no branches). */
final class DataOps {

    private DataOps() {}

    /** Executes one opcode in 0..152 (except control flow). Advances f.pc. */
    static void step(Frame f, int op) {
        Object[] s = f.stack;
        Object[] l = f.locals;
        byte[] c = f.code;
        int pc = f.pc;
        switch (op) {
            case 0: f.pc++; return;
            case 1: f.push(null); f.pc++; return;
            case 2: case 3: case 4: case 5: case 6: case 7: case 8:
                f.push(op - 3); f.pc++; return;
            case 9: case 10: f.push((long) (op - 9)); f.pc++; return;
            case 11: case 12: case 13: f.push((float) (op - 11)); f.pc++; return;
            case 14: case 15: f.push((double) (op - 14)); f.pc++; return;
            case 16: f.push((int) c[pc + 1]); f.pc += 2; return;
            case 17: f.push(Model.s16(c, pc + 1)); f.pc += 3; return;
            case 18: f.push(Model.constant(f.cp, f.tags, c[pc + 1] & 0xff)); f.pc += 2; return;
            case 19: case 20: f.push(Model.constant(f.cp, f.tags, Model.u2(c, pc + 1))); f.pc += 3; return;

            // loads
            case 21: case 22: case 23: case 24: case 25:
                f.push(l[c[pc + 1] & 0xff]); f.pc += 2; return;
            case 26: case 27: case 28: case 29: case 30: case 31: case 32: case 33:
            case 34: case 35: case 36: case 37: case 38: case 39: case 40: case 41:
            case 42: case 43: case 44: case 45:
                f.push(l[(op - 26) & 3]); f.pc++; return;

            // array loads
            case 46: { int i = f.popI(); Object a = f.pop(); f.push(((int[]) a)[i]); f.pc++; return; }
            case 47: { int i = f.popI(); Object a = f.pop(); f.push(((long[]) a)[i]); f.pc++; return; }
            case 48: { int i = f.popI(); Object a = f.pop(); f.push(((float[]) a)[i]); f.pc++; return; }
            case 49: { int i = f.popI(); Object a = f.pop(); f.push(((double[]) a)[i]); f.pc++; return; }
            case 50: { int i = f.popI(); Object a = f.pop(); f.push(((Object[]) a)[i]); f.pc++; return; }
            case 51: { int i = f.popI(); Object a = f.pop(); f.push((int) ((byte[]) a)[i]); f.pc++; return; }
            case 52: { int i = f.popI(); Object a = f.pop(); f.push((int) ((char[]) a)[i]); f.pc++; return; }
            case 53: { int i = f.popI(); Object a = f.pop(); f.push((int) ((short[]) a)[i]); f.pc++; return; }

            // local stores
            case 54: case 55: case 56: case 57: case 58:
                l[c[pc + 1] & 0xff] = f.pop(); f.pc += 2; return;
            case 59: case 60: case 61: case 62: case 63: case 64: case 65: case 66:
            case 67: case 68: case 69: case 70: case 71: case 72: case 73: case 74:
            case 75: case 76: case 77: case 78:
                l[(op - 59) & 3] = f.pop(); f.pc++; return;

            // array stores
            case 79: { Object v = f.pop(); int i = f.popI(); Object a = f.pop(); ((int[]) a)[i] = (Integer) v; f.pc++; return; }
            case 80: { Object v = f.pop(); int i = f.popI(); Object a = f.pop(); ((long[]) a)[i] = (Long) v; f.pc++; return; }
            case 81: { Object v = f.pop(); int i = f.popI(); Object a = f.pop(); ((float[]) a)[i] = (Float) v; f.pc++; return; }
            case 82: { Object v = f.pop(); int i = f.popI(); Object a = f.pop(); ((double[]) a)[i] = (Double) v; f.pc++; return; }
            case 83: { Object v = f.pop(); int i = f.popI(); Object a = f.pop(); ((Object[]) a)[i] = v; f.pc++; return; }
            case 84: { Object v = f.pop(); int i = f.popI(); Object a = f.pop(); ((byte[]) a)[i] = (byte) (int) (Integer) v; f.pc++; return; }
            case 85: { Object v = f.pop(); int i = f.popI(); Object a = f.pop(); ((char[]) a)[i] = (char) (int) (Integer) v; f.pc++; return; }
            case 86: { Object v = f.pop(); int i = f.popI(); Object a = f.pop(); ((short[]) a)[i] = (short) (int) (Integer) v; f.pc++; return; }

            // stack manipulation (category-aware: long/double count as one entry of category 2)
            case 87: f.sp--; f.pc++; return;
            case 88: { Object v = f.pop(); if (!Model.cat2(v)) f.sp--; f.pc++; return; }
            case 89: { Object v1 = s[f.sp - 1]; f.push(v1); f.pc++; return; }
            case 90: { Object v1 = f.pop(), v2 = f.pop(); f.push(v1); f.push(v2); f.push(v1); f.pc++; return; }
            case 91: {
                Object v1 = f.pop(), v2 = f.pop();
                if (Model.cat2(v2)) { f.push(v1); f.push(v2); f.push(v1); }
                else { Object v3 = f.pop(); f.push(v1); f.push(v3); f.push(v2); f.push(v1); }
                f.pc++; return;
            }
            case 92: {
                Object v1 = f.pop();
                if (Model.cat2(v1)) { f.push(v1); f.push(v1); }
                else { Object v2 = f.pop(); f.push(v2); f.push(v1); f.push(v2); f.push(v1); }
                f.pc++; return;
            }
            case 93: {
                Object v1 = f.pop();
                if (Model.cat2(v1)) { Object v2 = f.pop(); f.push(v1); f.push(v2); f.push(v1); }
                else { Object v2 = f.pop(), v3 = f.pop(); f.push(v2); f.push(v1); f.push(v3); f.push(v2); f.push(v1); }
                f.pc++; return;
            }
            case 94: {
                Object v1 = f.pop();
                if (Model.cat2(v1)) {
                    Object v2 = f.pop();
                    if (Model.cat2(v2)) { f.push(v1); f.push(v2); f.push(v1); }
                    else { Object v3 = f.pop(); f.push(v1); f.push(v3); f.push(v2); f.push(v1); }
                } else {
                    Object v2 = f.pop(), v3 = f.pop();
                    if (Model.cat2(v3)) { f.push(v2); f.push(v1); f.push(v3); f.push(v2); f.push(v1); }
                    else { Object v4 = f.pop(); f.push(v2); f.push(v1); f.push(v4); f.push(v3); f.push(v2); f.push(v1); }
                }
                f.pc++; return;
            }
            case 95: { Object v1 = f.pop(), v2 = f.pop(); f.push(v1); f.push(v2); f.pc++; return; }

            // arithmetic: 96..115 binary (add, sub, mul, div, rem x int, long, float, double)
            default:
                if (op >= 96 && op <= 115) {
                    Object b = f.pop(); Object a = f.pop();
                    f.push(Ops.arith((op - 96) / 4, (op - 96) % 4, a, b)); f.pc++; return;
                }
                if (op >= 116 && op <= 119) {
                    Object a = f.pop(); f.push(Ops.neg(op - 116, a)); f.pc++; return;
                }
                if (op >= 120 && op <= 125) {
                    int sh = f.popI(); Object a = f.pop();
                    f.push(Ops.shift((op - 120) / 2, (op - 120) % 2, a, sh)); f.pc++; return;
                }
                if (op >= 126 && op <= 131) {
                    Object b = f.pop(); Object a = f.pop();
                    f.push(Ops.bitop((op - 126) / 2, (op - 126) % 2, a, b)); f.pc++; return;
                }
                if (op == 132) {
                    int idx = c[pc + 1] & 0xff;
                    l[idx] = (Integer) l[idx] + c[pc + 2];
                    f.pc += 3; return;
                }
                if (op >= 133 && op <= 147) {
                    s[f.sp - 1] = Ops.conv(op, s[f.sp - 1]); f.pc++; return;
                }
                if (op >= 148 && op <= 152) {
                    compare(f, op); f.pc++; return;
                }
                throw new IllegalStateException("not a data opcode: " + op);
        }
    }

    private static void compare(Frame f, int op) {
        Object b = f.pop(), a = f.pop();
        int r;
        if (op == 148) {
            long x = (Long) a, y = (Long) b;
            r = x < y ? -1 : (x == y ? 0 : 1);
        } else if (op == 149 || op == 150) {
            float x = (Float) a, y = (Float) b;
            if (Float.isNaN(x) || Float.isNaN(y)) r = (op == 149) ? -1 : 1;
            else r = x < y ? -1 : (x == y ? 0 : 1);
        } else {
            double x = (Double) a, y = (Double) b;
            if (Double.isNaN(x) || Double.isNaN(y)) r = (op == 151) ? -1 : 1;
            else r = x < y ? -1 : (x == y ? 0 : 1);
        }
        f.push(r);
    }
}
