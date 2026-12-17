// Host implementations of the small java.util surface the full MicroEmulator runtime expects.
// MicroEmulator is a Java program: when it runs inside the C# VM its own javax.microedition and
// org.microemu classes are interpreted, and only these library classes need a host stand-in.
using System;
using System.Collections.Generic;

namespace MicroEmu.Interp
{
    public sealed class JHashSet
    {
        public readonly HashSet<object> Items = new HashSet<object>();
    }

    public sealed class JArrayList
    {
        public readonly List<object> Items = new List<object>();
    }

    public sealed class JHashMap
    {
        public readonly Dictionary<object, object> Entries = new Dictionary<object, object>();
    }

    public sealed class JIterator
    {
        public readonly List<object> Items;
        public int Index;
        private int _last = -1;
        public JIterator(IEnumerable<object> items) { Items = new List<object>(items); }
        public object Next() { _last = Index; return Items[Index++]; }
        public void Remove() { if (_last >= 0) { Items.RemoveAt(_last); Index--; _last = -1; } }
    }

    public sealed class JEnumeration
    {
        public readonly List<object> Items;
        public int Index;
        public JEnumeration(IEnumerable<object> items) { Items = new List<object>(items); }
        public bool HasMoreElements() { return Index < Items.Count; }
        public object NextElement()
        {
            if (Index >= Items.Count) throw new HostJavaException("java/util/NoSuchElementException", "no more elements");
            return Items[Index++];
        }
    }

    // java.lang.ThreadLocal: real per-thread storage so dual-core threads never overwrite
    // each other's values.
    public sealed class JThreadLocal
    {
        private readonly System.Threading.ThreadLocal<object> _value = new System.Threading.ThreadLocal<object>();
        public object Value
        {
            get { return _value.Value; }
            set { _value.Value = value; }
        }
    }

    public static class JavaCollections
    {
        public static object New(string cls, string desc, object[] a)
        {
            switch (cls)
            {
                case "java/util/HashSet": case "java/util/LinkedHashSet": case "java/util/TreeSet":
                    return new JHashSet();
                case "java/util/ArrayList": case "java/util/LinkedList":
                    return new JArrayList();
                case "java/util/HashMap": case "java/util/LinkedHashMap": case "java/util/TreeMap":
                case "java/util/WeakHashMap":
                    return new JHashMap();
                case "java/util/ThreadLocal":
                    return new JThreadLocal();
                default:
                    return null;
            }
        }

        public static bool TryInvoke(object recv, string name, string desc, object[] a, out object result)
        {
            result = null;
            var set = recv as JHashSet;
            if (set != null)
            {
                switch (name)
                {
                    case "add": result = set.Items.Add(a[0]) ? 1 : 0; return true;
                    case "contains": result = set.Items.Contains(a[0]) ? 1 : 0; return true;
                    case "remove": result = set.Items.Remove(a[0]) ? 1 : 0; return true;
                    case "size": result = set.Items.Count; return true;
                    case "isEmpty": result = set.Items.Count == 0 ? 1 : 0; return true;
                    case "clear": set.Items.Clear(); return true;
                    case "iterator": result = new JIterator(set.Items); return true;
                    case "toArray": result = new object[set.Items.Count]; set.Items.CopyTo((object[])result); return true;
                    default: return false;
                }
            }
            var list = recv as JArrayList;
            if (list != null)
            {
                switch (name)
                {
                    case "add":
                        if (desc == "(Ljava/lang/Object;)Z") { list.Items.Add(a[0]); result = 1; }
                        else { list.Items.Insert(Vm.AsInt(a[0]), a[1]); result = null; }
                        return true;
                    case "get": result = list.Items[Vm.AsInt(a[0])]; return true;
                    case "set":
                    {
                        int i = Vm.AsInt(a[0]);
                        result = list.Items[i];
                        list.Items[i] = a[1];
                        return true;
                    }
                    case "remove":
                        if (desc.StartsWith("(I", StringComparison.Ordinal))
                        {
                            int i = Vm.AsInt(a[0]);
                            result = list.Items[i];
                            list.Items.RemoveAt(i);
                        }
                        else result = list.Items.Remove(a[0]) ? 1 : 0;
                        return true;
                    case "size": result = list.Items.Count; return true;
                    case "isEmpty": result = list.Items.Count == 0 ? 1 : 0; return true;
                    case "clear": list.Items.Clear(); return true;
                    case "contains": result = list.Items.Contains(a[0]) ? 1 : 0; return true;
                    case "indexOf": result = list.Items.IndexOf(a[0]); return true;
                    case "iterator": result = new JIterator(list.Items); return true;
                    case "toArray": result = list.Items.ToArray(); return true;
                    default: return false;
                }
            }
            var map = recv as JHashMap;
            if (map != null)
            {
                switch (name)
                {
                    case "put":
                    {
                        object old;
                        result = map.Entries.TryGetValue(a[0], out old) ? old : null;
                        map.Entries[a[0]] = a[1];
                        return true;
                    }
                    case "get":
                    {
                        object v;
                        result = map.Entries.TryGetValue(a[0], out v) ? v : null;
                        return true;
                    }
                    case "containsKey": result = map.Entries.ContainsKey(a[0]) ? 1 : 0; return true;
                    case "containsValue": result = map.Entries.ContainsValue(a[0]) ? 1 : 0; return true;
                    case "remove":
                    {
                        object v;
                        result = map.Entries.TryGetValue(a[0], out v) ? v : null;
                        map.Entries.Remove(a[0]);
                        return true;
                    }
                    case "size": result = map.Entries.Count; return true;
                    case "isEmpty": result = map.Entries.Count == 0 ? 1 : 0; return true;
                    case "clear": map.Entries.Clear(); return true;
                    case "keySet":
                    {
                        var keys = new JHashSet();
                        foreach (object k in map.Entries.Keys) keys.Items.Add(k);
                        result = keys;
                        return true;
                    }
                    case "values":
                    {
                        var values = new JArrayList();
                        values.Items.AddRange(map.Entries.Values);
                        result = values;
                        return true;
                    }
                    case "iterator": result = new JIterator(map.Entries.Keys); return true;
                    default: return false;
                }
            }
            var it = recv as JIterator;
            if (it != null)
            {
                switch (name)
                {
                    case "hasNext": result = it.Index < it.Items.Count ? 1 : 0; return true;
                    case "next": result = it.Next(); return true;
                    case "remove": it.Remove(); return true;
                    default: return false;
                }
            }
            var en = recv as JEnumeration;
            if (en != null)
            {
                switch (name)
                {
                    case "hasMoreElements": result = en.HasMoreElements() ? 1 : 0; return true;
                    case "nextElement": result = en.NextElement(); return true;
                    default: return false;
                }
            }
            var tl = recv as JThreadLocal;
            if (tl != null)
            {
                switch (name)
                {
                    case "get": result = tl.Value; return true;
                    case "set": tl.Value = a[0]; return true;
                    case "remove": tl.Value = null; return true;
                    default: return false;
                }
            }
            return false;
        }
    }
}
