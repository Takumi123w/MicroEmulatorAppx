// Port of uwp-template/Interp/Rms.cs: in-memory javax.microedition.rms with optional host
// persistence. The host installs load/save/list callbacks (MainPage wires them to the app's local
// folder). Record payloads are byte vectors; a null payload is passed as nullptr.
//
// Layout mirrors MIDP: a JRecordStore is the shared data of one named store. Each openRecordStore
// call gets its own JRecordStoreHandle, which owns the open/closed state, its RecordListeners and
// its place in the registry's open count. The store is persisted when its last handle closes.
#pragma once

#include <cstdint>
#include <functional>
#include <map>
#include <memory>
#include <mutex>
#include <optional>
#include <string>
#include <utility>
#include <vector>

namespace microemu::interp {

using RecordBytes = std::vector<std::uint8_t>;

// Mirrors RecordListener.recordAdded / recordChanged / recordDeleted.
enum class RecordEvent { Added, Changed, Deleted };
using RecordObserver = std::function<void(RecordEvent, int record_id)>;

class RecordStores;
class JRecordStoreHandle;

class JRecordStore {
public:
    using PersistFn = std::function<void(JRecordStore&)>;

    explicit JRecordStore(std::string name, PersistFn persist = {});

    const std::string& name() const noexcept { return name_; }

    // data == nullptr is allowed only for length 0 (addRecord(null, 0, 0) is common in MIDlets).
    int add_record(const RecordBytes* data, int offset, int length);
    RecordBytes get_record(int id) const;
    void set_record(int id, const RecordBytes* data, int offset, int length);
    void delete_record(int id);

    std::vector<int> record_ids() const;
    const RecordBytes& raw_record(int id) const;

    int num_records() const noexcept { return static_cast<int>(records_.size()); }
    int record_size(int id) const;
    int next_record_id() const noexcept { return next_id_; }
    int size_available() const noexcept;
    int size() const noexcept;

    // Bumped by every add, set and delete (getVersion).
    int version() const noexcept { return version_; }
    // Milliseconds since the Unix epoch of the last add, set or delete; 0 if there was none.
    std::int64_t last_modified() const noexcept { return last_modified_ms_; }

    // Observers run after each change is applied and persisted. They must not throw.
    // Returns a token for remove_observer.
    int add_observer(RecordObserver fn);
    void remove_observer(int token);

    void close() { persist(); }

    RecordBytes serialize() const;
    // Loads a serialized image. Malformed or truncated input keeps whatever was read before the fault.
    void deserialize(const RecordBytes& data);

private:
    int index_of(int id) const;
    void persist();
    void changed(RecordEvent ev, int id);

    std::string name_;
    std::vector<RecordBytes> records_;
    std::vector<int> ids_;
    int next_id_ = 1;
    int version_ = 0;
    std::int64_t last_modified_ms_ = 0;
    int next_token_ = 1;
    std::vector<std::pair<int, RecordObserver>> observers_;
    PersistFn persist_;
    int open_count_ = 0;  // handles currently open on this store; maintained by RecordStores
    friend class RecordStores;
};

// javax.microedition.rms.RecordEnumeration. The filter and comparator are host callbacks; the VM
// port supplies them by invoking the MIDlet's RecordFilter / RecordComparator objects.
//
// The enumeration is a snapshot taken at construction and on rebuild(). With keepUpdated, it is
// rebuilt before each access, so it follows later changes to the store.
class JRecordEnumeration {
public:
    using Filter = std::function<bool(const RecordBytes&)>;
    using Comparator = std::function<int(const RecordBytes&, const RecordBytes&)>;

    // `alive` is the owning handle's open flag (false once that handle is closed). Null means the
    // enumeration is not tied to a handle.
    JRecordEnumeration(std::shared_ptr<const JRecordStore> store, Filter filter, Comparator comparator,
                       bool keep_updated = false, std::shared_ptr<const bool> alive = nullptr);

    bool has_next();
    bool has_previous();
    int next_record_id();
    RecordBytes next_record();
    int previous_record_id();
    RecordBytes previous_record();
    int num_records();
    void reset();
    // Re-applies filter and comparator. The position is kept, clamped to the new size.
    void rebuild();
    bool is_kept_updated() const;
    void set_keep_updated(bool on);
    void destroy() noexcept {}

private:
    // MIDP: every use after the store is closed throws RecordStoreNotOpenException.
    void require_open() const;
    void sync() {
        if (keep_updated_) rebuild();
    }

    std::shared_ptr<const JRecordStore> store_;
    std::shared_ptr<const bool> alive_;
    Filter filter_;
    Comparator comparator_;
    std::vector<int> ids_;
    std::size_t pos_ = 0;
    bool keep_updated_ = false;
};

// One open RecordStore (the Java object returned by openRecordStore). Closing it releases the
// registry reference and removes its listeners. Every other call throws
// RecordStoreNotOpenException once closed.
class JRecordStoreHandle {
public:
    JRecordStoreHandle(std::shared_ptr<JRecordStore> store, RecordStores* owner);

    bool is_open() const noexcept { return open_; }
    std::shared_ptr<const bool> alive() const noexcept { return alive_; }
    // The shared store. Throws RecordStoreNotOpenException when this handle is closed.
    std::shared_ptr<JRecordStore> store() const;
    const std::string& name() const;

    // Keyed by the listener's identity; adding the same key again replaces it.
    void add_listener(const void* key, RecordObserver fn);
    void remove_listener(const void* key);

    // Idempotent.
    void close();

private:
    std::shared_ptr<JRecordStore> store_;
    RecordStores* owner_;
    bool open_ = true;
    // Shared with the RecordEnumerations made from this handle; cleared on close.
    std::shared_ptr<bool> alive_ = std::make_shared<bool>(true);
    std::vector<std::pair<const void*, int>> listeners_;  // key -> observer token
};

// Registry of open and persisted stores (the static Rms class in C#).
class RecordStores {
public:
    using LoadFn = std::function<std::optional<RecordBytes>(const std::string&)>;
    using SaveFn = std::function<void(const std::string&, const std::optional<RecordBytes>&)>;
    using ListFn = std::function<std::vector<std::string>()>;

    LoadFn load;
    SaveFn save;
    ListFn list_persisted;

    static RecordStores& instance();

    void reset();
    // Creates the store when it is missing and create_if_necessary is set; otherwise throws
    // RecordStoreNotFoundException. Each call returns a new handle on the shared store.
    std::shared_ptr<JRecordStoreHandle> open(const std::string& name, bool create_if_necessary);
    // Sorted, unique store names (open stores plus persisted ones).
    std::vector<std::string> list() const;
    // Throws RecordStoreException while the store is open, RecordStoreNotFoundException if absent.
    void remove(const std::string& name);

private:
    friend class JRecordStoreHandle;
    void release(const std::shared_ptr<JRecordStore>& store);

    mutable std::mutex mutex_;
    std::map<std::string, std::shared_ptr<JRecordStore>> stores_;
};

}  // namespace microemu::interp
