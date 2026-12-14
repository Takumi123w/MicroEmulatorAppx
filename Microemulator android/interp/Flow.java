package interp;

import interp.Model.*;

/** Control flow, fields, invocation, object and array creation (opcodes 153..201). */
final class Flow {

    private Flow() {}

    static void step(Interp ip, Frame f, int op) {
        byte[] c = f.code;
        int pc = f.pc, ipc = f.ipc;
        Object[] cp = f.cp;
        switch (op) {
            // int branches against zero
            case 153: case 154: case 155: case 156: case 157: case 158: {
                int v = f.popI();
                branch(f, Ops.cmpI(op - 153, v, 0), ipc, pc);
                return;
            }
            // int branches between two ints
            case 159: case 160: case 161: case 162: case 163: case 164: {
                int b = f.popI(), a = f.popI();
                branch(f, Ops.cmpI(op - 159, a, b), ipc, pc);
                return;
            }
            case 165: case 166: {
                Object b = f.pop(), a = f.pop();
                branch(f, (a == b) == (op == 165), ipc, pc);
                return;
            }
            case 167: f.pc = ipc + Model.s16(c, pc + 1); return;                 // goto
            case 168: f.push(ipc + 3); f.pc = ipc + Model.s16(c, pc + 1); return; // jsr
            case 169: f.pc = (Integer) f.locals[c[pc + 1] & 0xff]; return;       // ret
            case 170: {                                                          // tableswitch
                int base = (ipc + 4) & ~3;
                int key = f.popI();
                int dflt = Model.s32(c, base), low = Model.s32(c, base + 4), high = Model.s32(c, base + 8);
                int off = (key < low || key > high) ? dflt : Model.s32(c, base + 12 + 4 * (key - low));
                f.pc = ipc + off; return;
            }
            case 171: {                                                          // lookupswitch
                int base = (ipc + 4) & ~3;
                int key = f.popI();
                int off = Model.s32(c, base);
                int npairs = Model.s32(c, base + 4);
                for (int i = 0; i < npairs; i++) {
                    int p = base + 8 + 8 * i;
                    if (Model.s32(c, p) == key) { off = Model.s32(c, p + 4); break; }
                }
                f.pc = ipc + off; return;
            }
            case 172: case 173: case 174: case 175: case 176:
                f.ret = f.pop(); f.returned = true; return;
            case 177: f.returned = true; return;

            case 178: case 179: case 180: case 181: {                            // field access
                FieldRef fr = fieldRef(f, Model.u2(c, pc + 1));
                if (op == 178) f.push(ip.getStatic(fr.owner, fr.name));
                else if (op == 179) ip.putStatic(fr.owner, fr.name, f.pop());
                else if (op == 180) { Object o = f.pop(); f.push(Interp.getField(o, fr.name)); }
                else { Object v = f.pop(); Object o = f.pop(); Interp.putField(o, fr.name, v); }
                f.pc += 3; return;
            }

            case 182: case 183: case 184: case 185: {                            // invoke*
                MemberRef mr = memberRef(f, Model.u2(c, pc + 1));
                Object[] args = new Object[mr.params.length];
                for (int i = mr.params.length - 1; i >= 0; i--) args[i] = f.pop();
                Object res = null;
                if (op == 184) {
                    res = ip.invokeStatic(mr.owner, mr.name, mr.desc, args);
                } else {
                    Object recv = f.pop();
                    if (op == 183 && mr.name.equals("<init>")) {
                        ip.initObject(recv, mr.owner, mr.desc, args, f.stack, f.sp, f.locals);
                    } else {
                        res = ip.invokeVirtual(op, recv, mr.owner, mr.name, mr.desc, args);
                    }
                }
                if (!mr.desc.endsWith(")V")) f.push(res);
                f.pc += (op == 185) ? 5 : 3;
                return;
            }
            case 186:
                throw new UnsupportedOperationException("invokedynamic (lambda / string concat) not supported yet");

            case 187: {                                                          // new
                ClassRef cr = classRef(ip, f, Model.u2(c, pc + 1));
                JClass k = cr.jclass();
                if (k != null) { ip.ensureInit(k); f.push(ip.newObject(k)); }
                else f.push(new Uninit(cr.name));
                f.pc += 3; return;
            }
            case 188: {                                                          // newarray
                int n = f.popI();
                f.push(Ops.newPrimArray(c[pc + 1] & 0xff, n));
                f.pc += 2; return;
            }
            case 189: {                                                          // anewarray
                // Use the real element type (e.g. String[]) so instanceof/checkcast/casts on arrays behave.
                // Element classes the host cannot load (interpreted classes) fall back to Object[].
                Class<?> ec = classRef(ip, f, Model.u2(c, pc + 1)).elementClass();
                int n = f.popI();
                f.push(ec != null ? java.lang.reflect.Array.newInstance(ec, n) : new Object[n]);
                f.pc += 3; return;
            }
            case 190: {                                                          // arraylength
                Object a = f.pop();
                f.push(java.lang.reflect.Array.getLength(a));
                f.pc++; return;
            }
            case 191: {                                                          // athrow
                Object e = f.pop();
                if (e == null) throw new NullPointerException();
                throw new JavaThrow(e);
            }
            case 192: {                                                          // checkcast
                String cn = classRef(ip, f, Model.u2(c, pc + 1)).name;
                Object o = f.stack[f.sp - 1];
                if (o != null && !ip.isInstance(o, cn)) throw new ClassCastException(cn);
                f.pc += 3; return;
            }
            case 193: {                                                          // instanceof
                String cn = classRef(ip, f, Model.u2(c, pc + 1)).name;
                Object o = f.pop();
                f.push((o != null && ip.isInstance(o, cn)) ? 1 : 0);
                f.pc += 3; return;
            }
            case 194: Monitors.enter(f.pop()); f.pc++; return;                   // monitorenter
            case 195: Monitors.exit(f.pop()); f.pc++; return;                    // monitorexit

            case 196: {                                                          // wide
                int op2 = c[pc + 1] & 0xff;
                int idx = Model.u2(c, pc + 2);
                if (op2 == 132) { f.locals[idx] = (Integer) f.locals[idx] + Model.s16(c, pc + 4); f.pc += 6; }
                else if (op2 >= 21 && op2 <= 25) { f.push(f.locals[idx]); f.pc += 4; }
                else if (op2 >= 54 && op2 <= 58) { f.locals[idx] = f.pop(); f.pc += 4; }
                else if (op2 == 169) { f.pc = (Integer) f.locals[idx]; }
                else throw new IllegalStateException("bad wide opcode " + op2);
                return;
            }
            case 197: {                                                          // multianewarray
                String desc = classRef(ip, f, Model.u2(c, pc + 1)).name;
                int dims = c[pc + 3] & 0xff;
                int[] sizes = new int[dims];
                for (int i = dims - 1; i >= 0; i--) sizes[i] = f.popI();
                f.push(Ops.multiArray(desc, sizes, 0));
                f.pc += 4; return;
            }
            case 198: case 199: {                                                // ifnull / ifnonnull
                Object v = f.pop();
                branch(f, (v == null) == (op == 198), ipc, pc);
                return;
            }
            case 200: f.pc = ipc + Model.s32(c, pc + 1); return;                 // goto_w
            case 201: f.push(ipc + 5); f.pc = ipc + Model.s32(c, pc + 1); return; // jsr_w
            default:
                throw new IllegalStateException("unsupported opcode " + op + " at pc " + ipc);
        }
    }

    private static void branch(Frame f, boolean taken, int ipc, int pc) {
        if (taken) f.pc = ipc + Model.s16(f.code, pc + 1);
        else f.pc = pc + 3;
    }

    // ---------- lazily resolved constant-pool references ----------
    // Bytecode in a loop executes the same instructions thousands of times. Resolving the names
    // and descriptors of those instructions once per method (instead of once per execution) removes
    // most of the string parsing and map lookups from the hot path.

    private static final class FieldRef {
        final String owner, name;
        FieldRef(Object[] cp, int[] ref) {
            owner = Model.className(cp, ref[0]);
            name = (String) cp[((int[]) cp[ref[1]])[0]];
        }
    }

    private static final class MemberRef {
        final String owner, name, desc;
        final String[] params;
        MemberRef(Object[] cp, int[] ref) {
            owner = Model.className(cp, ref[0]);
            int[] nat = (int[]) cp[ref[1]];
            name = (String) cp[nat[0]];
            desc = (String) cp[nat[1]];
            params = Model.paramDescs(desc);
        }
    }

    /** One holder for every instruction that names a class, so a single cp entry never gets two types. */
    private static final class ClassRef {
        final String name;
        private final Model model;
        private volatile JClass jclass;
        private volatile boolean jclassResolved;
        private volatile Class<?> elementClass;
        private volatile boolean elementResolved;

        ClassRef(String name, Model model) { this.name = name; this.model = model; }

        JClass jclass() {
            if (!jclassResolved) { jclass = model.get(name); jclassResolved = true; }
            return jclass;
        }

        Class<?> elementClass() {
            if (!elementResolved) { elementClass = Host.clsOrNull(name); elementResolved = true; }
            return elementClass;
        }
    }

    private static FieldRef fieldRef(Frame f, int idx) {
        Object r = f.m.cpRefs.get(idx);
        if (r == null) {
            r = new FieldRef(f.cp, (int[]) f.cp[idx]);
            f.m.cpRefs.set(idx, r);
        }
        return (FieldRef) r;
    }

    private static MemberRef memberRef(Frame f, int idx) {
        Object r = f.m.cpRefs.get(idx);
        if (r == null) {
            r = new MemberRef(f.cp, (int[]) f.cp[idx]);
            f.m.cpRefs.set(idx, r);
        }
        return (MemberRef) r;
    }

    private static ClassRef classRef(Interp ip, Frame f, int idx) {
        Object r = f.m.cpRefs.get(idx);
        if (r == null) {
            r = new ClassRef(Model.className(f.cp, idx), ip.model);
            f.m.cpRefs.set(idx, r);
        }
        return (ClassRef) r;
    }
}
