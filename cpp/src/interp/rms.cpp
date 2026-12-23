#include "interp/rms.hpp"

#include <algorithm>
#include <chrono>
#include <limits>
#include <set>

#include "interp/java_throw.hpp"

namespace microemu::interp {
namespace {

constexpr const char* kInvalidRecordId = "javax/microedition/rms/InvalidRecordIDException";
constexpr const char* kNotOpen = "javax/microedition/rms/RecordStoreNotOpenException";
constexpr const char* kNotFound = "javax/microedition/rms/RecordStoreNotFoundException";
constexpr const char* kStoreException = "javax/microedition/rms/RecordStoreException";
constexpr const char* kNullPointer = "java/lang/NullPointerException";
constexpr const char* kArrayIndex = "java/lang/ArrayIndexOutOfBoundsException";
constexpr int kMaxStoredRecords = 1000000;

RecordBytes copy_record_data(const RecordBytes* data, int offset, int length) {
    if (length < 0 || offset < 0) throw JavaThrow(kArrayIndex, std::nullopt);
    if (data == nullptr) {
        if (length > 0) throw JavaThrow(kNullPointer, std::nullopt);
        return {};
    }
    if (static_cast<long long>(offset) + length > static_cast<long long>(data->size()))
        throw JavaThrow(kArrayIndex, std::nullopt);
    return RecordBytes(data->begin() + offset, data->begin() + offset + length);
}

void check_id(int id) {
    if (id <= 0) throw JavaThrow(kInvalidRecordId, std::nullopt);
}

std::int64_t now_ms() {
    return std::chrono::duration_cast<std::chrono::milliseconds>(
               std::chrono::system_clock::now().time_since_epoch())
        .count();
}

void put_i32(RecordBytes& out, std::int32_t v) {
    const auto u = static_cast<std::uint32_t>(v);
    out.push_back(static_cast<std::uint8_t>(u));
    out.push_back(static_cast<std::uint8_t>(u >> 8));
    out.push_back(static_cast<std::uint8_t>(u >> 16));
    out.push_back(static_cast<std::uint8_t>(u >> 24));
}

// Little-endian cursor. Reads past the end fail, as BinaryReader's EndOfStreamException does.
class Cursor {
public:
    explicit Cursor(const RecordBytes& data) : data_(data) {}

    bool read_i32(std::int32_t& out) {
        if (data_.size() - pos_ < 4) return false;
        const std::uint32_t u = static_cast<std::uint32_t>(data_[pos_]) |
                                (static_cast<std::uint32_t>(data_[pos_ + 1]) << 8) |
                                (static_cast<std::uint32_t>(data_[pos_ + 2]) << 16) |
                                (static_cast<std::uint32_t>(data_[pos_ + 3]) << 24);
        pos_ += 4;
        out = static_cast<std::int32_t>(u);
        return true;
    }

    // Like BinaryReader.ReadBytes: returns fewer bytes when the input ends early.
    RecordBytes read_bytes(std::size_t n) {
        const std::size_t take = std::min(n, data_.size() - pos_);
        RecordBytes out(data_.begin() + static_cast<std::ptrdiff_t>(pos_),
                        data_.begin() + static_cast<std::ptrdiff_t>(pos_ + take));
        pos_ += take;
        return out;
    }

private:
    const RecordBytes& data_;
    std::size_t pos_ = 0;
};

}  // namespace

// ---------------------------------------------------------------------------------------------
// JRecordStore
// ---------------------------------------------------------------------------------------------

JRecordStore::JRecordStore(std::string name, PersistFn persist) : name_(std::move(name)), persist_(std::move(persist)) {}

void JRecordStore::persist() {
    if (persist_) persist_(*this);
}

void JRecordStore::changed(RecordEvent ev, int id) {
    ++version_;
    last_modified_ms_ = now_ms();
    persist();
    // Copy first: an observer may add or remove observers while being notified.
    const auto snapshot = observers_;
    for (const auto& entry : snapshot) {
        if (entry.second) entry.second(ev, id);
    }
}

int JRecordStore::add_observer(RecordObserver fn) {
    const int token = next_token_++;
    observers_.emplace_back(token, std::move(fn));
    return token;
}

void JRecordStore::remove_observer(int token) {
    observers_.erase(std::remove_if(observers_.begin(), observers_.end(),
                                    [token](const auto& entry) { return entry.first == token; }),
                     observers_.end());
}

int JRecordStore::index_of(int id) const {
    check_id(id);
    const auto it = std::find(ids_.begin(), ids_.end(), id);
    if (it == ids_.end()) throw JavaThrow(kInvalidRecordId, std::nullopt);
    return static_cast<int>(it - ids_.begin());
}

int JRecordStore::add_record(const RecordBytes* data, int offset, int length) {
    RecordBytes copy = copy_record_data(data, offset, length);
    const int id = next_id_++;
    ids_.push_back(id);
    records_.push_back(std::move(copy));
    changed(RecordEvent::Added, id);
    return id;
}

RecordBytes JRecordStore::get_record(int id) const {
    return records_[static_cast<std::size_t>(index_of(id))];
}

void JRecordStore::set_record(int id, const RecordBytes* data, int offset, int length) {
    const int i = index_of(id);
    records_[static_cast<std::size_t>(i)] = copy_record_data(data, offset, length);
    changed(RecordEvent::Changed, id);
}

void JRecordStore::delete_record(int id) {
    const auto i = static_cast<std::size_t>(index_of(id));
    records_.erase(records_.begin() + static_cast<std::ptrdiff_t>(i));
    ids_.erase(ids_.begin() + static_cast<std::ptrdiff_t>(i));
    changed(RecordEvent::Deleted, id);
}

std::vector<int> JRecordStore::record_ids() const {
    return ids_;
}

const RecordBytes& JRecordStore::raw_record(int id) const {
    return records_[static_cast<std::size_t>(index_of(id))];
}

int JRecordStore::record_size(int id) const {
    return static_cast<int>(records_[static_cast<std::size_t>(index_of(id))].size());
}

int JRecordStore::size_available() const noexcept {
    return std::numeric_limits<int>::max() / 4;
}

int JRecordStore::size() const noexcept {
    std::uint32_t total = 0;  // wraps like the C# int sum
    for (const auto& r : records_) total += 4u + static_cast<std::uint32_t>(r.size());
    return static_cast<int>(total);
}

RecordBytes JRecordStore::serialize() const {
    RecordBytes out;
    put_i32(out, static_cast<std::int32_t>(records_.size()));
    for (std::size_t i = 0; i < records_.size(); ++i) {
        put_i32(out, ids_[i]);
        put_i32(out, static_cast<std::int32_t>(records_[i].size()));
        out.insert(out.end(), records_[i].begin(), records_[i].end());
    }
    return out;
}

void JRecordStore::deserialize(const RecordBytes& data) {
    Cursor cur(data);
    std::int32_t count = 0;
    if (!cur.read_i32(count)) return;
    if (count < 0 || count > kMaxStoredRecords) return;
    records_.clear();
    ids_.clear();
    next_id_ = 1;
    for (std::int32_t i = 0; i < count; ++i) {
        std::int32_t id = 0, len = 0;
        if (!cur.read_i32(id)) return;
        if (!cur.read_i32(len)) return;
        if (len < 0 || static_cast<std::size_t>(len) > data.size()) return;
        ids_.push_back(id);
        records_.push_back(cur.read_bytes(static_cast<std::size_t>(len)));
        if (id >= next_id_ && id != std::numeric_limits<int>::max()) next_id_ = id + 1;
    }
}

// ---------------------------------------------------------------------------------------------
// JRecordEnumeration
// ---------------------------------------------------------------------------------------------

JRecordEnumeration::JRecordEnumeration(std::shared_ptr<const JRecordStore> store, Filter filter,
                                       Comparator comparator, bool keep_updated,
                                       std::shared_ptr<const bool> alive)
    : store_(std::move(store)), alive_(std::move(alive)), filter_(std::move(filter)),
      comparator_(std::move(comparator)), keep_updated_(keep_updated) {
    rebuild();
}

void JRecordEnumeration::require_open() const {
    if (alive_ && !*alive_) throw JavaThrow(kNotOpen, std::nullopt);
}

void JRecordEnumeration::reset() {
    require_open();
    pos_ = 0;
}

bool JRecordEnumeration::is_kept_updated() const {
    require_open();
    return keep_updated_;
}

void JRecordEnumeration::rebuild() {
    require_open();
    ids_.clear();
    for (const int id : store_->record_ids()) {
        if (filter_ && !filter_(store_->raw_record(id))) continue;
        ids_.push_back(id);
    }
    if (comparator_) {
        const JRecordStore& store = *store_;
        // Stable, so records the comparator considers equal keep their store order.
        std::stable_sort(ids_.begin(), ids_.end(), [this, &store](int a, int b) {
            return comparator_(store.raw_record(a), store.raw_record(b)) < 0;
        });
    }
    if (pos_ > ids_.size()) pos_ = ids_.size();
}

void JRecordEnumeration::set_keep_updated(bool on) {
    require_open();
    keep_updated_ = on;
    if (on) rebuild();
}

bool JRecordEnumeration::has_next() {
    require_open();
    sync();
    return pos_ < ids_.size();
}

bool JRecordEnumeration::has_previous() {
    require_open();
    sync();
    return pos_ > 0;
}

int JRecordEnumeration::next_record_id() {
    require_open();
    sync();
    if (pos_ >= ids_.size()) throw JavaThrow(kInvalidRecordId, std::nullopt);
    return ids_[pos_++];
}

RecordBytes JRecordEnumeration::next_record() {
    require_open();
    sync();
    if (pos_ >= ids_.size()) throw JavaThrow(kInvalidRecordId, std::nullopt);
    return store_->raw_record(ids_[pos_++]);
}

int JRecordEnumeration::previous_record_id() {
    require_open();
    sync();
    if (pos_ == 0) throw JavaThrow(kInvalidRecordId, std::nullopt);
    return ids_[--pos_];
}

RecordBytes JRecordEnumeration::previous_record() {
    require_open();
    sync();
    if (pos_ == 0) throw JavaThrow(kInvalidRecordId, std::nullopt);
    return store_->raw_record(ids_[--pos_]);
}

int JRecordEnumeration::num_records() {
    require_open();
    sync();
    return static_cast<int>(ids_.size());
}

// ---------------------------------------------------------------------------------------------
// JRecordStoreHandle
// ---------------------------------------------------------------------------------------------

JRecordStoreHandle::JRecordStoreHandle(std::shared_ptr<JRecordStore> store, RecordStores* owner)
    : store_(std::move(store)), owner_(owner) {}

std::shared_ptr<JRecordStore> JRecordStoreHandle::store() const {
    if (!open_) throw JavaThrow(kNotOpen, std::nullopt);
    return store_;
}

const std::string& JRecordStoreHandle::name() const {
    if (!open_) throw JavaThrow(kNotOpen, std::nullopt);
    return store_->name();
}

void JRecordStoreHandle::add_listener(const void* key, RecordObserver fn) {
    store();  // throws when closed
    remove_listener(key);
    listeners_.emplace_back(key, store_->add_observer(std::move(fn)));
}

void JRecordStoreHandle::remove_listener(const void* key) {
    for (auto it = listeners_.begin(); it != listeners_.end();) {
        if (it->first == key) {
            store_->remove_observer(it->second);
            it = listeners_.erase(it);
        } else {
            ++it;
        }
    }
}

void JRecordStoreHandle::close() {
    if (!open_) return;
    open_ = false;
    *alive_ = false;
    for (const auto& l : listeners_) store_->remove_observer(l.second);
    listeners_.clear();
    owner_->release(store_);
}

// ---------------------------------------------------------------------------------------------
// RecordStores
// ---------------------------------------------------------------------------------------------

RecordStores& RecordStores::instance() {
    static RecordStores stores;
    return stores;
}

void RecordStores::reset() {
    std::lock_guard<std::mutex> lock(mutex_);
    stores_.clear();
}

std::shared_ptr<JRecordStoreHandle> RecordStores::open(const std::string& name, bool create_if_necessary) {
    if (name.empty()) throw JavaThrow(kNotOpen, std::nullopt);
    std::lock_guard<std::mutex> lock(mutex_);

    std::shared_ptr<JRecordStore> store;
    const auto it = stores_.find(name);
    if (it != stores_.end()) {
        store = it->second;
    } else {
        std::optional<RecordBytes> saved = load ? load(name) : std::nullopt;
        if (!saved && !create_if_necessary) throw JavaThrow(kNotFound, name);

        // Persist through the registry; the store only knows that something changed.
        auto persist_fn = [this](JRecordStore& s) {
            if (save) save(s.name(), std::optional<RecordBytes>(s.serialize()));
        };
        store = std::make_shared<JRecordStore>(name, persist_fn);
        if (saved) store->deserialize(*saved);
        stores_[name] = store;
        if (!saved) store->close();  // a created store exists on disk from the start
    }
    ++store->open_count_;
    return std::make_shared<JRecordStoreHandle>(store, this);
}

void RecordStores::release(const std::shared_ptr<JRecordStore>& store) {
    std::lock_guard<std::mutex> lock(mutex_);
    if (store->open_count_ > 0) --store->open_count_;
    if (store->open_count_ > 0) return;
    // With no host persistence the registry holds the only copy, so the store stays cached.
    if (!save) return;
    const auto it = stores_.find(store->name());
    if (it == stores_.end() || it->second != store) return;  // already dropped by reset()
    stores_.erase(it);
    store->close();  // last handle closed: persist and forget the cached copy
}

std::vector<std::string> RecordStores::list() const {
    std::set<std::string> all;
    {
        std::lock_guard<std::mutex> lock(mutex_);
        for (const auto& kv : stores_) all.insert(kv.first);
    }
    if (list_persisted) {
        for (const auto& n : list_persisted()) {
            if (!n.empty()) all.insert(n);
        }
    }
    return std::vector<std::string>(all.begin(), all.end());
}

void RecordStores::remove(const std::string& name) {
    bool cached = false;
    {
        std::lock_guard<std::mutex> lock(mutex_);
        const auto it = stores_.find(name);
        if (it != stores_.end()) {
            if (it->second->open_count_ > 0) throw JavaThrow(kStoreException, name);
            stores_.erase(it);
            cached = true;
        }
    }
    if (!cached && (!load || !load(name))) throw JavaThrow(kNotFound, name);
    if (save) save(name, std::nullopt);
}

}  // namespace microemu::interp
