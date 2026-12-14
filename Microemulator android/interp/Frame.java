package interp;

import interp.Model.*;

/** Execution state of one interpreted method call (operand stack, locals, pc). */
final class Frame {
    final JMethod m;
    final byte[] code;
    final Object[] cp;
    final int[] tags;
    final Object[] locals;
    final Object[] stack;
    int sp;
    int pc;
    int ipc;          // start of the instruction being executed
    boolean returned;
    Object ret;

    Frame(JMethod m, Object[] locals) {
        this.m = m;
        this.code = m.code;
        this.cp = m.owner.cp;
        this.tags = m.owner.tags;
        this.locals = locals;
        this.stack = new Object[m.maxStack + 4];
    }

    void push(Object v) { stack[sp++] = v; }
    Object pop() { return stack[--sp]; }
    int popI() { return (Integer) stack[--sp]; }
}
