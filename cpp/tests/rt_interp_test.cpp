// rt (Runtime/src) behaviour that needs real bytecode: filter streams over interpreted streams,
// DataOutputStream.size() semantics, and java.lang.Enum through compiled user enums.
#include <cstdio>
#include <memory>
#include <string>
#include <vector>

#include "interp/class_model.hpp"
#include "interp/class_table.hpp"
#include "interp/host_bridge.hpp"
#include "interp/java_throw.hpp"
#include "interp/vm.hpp"
#include "vm_fixtures.hpp"

using namespace microemu::interp;

namespace {
std::shared_ptr<ClassTable> load_program() {
    auto table = std::make_shared<ClassTable>();
    for (const auto& c : fixtures::kClasses) {
        table->add(ClassParser::parse(c.data, c.size));
    }
    table->link();
    return table;
}
}  // namespace

static int failures = 0;
#define CHECK_EQ(actual, expected)                                                        \
    do {                                                                                  \
        const auto a_ = (actual);                                                         \
        const auto e_ = (expected);                                                       \
        if (!(a_ == e_)) {                                                                \
            std::fprintf(stderr, "FAIL %s:%d: %s == %lld (got %lld)\n", __FILE__, __LINE__, \
                         #actual, static_cast<long long>(e_), static_cast<long long>(a_)); \
            ++failures;                                                                   \
        }                                                                                 \
    } while (0)

int main() {
    auto table = load_program();
    LibraryHost host;
    Vm vm(*table, host);
    auto run_int = [&](const char* name) {
        return vm.invoke_static("RtStreams", name, "()I", {}).as_int();
    };
    try {
        CHECK_EQ(run_int("dosOverInterpretedSink"), 1212);
    } catch (const std::exception& e) {
        std::fprintf(stderr, "FAIL dosOverInterpretedSink threw: %s\n", e.what());
        ++failures;
    }
    try {
        CHECK_EQ(run_int("dosSizeIgnoresPriorData"), 12);
    } catch (const std::exception& e) {
        std::fprintf(stderr, "FAIL dosSizeIgnoresPriorData threw: %s\n", e.what());
        ++failures;
    }
    try {
        CHECK_EQ(run_int("enumBase"), 1312);
    } catch (const std::exception& e) {
        std::fprintf(stderr, "FAIL enumBase threw: %s\n", e.what());
        ++failures;
    }
    // Expected output comes from the JDK running the same program (see tests/interp_programs).
    try {
        const Value out = vm.invoke_static("RtCollections", "run", "()Ljava/lang/String;", {});
        const std::u16string got = jstring_value(out);
        const std::string want = "4,z,3,-1;a|z|b|c|;truefalse;z|B|;zBtrue;4false;4;45;4;EE;true31-1zz2;E;truev12v1btruetruetruev211;0true;abcd12true32.5nullxyz23;32zyxllun5.23eurt21dcbaeslaf282;Z2zyx;00;truetruefalse;ok;NN;-1170105035,3,-5843495416241995736,false,0.9420735,0.27707849007413665;30;-103 23 15 -69 24 ";
        std::u16string want16(want.begin(), want.end());
        if (got != want16) {
            std::string g(got.begin(), got.end());
            std::fprintf(stderr, "FAIL RtCollections.run:\n  got  %s\n  want %s\n", g.c_str(), want.c_str());
            ++failures;
        }
    } catch (const std::exception& e) {
        std::fprintf(stderr, "FAIL RtCollections.run threw: %s\n", e.what());
        ++failures;
    }
    // Timer / TimerTask validation and messages (Runtime/src/java/util), expected from the JDK.
    try {
        const Value out = vm.invoke_static("RtTimer", "run", "()Ljava/lang/String;", {});
        const std::u16string got = jstring_value(out);
        const std::string want = "Negative delay.|Non-positive period.;Task already scheduled or cancelled;truefalse;false;Timer already cancelled.";
        std::u16string want16(want.begin(), want.end());
        if (got != want16) {
            std::string g(got.begin(), got.end());
            std::fprintf(stderr, "FAIL RtTimer.run:\n  got  %s\n  want %s\n", g.c_str(), want.c_str());
            ++failures;
        }
    } catch (const std::exception& e) {
        std::fprintf(stderr, "FAIL RtTimer.run threw: %s\n", e.what());
        ++failures;
    }
    // Hashtable iteration order and rehash behaviour, expected from a JVM run of Runtime/src/java/util/Hashtable.java.
    try {
        const Value out = vm.invoke_static("RtHashOrder", "run", "()Ljava/lang/String;", {});
        const std::u16string got = jstring_value(out);
        const std::string want = "30:0,95,50,145,5,100,55,10,105,60,15,110,65,20,115,70,25,120,75,30,125,80,35,130,85,40,135,90,45,140,/v0,v19,v10,v29,v1,v20,v11,v2,v21,v12,v3,v22,v13,v4,v23,v14,v5,v24,v15,v6,v25,v16,v7,v26,v17,v8,v27,v18,v9,v28,;30:0,95,50,145,5,100,7,55,105,60,15,110,65,20,115,70,25,120,75,30,125,80,35,130,85,40,135,90,45,140,/v0,v19,v10,v29,v1,v20,y,v11,v21,v12,v3,v22,v13,v4,v23,v14,v5,v24,v15,v6,v25,v16,v7,v26,v17,v8,v27,v18,v9,v28,;8:zeta,gamma,beta,alpha,theta,delta,epsilon,eta,/w5,w2,w1,w0,w7,w3,w4,w6,;12:K0,K10,K7,K4,K1,K11,K8,K5,K2,K9,K6,K3,/k0,k10,k7,k4,k1,k11,k8,k5,k2,k9,k6,k3,;truefalsetrue;k11;NNcapacity -1;0true/";
        std::u16string want16(want.begin(), want.end());
        if (got != want16) {
            std::string g(got.begin(), got.end());
            std::fprintf(stderr, "FAIL RtHashOrder.run:\n  got  %s\n  want %s\n", g.c_str(), want.c_str());
            ++failures;
        }
    } catch (const std::exception& e) {
        std::fprintf(stderr, "FAIL RtHashOrder.run threw: %s\n", e.what());
        ++failures;
    }
    // MIDlet RecordFilter / RecordComparator callbacks through RMS. Records 30,10,99,20: the filter drops
    // 99, the comparator sorts the rest, and the enumeration reports RecordStoreNotOpenException after close.
    try {
        const Value out = vm.invoke_static("RtRecords", "run", "()Ljava/lang/String;", {});
        const std::u16string got = jstring_value(out);
        const std::string want = "3:10,20,30,truetrue;N";
        std::u16string want16(want.begin(), want.end());
        if (got != want16) {
            std::string g(got.begin(), got.end());
            std::fprintf(stderr, "FAIL RtRecords.run:\n  got  %s\n  want %s\n", g.c_str(), want.c_str());
            ++failures;
        }
    } catch (const std::exception& e) {
        std::fprintf(stderr, "FAIL RtRecords.run threw: %s\n", e.what());
        ++failures;
    }
    // Periodic Timer task: runs while scheduled, stops after cancel (timing-dependent counts, so
    // only these properties are asserted).
    try {
        const Value out = vm.invoke_static("RtTimerRun", "run", "()Ljava/lang/String;", {});
        const std::u16string got = jstring_value(out);
        const std::string want = "ran:stopped";
        std::u16string want16(want.begin(), want.end());
        if (got != want16) {
            std::string g(got.begin(), got.end());
            std::fprintf(stderr, "FAIL RtTimerRun.run: got %s, want %s\n", g.c_str(), want.c_str());
            ++failures;
        }
    } catch (const std::exception& e) {
        std::fprintf(stderr, "FAIL RtTimerRun.run threw: %s\n", e.what());
        ++failures;
    }
    if (failures == 0) std::printf("rt interp: all checks passed\n");
    return failures == 0 ? 0 : 1;
}
