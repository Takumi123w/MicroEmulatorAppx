// Checks for the class-file parser (port of ClassModel.cs). The fixture is javac output for
// Demo.java (see class_fixtures.hpp): extends Base, implements Runnable, a static constant, an
// instance field, a try/catch, and a string with non-ASCII and supplementary characters.
#include <cstdio>
#include <stdexcept>
#include <string>
#include <vector>

#include "class_fixtures.hpp"
#include "interp/class_model.hpp"
#include "interp/value.hpp"

using namespace microemu::interp;

static int failures = 0;
#define CHECK(cond)                                                              \
    do {                                                                         \
        if (!(cond)) {                                                           \
            std::fprintf(stderr, "FAIL %s:%d: %s\n", __FILE__, __LINE__, #cond); \
            ++failures;                                                          \
        }                                                                        \
    } while (0)

template <typename F>
static bool throws_format_error(F fn) {
    try {
        fn();
    } catch (const ClassFormatException&) {
        return true;
    }
    return false;
}

static std::shared_ptr<JClass> demo() {
    return ClassParser::parse(fixtures::kDemoClass, sizeof fixtures::kDemoClass);
}

static void test_header_and_hierarchy() {
    const auto c = demo();
    CHECK(c->name == "Demo");
    CHECK(c->super_name.has_value() && *c->super_name == "Base");
    CHECK(c->interfaces.size() == 1 && c->interfaces[0] == "java/lang/Runnable");
    CHECK(!c->is_interface);
    CHECK(!c->is_abstract);
}

static void test_fields() {
    const auto c = demo();
    // K is static final int = 42, folded into a ConstantValue.
    CHECK(c->statics.count("K") == 1);
    CHECK(c->statics.at("K").is_int() && c->statics.at("K").as_int() == 42);
    CHECK(c->typed_statics.count("K:I") == 1);
    CHECK(c->static_slot_map.count("K:I") == 1);
    // field is an instance field of type int, default 0 (not stored as a static).
    CHECK(c->inst_fields.size() == 1);
    if (c->inst_fields.size() == 1) {
        CHECK(c->inst_fields[0].first == "field");
        CHECK(c->inst_fields[0].second == "I");
    }
}

static void test_methods_and_code() {
    const auto c = demo();
    const JMethod* run = nullptr;
    const JMethod* greet = nullptr;
    for (const auto& m : c->methods) {
        if (m->name == "run") run = m.get();
        if (m->name == "greet") greet = m.get();
    }
    CHECK(run != nullptr && greet != nullptr);
    if (run) {
        CHECK(run->desc == "()V");
        CHECK(!run->is_static);
        CHECK(!run->code.empty());
        CHECK(run->max_locals >= 2);
        CHECK(run->handlers.size() == 1);
        if (run->handlers.size() == 1) {
            CHECK(run->handlers[0][0] < run->handlers[0][1]);  // start < end
            CHECK(run->handlers[0][3] != 0);                   // catch type is set
        }
        CHECK(run->owner == c.get());
    }
    if (greet) {
        CHECK(greet->is_static);
        CHECK(greet->ret == "Ljava/lang/String;");
        CHECK(greet->params.empty());
    }
}

static void test_string_constant_round_trip() {
    const auto c = demo();
    // The one string constant is "h\u00e9llo \u00e9 \U0001F600" (supplementary as a surrogate pair).
    std::u16string want = u"h\u00e9llo \u00e9 ";
    want.push_back(static_cast<char16_t>(0xD83D));
    want.push_back(static_cast<char16_t>(0xDE00));
    bool found = false;
    for (std::size_t i = 1; i < c->cp.size(); ++i) {
        if (c->cp[i].tag != 8) continue;
        const Value v = ClassParser::constant(c->cp, i);
        const auto* s = dynamic_cast<const StringObj*>(v.as_ref().get());
        if (s != nullptr && s->value == want) found = true;
    }
    CHECK(found);
}

static void test_descriptors_and_defaults() {
    const auto params = ClassParser::param_descs("(I[Ljava/lang/String;J[[D)V");
    CHECK(params.size() == 4);
    if (params.size() == 4) {
        CHECK(params[0] == "I");
        CHECK(params[1] == "[Ljava/lang/String;");
        CHECK(params[2] == "J");
        CHECK(params[3] == "[[D");
    }
    CHECK(ClassParser::param_descs("()V").empty());
    CHECK(ClassParser::is_wide_desc("J") && ClassParser::is_wide_desc("D"));
    CHECK(!ClassParser::is_wide_desc("I"));
    CHECK(ClassParser::default_value("J").is_long() && ClassParser::default_value("J").as_long() == 0);
    CHECK(ClassParser::default_value("F").is_float());
    CHECK(ClassParser::default_value("D").is_double());
    CHECK(ClassParser::default_value("Ljava/lang/Object;").is_null());
    CHECK(ClassParser::default_value("[I").is_null());
    CHECK(ClassParser::default_value("Z").is_int() && ClassParser::default_value("Z").as_int() == 0);
}

static void test_field_slot_layout_follows_superclass() {
    auto base = std::make_shared<JClass>("Base");
    base->inst_fields.emplace_back("b", "I");
    auto sub = std::make_shared<JClass>("Sub");
    sub->super = base;
    sub->inst_fields.emplace_back("s", "J");
    sub->ensure_field_slots();
    CHECK(sub->inst_slot_count == 2);
    CHECK(sub->field_slot_map.at("Base.b:I") == 0);  // inherited first
    CHECK(sub->field_slot_map.at("Sub.s:J") == 1);
    CHECK(sub->default_slot_values[1].is_long());
}

static void test_rejects_bad_input() {
    const std::uint8_t bad_magic[] = {0, 1, 2, 3, 0, 0, 0, 52};
    CHECK(throws_format_error([&] { (void)ClassParser::parse(bad_magic, sizeof bad_magic); }));
    CHECK(throws_format_error([&] { (void)ClassParser::parse(fixtures::kDemoClass, 40); }));
    CHECK(throws_format_error([&] { (void)ClassParser::parse(fixtures::kDemoClass, 0); }));
    const auto c = demo();
    // Class constants are resolved by the VM, so the parser-level helper rejects them.
    std::size_t class_idx = 0;
    for (std::size_t i = 1; i < c->cp.size(); ++i) {
        if (c->cp[i].tag == 7) {
            class_idx = i;
            break;
        }
    }
    CHECK(class_idx != 0);
    CHECK(throws_format_error([&] { (void)ClassParser::constant(c->cp, class_idx); }));
}

int main() {
    test_header_and_hierarchy();
    test_fields();
    test_methods_and_code();
    test_string_constant_round_trip();
    test_descriptors_and_defaults();
    test_field_slot_layout_follows_superclass();
    test_rejects_bad_input();
    if (failures == 0) std::printf("class_model_test: all checks passed\n");
    return failures == 0 ? 0 : 1;
}
