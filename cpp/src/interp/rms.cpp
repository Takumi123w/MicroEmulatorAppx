#include "interp/rms.hpp"

#include <algorithm>
#include <limits>
#include <set>

#include "interp/java_throw.hpp"

namespace microemu::interp {
namespace {

constexpr const char* kInvalidRecordId = "javax/microedition/rms/InvalidRecordIDException";
constexpr const char* kNotOpen = "javax/microedition/rms/RecordStoreNotOpenException";
constexpr const char* kNotFound = "javax/microedition/rms/RecordStoreNotFoundException";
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

JRecordStore::JRecordStore(std::string name, PersistFn persist) : name_(std::move(name)), persist_(std::move(persist)) {}

void JRecordStore::persist() {
    if (persist_) persist_(*this);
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
    persist();
    return id;
}

RecordBytes JRecordStore::get_record(int id) const {
    return records_[static_cast<std::size_t>(index_of(id))];
}

void JRecordStore::set_record(int id, const RecordBytes* data, int offset, int length) {
    const int i = index_of(id);
    records_[static_cast<std::size_t>(i)] = copy_record_data(data, offset, length);
    persist();
}

void JRecordStore::delete_record(int id) {
    const auto i = static_cast<std::size_t>(index_of(id));
    records_.erase(records_.begin() + static_cast<std::ptrdiff_t>(i));
    ids_.erase(ids_.begin() + static_cast<std::ptrdiff_t>(i));
    persist();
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

JRecordEnumeration::JRecordEnumeration(std::shared_ptr<const JRecordStore> store, Filter filter, Comparator comparator)
    : store_(std::move(store)) {
    for (const int id : store_->record_ids()) {
        if (filter && !filter(store_->raw_record(id))) continue;
        ids_.push_back(id);
    }
    if (!comparator) return;

    // Sort the records with the host comparator, then reorder ids to follow them by content.
    std::vector<RecordBytes> sorted;
    sorted.reserve(ids_.size());
    for (const int id : ids_) sorted.push_back(store_->raw_record(id));
    std::sort(sorted.begin(), sorted.end(),
              [&](const RecordBytes& a, const RecordBytes& b) { return comparator(a, b) < 0; });

    for (std::size_t i = 0; i < ids_.size(); ++i) {
        for (std::size_t j = i; j < ids_.size(); ++j) {
            if (store_->raw_record(ids_[j]) == sorted[i]) {
                std::swap(ids_[i], ids_[j]);
                break;
            }
        }
    }
}

int JRecordEnumeration::next_record_id() {
    if (!has_next()) throw JavaThrow(kInvalidRecordId, std::nullopt);
    return ids_[pos_++];
}

RecordBytes JRecordEnumeration::next_record() {
    if (!has_next()) throw JavaThrow(kInvalidRecordId, std::nullopt);
    return store_->raw_record(ids_[pos_++]);
}

RecordStores& RecordStores::instance() {
    static RecordStores stores;
    return stores;
}

void RecordStores::reset() {
    std::lock_guard<std::mutex> lock(mutex_);
    stores_.clear();
}

std::shared_ptr<JRecordStore> RecordStores::open(const std::string& name, bool create_if_necessary) {
    if (name.empty()) throw JavaThrow(kNotOpen, std::nullopt);
    std::lock_guard<std::mutex> lock(mutex_);
    const auto it = stores_.find(name);
    if (it != stores_.end()) return it->second;

    std::optional<RecordBytes> saved = load ? load(name) : std::nullopt;
    if (!saved && !create_if_necessary) throw JavaThrow(kNotFound, name);

    // Persist through the registry; the store only knows that something changed.
    auto persist_fn = [this](JRecordStore& s) {
        if (save) save(s.name(), std::optional<RecordBytes>(s.serialize()));
    };
    auto store = std::make_shared<JRecordStore>(name, persist_fn);
    if (saved) store->deserialize(*saved);
    stores_[name] = store;
    return store;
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
    bool existed;
    {
        std::lock_guard<std::mutex> lock(mutex_);
        existed = stores_.erase(name) > 0;
    }
    if (!existed && (!load || !load(name))) throw JavaThrow(kNotFound, name);
    if (save) save(name, std::nullopt);
}

}  // namespace microemu::interp
