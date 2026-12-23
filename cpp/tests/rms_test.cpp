// Behavioural checks for the RMS port (Interp/Rms.cs).
#include <cstdio>
#include <initializer_list>
#include <map>
#include <memory>
#include <stdexcept>
#include <string>
#include <vector>

#include "interp/java_throw.hpp"
#include "interp/rms.hpp"

using namespace microemu::interp;

static int failures = 0;
#define CHECK(cond)                                                              \
    do {                                                                         \
        if (!(cond)) {                                                           \
            std::fprintf(stderr, "FAIL %s:%d: %s\n", __FILE__, __LINE__, #cond); \
            ++failures;                                                          \
        }                                                                        \
    } while (0)

// Runs fn and returns the Java class name it throws, or "" if it does not throw a JavaThrow.
template <typename F>
static std::string java_throw_of(F fn) {
    try {
        fn();
    } catch (const JavaThrow& t) {
        return t.class_name();
    }
    return "";
}

static const char* kNotOpenCls = "javax/microedition/rms/RecordStoreNotOpenException";
static const char* kNotFoundCls = "javax/microedition/rms/RecordStoreNotFoundException";
static const char* kStoreExCls = "javax/microedition/rms/RecordStoreException";
static const char* kInvalidIdCls = "javax/microedition/rms/InvalidRecordIDException";

static RecordBytes bytes(std::initializer_list<int> v) {
    RecordBytes out;
    for (int x : v) out.push_back(static_cast<std::uint8_t>(x));
    return out;
}

static void test_add_get_set_delete() {
    JRecordStore s("scores");
    const RecordBytes a = bytes({1, 2, 3});
    const int id1 = s.add_record(&a, 0, 3);
    const int id2 = s.add_record(nullptr, 0, 0);  // null with zero length is allowed
    CHECK(id1 == 1 && id2 == 2);
    CHECK(s.get_record(id1) == a);
    CHECK(s.get_record(id2).empty());
    CHECK(s.num_records() == 2);
    CHECK(s.record_size(id1) == 3);

    const RecordBytes b = bytes({9, 8, 7, 6});
    s.set_record(id1, &b, 1, 2);  // copies bytes 1..2
    CHECK(s.get_record(id1) == bytes({8, 7}));

    s.delete_record(id1);
    CHECK(s.num_records() == 1);
    CHECK(s.next_record_id() == 3);  // deleted ids are not reused
    CHECK(s.add_record(&a, 0, 1) == 3);
}

static void test_java_exceptions() {
    JRecordStore s("errs");
    const RecordBytes a = bytes({1});
    CHECK(java_throw_of([&] { (void)s.get_record(0); }) == kInvalidIdCls);
    CHECK(java_throw_of([&] { (void)s.get_record(42); }) == kInvalidIdCls);
    CHECK(java_throw_of([&] { (void)s.add_record(nullptr, 0, 1); }) == "java/lang/NullPointerException");
    CHECK(java_throw_of([&] { (void)s.add_record(&a, 0, 2); }) == "java/lang/ArrayIndexOutOfBoundsException");
    CHECK(java_throw_of([&] { (void)s.add_record(&a, -1, 1); }) == "java/lang/ArrayIndexOutOfBoundsException");
    CHECK(java_throw_of([&] { (void)s.add_record(&a, 0, -1); }) == "java/lang/ArrayIndexOutOfBoundsException");
}

static void test_serialize_round_trip_and_truncation() {
    JRecordStore s("rt");
    const RecordBytes a = bytes({0xAA, 0xBB}), b = bytes({0x01});
    s.add_record(&a, 0, 2);
    s.add_record(&b, 0, 1);
    const RecordBytes image = s.serialize();
    CHECK(image.size() == 4 + (4 + 4 + 2) + (4 + 4 + 1));

    JRecordStore t("rt2");
    t.deserialize(image);
    CHECK(t.num_records() == 2);
    CHECK(t.get_record(1) == a);
    CHECK(t.get_record(2) == b);
    CHECK(t.next_record_id() == 3);

    // A truncated image does not throw. Like BinaryReader.ReadBytes, the short last payload is kept
    // as whatever bytes remain (here none).
    JRecordStore partial("p");
    RecordBytes cut(image.begin(), image.end() - 1);
    partial.deserialize(cut);
    CHECK(partial.num_records() == 2);
    CHECK(partial.get_record(1) == a);
    CHECK(partial.raw_record(2).empty());

    // Empty input is ignored.
    JRecordStore empty("e");
    empty.deserialize({});
    CHECK(empty.num_records() == 0);
}

static void test_version_and_last_modified() {
    JRecordStore s("ver");
    CHECK(s.version() == 0);
    CHECK(s.last_modified() == 0);
    const RecordBytes a = bytes({1});
    const int id = s.add_record(&a, 0, 1);
    s.set_record(id, &a, 0, 1);
    s.delete_record(id);
    CHECK(s.version() == 3);
    CHECK(s.last_modified() > 0);
}

static void test_persistence_hooks_and_registry() {
    std::map<std::string, RecordBytes> disk;
    RecordStores reg;
    reg.load = [&](const std::string& n) -> std::optional<RecordBytes> {
        auto it = disk.find(n);
        if (it == disk.end()) return std::nullopt;
        return it->second;
    };
    reg.save = [&](const std::string& n, const std::optional<RecordBytes>& d) {
        if (d) disk[n] = *d;
        else disk.erase(n);
    };
    reg.list_persisted = [&] {
        std::vector<std::string> names;
        for (const auto& kv : disk) names.push_back(kv.first);
        return names;
    };

    CHECK(java_throw_of([&] { (void)reg.open("missing", false); }) == kNotFoundCls);
    CHECK(java_throw_of([&] { (void)reg.open("", true); }) == kNotOpenCls);

    auto h = reg.open("save", true);
    auto store = h->store();
    const RecordBytes a = bytes({5, 6});
    store->add_record(&a, 0, 2);
    CHECK(disk.count("save") == 1);  // add persists immediately
    CHECK(JRecordStore("tmp").serialize().size() == 4);

    // A second handle on the same open store shares it.
    auto h2 = reg.open("save", false);
    CHECK(h2->store().get() == store.get());

    // Closing one handle leaves the store usable through the other.
    h->close();
    CHECK(java_throw_of([&] { (void)h->store(); }) == kNotOpenCls);
    CHECK(h2->store()->num_records() == 1);
    CHECK(java_throw_of([&] { reg.remove("save"); }) == kStoreExCls);  // still open

    // Last close persists and drops the cached copy.
    h2->close();
    CHECK(java_throw_of([&] { (void)h2->store(); }) == kNotOpenCls);
    h2->close();  // idempotent

    // A new open loads the saved image into a fresh store object.
    auto reopened = reg.open("save", false);
    CHECK(reopened->store().get() != store.get());
    CHECK(reopened->store()->num_records() == 1);
    CHECK(reopened->store()->get_record(1) == a);

    // reset() drops the cache; the old handle is still open but a new open reads from disk.
    reg.reset();
    auto again = reg.open("save", false);
    CHECK(again->store()->get_record(1) == a);
    again->close();
    reopened->close();

    const auto names = reg.list();
    CHECK(names.size() == 1 && names[0] == "save");

    reg.remove("save");
    CHECK(disk.count("save") == 0);
    CHECK(java_throw_of([&] { reg.remove("save"); }) == kNotFoundCls);
}

static void test_listeners_and_handle_lifetime() {
    RecordStores reg;  // no host hooks: in-memory only
    auto h = reg.open("events", true);
    auto store = h->store();

    std::vector<std::string> log;
    int key = 0;
    h->add_listener(&key, [&log](RecordEvent ev, int id) {
        const char* tag = ev == RecordEvent::Added ? "A" : ev == RecordEvent::Changed ? "C" : "D";
        log.push_back(std::string(tag) + std::to_string(id));
    });
    const RecordBytes a = bytes({1});
    const int id = store->add_record(&a, 0, 1);
    store->set_record(id, &a, 0, 1);
    store->delete_record(id);
    CHECK((log == std::vector<std::string>{"A1", "C1", "D1"}));

    h->remove_listener(&key);
    store->add_record(&a, 0, 1);
    CHECK(log.size() == 3);

    // The same key replaces its observer rather than adding a second one.
    h->add_listener(&key, [&log](RecordEvent, int) { log.push_back("x"); });
    h->add_listener(&key, [&log](RecordEvent, int) { log.push_back("y"); });
    store->add_record(&a, 0, 1);
    CHECK(log.size() == 4 && log.back() == "y");

    // Removing the store while a handle is open is refused.
    CHECK(java_throw_of([&] { reg.remove("events"); }) == kStoreExCls);

    // Closing the handle drops its listeners; the store itself is not touched.
    h->close();
    store->add_record(&a, 0, 1);
    CHECK(log.size() == 4);
    CHECK(java_throw_of([&] { h->add_listener(&key, [](RecordEvent, int) {}); }) == kNotOpenCls);
    CHECK(java_throw_of([&] { (void)h->name(); }) == kNotOpenCls);

    // A store outlives its last handle (MIDP): with no host persistence the registry keeps the only
    // copy, so it is still listed, reopening sees its records, and it can then be deleted.
    CHECK(reg.list() == std::vector<std::string>{"events"});
    auto reopened = reg.open("events", false);
    CHECK(reopened->store()->record_ids().size() == 3);
    reopened->close();
    reg.remove("events");
    CHECK(reg.list().empty());
}

static void test_enumeration_filter_and_comparator() {
    auto store = std::make_shared<JRecordStore>("enum");
    const RecordBytes r1 = bytes({30}), r2 = bytes({10}), r3 = bytes({20}), r4 = bytes({99});
    store->add_record(&r1, 0, 1);
    store->add_record(&r2, 0, 1);
    store->add_record(&r3, 0, 1);
    store->add_record(&r4, 0, 1);

    // Filter drops 99.
    JRecordEnumeration filtered(store, [](const RecordBytes& r) { return r[0] != 99; }, nullptr);
    CHECK(filtered.num_records() == 3);

    // Comparator orders by content: 10, 20, 30, 99 (ids 2, 3, 1, 4).
    JRecordEnumeration sorted(store, nullptr, [](const RecordBytes& a, const RecordBytes& b) {
        return static_cast<int>(a[0]) - static_cast<int>(b[0]);
    });
    CHECK(sorted.next_record() == bytes({10}));
    CHECK(sorted.next_record() == bytes({20}));
    CHECK(sorted.has_next());
    sorted.reset();
    CHECK(sorted.next_record_id() == 2);
    CHECK(java_throw_of([&] {
              JRecordEnumeration e(store, [](const RecordBytes&) { return false; }, nullptr);
              (void)e.next_record();
          }) == kInvalidIdCls);
}

static void test_enumeration_previous_and_keep_updated() {
    auto store = std::make_shared<JRecordStore>("enum2");
    const RecordBytes r = bytes({7});
    store->add_record(&r, 0, 1);  // id 1
    store->add_record(&r, 0, 1);  // id 2

    JRecordEnumeration en(store, nullptr, nullptr);
    CHECK(en.num_records() == 2);
    CHECK(!en.has_previous());
    CHECK(en.next_record_id() == 1);
    CHECK(en.has_previous());
    CHECK(en.previous_record_id() == 1);
    CHECK(java_throw_of([&] { (void)en.previous_record(); }) == kInvalidIdCls);

    // A snapshot ignores changes until rebuild().
    store->add_record(&r, 0, 1);  // id 3
    CHECK(en.num_records() == 2);
    en.rebuild();
    CHECK(en.num_records() == 3);

    // keepUpdated follows changes without an explicit rebuild.
    CHECK(!en.is_kept_updated());
    en.set_keep_updated(true);
    CHECK(en.is_kept_updated());
    store->delete_record(2);
    CHECK(en.num_records() == 2);
    en.set_keep_updated(false);
    store->add_record(&r, 0, 1);  // id 4
    CHECK(en.num_records() == 2);
}

static void test_enumeration_after_handle_close() {
    // MIDP: an enumeration made from an open handle throws RecordStoreNotOpenException once that
    // handle is closed, not just when the store is deleted.
    RecordStores reg;  // no host hooks: in-memory only
    auto handle = reg.open("closeenum", true);
    const RecordBytes r1 = bytes({1});
    handle->store()->add_record(&r1, 0, 1);
    auto store = handle->store();
    auto en = std::make_shared<JRecordEnumeration>(store, nullptr, nullptr, false, handle->alive());
    CHECK(en->num_records() == 1);
    CHECK(en->has_next());
    handle->close();
    CHECK(java_throw_of([&] { (void)en->num_records(); }) == kNotOpenCls);
    CHECK(java_throw_of([&] { (void)en->has_next(); }) == kNotOpenCls);
    CHECK(java_throw_of([&] { (void)en->next_record(); }) == kNotOpenCls);
    CHECK(java_throw_of([&] { en->reset(); }) == kNotOpenCls);
    CHECK(java_throw_of([&] { en->set_keep_updated(true); }) == kNotOpenCls);
    // destroy() stays a no-op, and an enumeration without a handle is unaffected.
    en->destroy();
    JRecordEnumeration free_en(store, nullptr, nullptr);
    CHECK(free_en.num_records() == 1);
}

int main() {
    test_add_get_set_delete();
    test_java_exceptions();
    test_serialize_round_trip_and_truncation();
    test_version_and_last_modified();
    test_persistence_hooks_and_registry();
    test_listeners_and_handle_lifetime();
    test_enumeration_filter_and_comparator();
    test_enumeration_previous_and_keep_updated();
    test_enumeration_after_handle_close();
    if (failures == 0) std::printf("rms_test: all checks passed\n");
    return failures == 0 ? 0 : 1;
}
