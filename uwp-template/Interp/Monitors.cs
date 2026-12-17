// Object monitors for interpreted code (monitorenter/monitorexit and Object.wait/notify/notifyAll).
// Uses ConditionalWeakTable so locked objects can be garbage collected without leaking, and
// releases the interpreter GIL while blocking so two threads cannot deadlock on the GIL.
using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace MicroEmu.Interp
{
    internal static class Monitors
    {
        private sealed class Mon
        {
            public readonly object Sync = new object();
            public int OwnerThreadId = -1;
            public int Depth;
        }

        private static readonly ConditionalWeakTable<object, Mon> Table = new ConditionalWeakTable<object, Mon>();

        private static Mon GetMon(object o)
        {
            return Table.GetOrCreateValue(o);
        }

        public static void Enter(object o)
        {
            if (o == null) throw new NullReferenceException("monitorenter");
            Mon m = GetMon(o);
            if (!Monitor.TryEnter(m.Sync))
            {
                Vm.ReleaseGilWhileBlocked();
                try
                {
                    Monitor.Enter(m.Sync);
                }
                finally
                {
                    Vm.ReacquireGilAfterBlocking();
                }
            }
            Volatile.Write(ref m.OwnerThreadId, Environment.CurrentManagedThreadId);
            m.Depth++;
        }

        public static void Exit(object o)
        {
            if (o == null) throw new NullReferenceException("monitorexit");
            Mon m = GetMon(o);
            if (Volatile.Read(ref m.OwnerThreadId) != Environment.CurrentManagedThreadId || m.Depth <= 0)
            {
                throw new HostJavaException("java/lang/IllegalMonitorStateException", "current thread is not owner");
            }
            m.Depth--;
            if (m.Depth == 0) Volatile.Write(ref m.OwnerThreadId, -1);
            Monitor.Exit(m.Sync);
        }

        public static bool IsMonitorCall(string name, string desc)
        {
            switch (name + desc)
            {
                case "wait()V":
                case "wait(J)V":
                case "wait(JI)V":
                case "notify()V":
                case "notifyAll()V":
                    return true;
                default:
                    return false;
            }
        }

        public static object Call(object recv, string name, object[] args)
        {
            Mon m = GetMon(recv);
            int tid = Environment.CurrentManagedThreadId;
            if (Volatile.Read(ref m.OwnerThreadId) != tid || m.Depth <= 0)
            {
                throw new HostJavaException("java/lang/IllegalMonitorStateException",
                    "object not locked by thread before " + name + "()");
            }
            if (name == "notify")
            {
                Monitor.Pulse(m.Sync);
                return null;
            }
            if (name == "notifyAll")
            {
                Monitor.PulseAll(m.Sync);
                return null;
            }
            // wait
            long ms = args.Length > 0 ? Vm.AsLong(args[0]) : 0L;
            int ns = args.Length > 1 ? Vm.AsInt(args[1]) : 0;
            if (ms < 0 || ns < 0 || ns > 999999)
            {
                throw new HostJavaException("java/lang/IllegalArgumentException", "timeout value is out of range");
            }
            int savedDepth = m.Depth;
            m.Depth = 0;
            Volatile.Write(ref m.OwnerThreadId, -1);
            Vm.ReleaseGilWhileBlocked();
            try
            {
                if (ms == 0 && ns == 0)
                {
                    Monitor.Wait(m.Sync);
                }
                else
                {
                    long totalMs = ms + (ns > 0 ? 1 : 0);
                    int waitMs = totalMs > int.MaxValue ? int.MaxValue : (int)totalMs;
                    Monitor.Wait(m.Sync, waitMs);
                }
            }
            finally
            {
                Volatile.Write(ref m.OwnerThreadId, tid);
                m.Depth = savedDepth;
                Vm.ReacquireGilAfterBlocking();
            }
            return null;
        }
    }
}
