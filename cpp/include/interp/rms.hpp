// Port of uwp-template/Interp/Rms.cs: in-memory javax.microedition.rms with optional host
// persistence. The host installs load/save/list callbacks (MainPage wires them to the app's local
// folder). Record payloads are byte vectors; a null payload is passed as nullptr.
#pragma once

#include <cstdint>
#include <functional>
#include <map>
#include <memory>
#include <mutex>
#include <optional>
#include <string>
#include <vector>

namespace microemu::interp {

using RecordBytes = std::vector<std::uint8_t>;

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

    void close() { persist(); }

    RecordBytes serialize() const;
    // Loads a serialized image. Malformed or truncated input keeps whatever was read before the fault.
    void deserialize(const RecordBytes& data);

private:
    int index_of(int id) const;
    void persist();

    std::string name_;
    std::vector<RecordBytes> records_;
    std::vector<int> ids_;
    int next_id_ = 1;
    PersistFn persist_;
};

// javax.microedition.rms.RecordEnumeration. The filter and comparator are host callbacks; the VM
// port supplies them by invoking the MIDlet's RecordFilter / RecordComparator objects.
class JRecordEnumeration {
public:
    using Filter = std::function<bool(const RecordBytes&)>;
    using Comparator = std::function<int(const RecordBytes&, const RecordBytes&)>;

    JRecordEnumeration(std::shared_ptr<const JRecordStore> store, Filter filter, Comparator comparator);

    bool has_next() const noexcept { return pos_ < ids_.size(); }
    int next_record_id();
    RecordBytes next_record();
    int num_records() const noexcept { return static_cast<int>(ids_.size()); }
    void reset() noexcept { pos_ = 0; }
    void destroy() noexcept {}

private:
    std::shared_ptr<const JRecordStore> store_;
    std::vector<int> ids_;
    std::size_t pos_ = 0;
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
    std::shared_ptr<JRecordStore> open(const std::string& name, bool create_if_necessary);
    // Sorted, unique store names (open stores plus persisted ones).
    std::vector<std::string> list() const;
    void remove(const std::string& name);

private:
    mutable std::mutex mutex_;
    std::map<std::string, std::shared_ptr<JRecordStore>> stores_;
};

}  // namespace microemu::interp
