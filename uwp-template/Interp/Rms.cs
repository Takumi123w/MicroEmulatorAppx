// In-memory port of javax.microedition.rms.RecordStore. The host can install Load/Save delegates
// (MainPage wires them to the app's local folder) so a MIDlet's saves survive app restarts.
using System;
using System.Collections.Generic;
using System.IO;

namespace MicroEmu.Interp
{
    public sealed class JRecordStore
    {
        public readonly string Name;
        private readonly List<byte[]> _records = new List<byte[]>();
        private readonly List<int> _ids = new List<int>();
        private int _nextId = 1;

        public JRecordStore(string name) { Name = name; }

        private static void CheckId(int id)
        {
            if (id <= 0 || id > int.MaxValue) throw new JavaThrow(new JThrowable("javax/microedition/rms/InvalidRecordIDException", null));
        }

        private int IndexOf(int id)
        {
            CheckId(id);
            int i = _ids.IndexOf(id);
            if (i < 0) throw new JavaThrow(new JThrowable("javax/microedition/rms/InvalidRecordIDException", null));
            return i;
        }

        // Matches javax.microedition.rms.RecordStore: a null array is allowed only for a zero-length record
        // (MIDlets commonly call addRecord(null, 0, 0)); anything else is a NullPointerException.
        private static byte[] CopyRecordData(byte[] data, int offset, int length)
        {
            if (length < 0 || offset < 0)
                throw new JavaThrow(new JThrowable("java/lang/ArrayIndexOutOfBoundsException", null));
            if (data == null)
            {
                if (length > 0) throw new JavaThrow(new JThrowable("java/lang/NullPointerException", null));
                return new byte[0];
            }
            if (offset + length > data.Length)
                throw new JavaThrow(new JThrowable("java/lang/ArrayIndexOutOfBoundsException", null));
            var r = new byte[length];
            Buffer.BlockCopy(data, offset, r, 0, length);
            return r;
        }

        public int AddRecord(byte[] data, int offset, int length)
        {
            var r = CopyRecordData(data, offset, length);
            int id = _nextId++;
            _ids.Add(id);
            _records.Add(r);
            Rms.Persist(this);
            return id;
        }

        public byte[] GetRecord(int id)
        {
            return (byte[])_records[IndexOf(id)].Clone();
        }

        public void SetRecord(int id, byte[] data, int offset, int length)
        {
            int i = IndexOf(id);
            _records[i] = CopyRecordData(data, offset, length);
            Rms.Persist(this);
        }

        public void DeleteRecord(int id)
        {
            int i = IndexOf(id);
            _records.RemoveAt(i);
            _ids.RemoveAt(i);
            Rms.Persist(this);
        }

        public int[] RecordIds { get { return _ids.ToArray(); } }
        public byte[] RawRecord(int id) { return _records[IndexOf(id)]; }

        public int GetNumRecords() { return _records.Count; }
        public int GetRecordSize(int id) { return _records[IndexOf(id)].Length; }
        public int GetNextRecordID() { return _nextId; }
        public int GetSizeAvailable() { return int.MaxValue / 4; }
        public int GetSize()
        {
            int n = 0;
            foreach (var r in _records) n += 4 + r.Length;
            return n;
        }

        public void CloseRecordStore() { Rms.Persist(this); }

        public byte[] Serialize()
        {
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write(_records.Count);
            for (int i = 0; i < _records.Count; i++)
            {
                w.Write(_ids[i]);
                w.Write(_records[i].Length);
                w.Write(_records[i]);
            }
            w.Flush();
            return ms.ToArray();
        }

        public void Deserialize(byte[] data)
        {
            if (data == null) return;
            try
            {
                var r = new BinaryReader(new MemoryStream(data));
                int count = r.ReadInt32();
                if (count < 0 || count > 1000000) return;
                _records.Clear();
                _ids.Clear();
                _nextId = 1;
                for (int i = 0; i < count; i++)
                {
                    int id = r.ReadInt32();
                    int len = r.ReadInt32();
                    if (len < 0 || len > data.Length) return;
                    _ids.Add(id);
                    _records.Add(r.ReadBytes(len));
                    if (id >= _nextId) _nextId = id + 1;
                }
            }
            catch (EndOfStreamException) { }
        }
    }

    // javax.microedition.rms.RecordEnumeration. Filtering/comparing is done by interpreted objects,
    // so callbacks go back through the VM with the same bytecode the MIDlet itself uses.
    public sealed class JRecordEnumeration
    {
        private readonly JRecordStore _store;
        private readonly Vm _vm;
        private readonly JObject _filter;
        private readonly JObject _comparator;
        private readonly int[] _ids;
        private int _pos;

        public JRecordEnumeration(Vm vm, JRecordStore store, object filter, object comparator, bool keepUpdated)
        {
            _store = store;
            _vm = vm;
            _filter = filter as JObject;
            _comparator = comparator as JObject;
            var keep = new System.Collections.Generic.List<int>();
            foreach (int id in store.RecordIds)
            {
                if (_filter != null)
                {
                    object matched = _vm.InvokeVirtualInternal(182, _filter, _filter.Cls.Name, "match", "([B)Z",
                        new object[] { store.RawRecord(id) });
                    if (matched == null || (int)matched == 0) continue;
                }
                keep.Add(id);
            }
            _ids = keep.ToArray();
            if (_comparator != null)
            {
                var boxed = new System.Collections.Generic.List<byte[]>();
                foreach (int id in _ids) boxed.Add(store.RawRecord(id));
                boxed.Sort((a, b) => (int)_vm.InvokeVirtualInternal(182, _comparator, _comparator.Cls.Name, "compare",
                    "([B[B)I", new object[] { a, b }));
                for (int i = 0; i < _ids.Length; i++)
                {
                    byte[] wanted = boxed[i];
                    for (int j = i; j < _ids.Length; j++)
                    {
                        byte[] candidate = store.RawRecord(_ids[j]);
                        if (ReferenceEquals(candidate, wanted) || System.Linq.Enumerable.SequenceEqual(candidate, wanted))
                        {
                            int tmp = _ids[i]; _ids[i] = _ids[j]; _ids[j] = tmp; break;
                        }
                    }
                }
            }
        }

        public bool HasNext() { return _pos < _ids.Length; }
        public int NextRecordId()
        {
            if (!HasNext()) throw new JavaThrow(new JThrowable("javax/microedition/rms/InvalidRecordIDException", null));
            return _ids[_pos++];
        }
        public byte[] NextRecord()
        {
            if (!HasNext()) throw new JavaThrow(new JThrowable("javax/microedition/rms/InvalidRecordIDException", null));
            return (byte[])_store.RawRecord(_ids[_pos++]).Clone();
        }
        public int NumRecords() { return _ids.Length; }
        public void Reset() { _pos = 0; }
        public void Destroy() { }
    }

    public static class Rms
    {
        private static readonly object StoresLock = new object();
        private static readonly Dictionary<string, JRecordStore> Stores = new Dictionary<string, JRecordStore>();

        // Installed by the host to persist stores between sessions.
        public static Func<string, byte[]> Load;
        public static Action<string, byte[]> Save;
        public static Func<string[]> ListPersisted;

        public static void Reset()
        {
            lock (StoresLock) Stores.Clear();
        }

        public static JRecordStore Open(string name, bool createIfNecessary)
        {
            if (string.IsNullOrEmpty(name))
                throw new JavaThrow(new JThrowable("javax/microedition/rms/RecordStoreNotOpenException", null));
            lock (StoresLock)
            {
                JRecordStore s;
                if (!Stores.TryGetValue(name, out s))
                {
                    byte[] saved = Load != null ? Load(name) : null;
                    if (saved == null && !createIfNecessary)
                        throw new JavaThrow(new JThrowable("javax/microedition/rms/RecordStoreNotFoundException", name));
                    s = new JRecordStore(name);
                    if (saved != null) s.Deserialize(saved);
                    Stores[name] = s;
                }
                return s;
            }
        }

        public static string[] List()
        {
            HashSet<string> all;
            lock (StoresLock)
            {
                all = new HashSet<string>(Stores.Keys, StringComparer.Ordinal);
            }
            if (ListPersisted != null)
            {
                string[] disk = ListPersisted();
                if (disk != null)
                {
                    foreach (string n in disk)
                    {
                        if (!string.IsNullOrEmpty(n)) all.Add(n);
                    }
                }
            }
            var names = new string[all.Count];
            all.CopyTo(names);
            return names;
        }

        public static void Delete(string name)
        {
            bool existed = Stores.Remove(name);
            if (!existed && (Load == null || Load(name) == null))
                throw new JavaThrow(new JThrowable("javax/microedition/rms/RecordStoreNotFoundException", name));
            if (Save != null) Save(name, null);
        }

        internal static void Persist(JRecordStore store)
        {
            if (Save != null) Save(store.Name, store.Serialize());
        }
    }
}
