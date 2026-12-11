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

        public int AddRecord(byte[] data, int offset, int length)
        {
            if (data == null || offset < 0 || length < 0 || offset + length > data.Length)
                throw new JavaThrow(new JThrowable("java/lang/ArrayIndexOutOfBoundsException", null));
            var r = new byte[length];
            Buffer.BlockCopy(data, offset, r, 0, length);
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
            if (data == null || offset < 0 || length < 0 || offset + length > data.Length)
                throw new JavaThrow(new JThrowable("java/lang/ArrayIndexOutOfBoundsException", null));
            var r = new byte[length];
            Buffer.BlockCopy(data, offset, r, 0, length);
            _records[i] = r;
            Rms.Persist(this);
        }

        public void DeleteRecord(int id)
        {
            int i = IndexOf(id);
            _records.RemoveAt(i);
            _ids.RemoveAt(i);
            Rms.Persist(this);
        }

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

    public static class Rms
    {
        private static readonly Dictionary<string, JRecordStore> Stores = new Dictionary<string, JRecordStore>();

        // Installed by the host to persist stores between sessions.
        public static Func<string, byte[]> Load;
        public static Action<string, byte[]> Save;

        public static JRecordStore Open(string name, bool createIfNecessary)
        {
            if (string.IsNullOrEmpty(name))
                throw new JavaThrow(new JThrowable("javax/microedition/rms/RecordStoreNotOpenException", null));
            JRecordStore s;
            if (!Stores.TryGetValue(name, out s))
            {
                if (!createIfNecessary)
                    throw new JavaThrow(new JThrowable("javax/microedition/rms/RecordStoreNotFoundException", name));
                s = new JRecordStore(name);
                if (Load != null) s.Deserialize(Load(name));
                Stores[name] = s;
            }
            return s;
        }

        public static string[] List()
        {
            var names = new string[Stores.Count];
            Stores.Keys.CopyTo(names, 0);
            return names;
        }

        public static void Delete(string name)
        {
            if (!Stores.Remove(name))
                throw new JavaThrow(new JThrowable("javax/microedition/rms/RecordStoreNotFoundException", name));
            if (Save != null) Save(name, null);
        }

        internal static void Persist(JRecordStore store)
        {
            if (Save != null) Save(store.Name, store.Serialize());
        }
    }
}
