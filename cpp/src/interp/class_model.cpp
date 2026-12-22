#include "interp/class_model.hpp"

#include <cstring>
#include <string>

namespace microemu::interp {
namespace {

// Big-endian reader over a byte range (class files are big-endian), with modified UTF-8.
// Reads past the end throw ClassFormatException instead of indexing out of range.
class BigEndianReader {
public:
    BigEndianReader(const std::uint8_t* data, std::size_t size) : data_(data), size_(size) {}

    std::size_t remaining() const noexcept { return size_ - pos_; }

    std::uint8_t u1() {
        need(1);
        return data_[pos_++];
    }

    std::uint16_t u2() {
        need(2);
        const auto v = static_cast<std::uint16_t>((data_[pos_] << 8) | data_[pos_ + 1]);
        pos_ += 2;
        return v;
    }

    std::uint32_t u4() {
        need(4);
        const std::uint32_t v = (static_cast<std::uint32_t>(data_[pos_]) << 24) |
                                (static_cast<std::uint32_t>(data_[pos_ + 1]) << 16) |
                                (static_cast<std::uint32_t>(data_[pos_ + 2]) << 8) |
                                static_cast<std::uint32_t>(data_[pos_ + 3]);
        pos_ += 4;
        return v;
    }

    std::int32_t i4() { return static_cast<std::int32_t>(u4()); }

    std::int64_t i8() {
        const std::uint64_t hi = u4();
        const std::uint64_t lo = u4();
        return static_cast<std::int64_t>((hi << 32) | lo);
    }

    float f4() {
        const std::uint32_t bits = u4();
        float f;
        std::memcpy(&f, &bits, sizeof f);
        return f;
    }

    double f8() {
        const auto bits = static_cast<std::uint64_t>(i8());
        double d;
        std::memcpy(&d, &bits, sizeof d);
        return d;
    }

    std::vector<std::uint8_t> bytes(std::size_t n) {
        need(n);
        std::vector<std::uint8_t> out(data_ + pos_, data_ + pos_ + n);
        pos_ += n;
        return out;
    }

    // Java DataInput.readUTF: 2-byte length, then modified UTF-8 (NUL as C0 80, supplementary as surrogate pairs).
    std::string modified_utf8() {
        const std::size_t len = u2();
        need(len);
        // Store as UTF-8 in CpEntry::utf8 so names stay byte strings; decode the code units to UTF-8.
        std::string out;
        std::size_t p = pos_;
        const std::size_t end = pos_ + len;
        while (p < end) {
            const std::uint32_t c = data_[p];
            std::uint32_t unit;
            if (c < 0x80) {
                unit = c;
                p += 1;
            } else if ((c & 0xE0) == 0xC0) {
                if (p + 1 >= end) throw ClassFormatException("truncated modified UTF-8");
                unit = ((c & 0x1F) << 6) | (data_[p + 1] & 0x3F);
                p += 2;
            } else {
                if (p + 2 >= end) throw ClassFormatException("truncated modified UTF-8");
                unit = ((c & 0x0F) << 12) | ((data_[p + 1] & 0x3F) << 6) | (data_[p + 2] & 0x3F);
                p += 3;
            }
            append_utf8(out, unit);
        }
        pos_ = end;
        return out;
    }

private:
    void need(std::size_t n) const {
        if (n > size_ - pos_) throw ClassFormatException("truncated class file");
    }

    static void append_utf8(std::string& out, std::uint32_t cp) {
        if (cp < 0x80) {
            out.push_back(static_cast<char>(cp));
        } else if (cp < 0x800) {
            out.push_back(static_cast<char>(0xC0 | (cp >> 6)));
            out.push_back(static_cast<char>(0x80 | (cp & 0x3F)));
        } else {
            out.push_back(static_cast<char>(0xE0 | (cp >> 12)));
            out.push_back(static_cast<char>(0x80 | ((cp >> 6) & 0x3F)));
            out.push_back(static_cast<char>(0x80 | (cp & 0x3F)));
        }
    }

    const std::uint8_t* data_;
    std::size_t size_;
    std::size_t pos_ = 0;
};

// Inverse of BigEndianReader::append_utf8: 1-3 byte sequences back to UTF-16 code units.
// Lone surrogates are encoded as 3-byte sequences, so they round-trip unchanged.
std::u16string utf8_to_utf16(const std::string& in) {
    std::u16string out;
    out.reserve(in.size());
    for (std::size_t p = 0; p < in.size();) {
        const auto c = static_cast<std::uint8_t>(in[p]);
        if (c < 0x80) {
            out.push_back(static_cast<char16_t>(c));
            p += 1;
        } else if ((c & 0xE0) == 0xC0 && p + 1 < in.size()) {
            out.push_back(static_cast<char16_t>(((c & 0x1F) << 6) | (in[p + 1] & 0x3F)));
            p += 2;
        } else if (p + 2 < in.size()) {
            out.push_back(static_cast<char16_t>(((c & 0x0F) << 12) | ((in[p + 1] & 0x3F) << 6) | (in[p + 2] & 0x3F)));
            p += 3;
        } else {
            throw ClassFormatException("bad UTF-8 in constant pool");
        }
    }
    return out;
}

void read_bootstrap_methods(JClass& c, const std::vector<std::uint8_t>& ab) {
    BigEndianReader bd(ab.data(), ab.size());
    const std::size_t num = bd.u2();
    c.bootstrap_methods.clear();
    c.bootstrap_methods.reserve(num);
    for (std::size_t i = 0; i < num; ++i) {
        std::vector<int> entry;
        entry.push_back(bd.u2());
        const std::size_t nargs = bd.u2();
        for (std::size_t j = 0; j < nargs; ++j) entry.push_back(bd.u2());
        c.bootstrap_methods.push_back(std::move(entry));
    }
}

void read_code(JMethod& m, const std::vector<std::uint8_t>& ab) {
    BigEndianReader cd(ab.data(), ab.size());
    m.max_stack = cd.u2();
    m.max_locals = cd.u2();
    const auto code_len = static_cast<std::size_t>(cd.u4());
    m.code = cd.bytes(code_len);
    const std::size_t ne = cd.u2();
    m.handlers.clear();
    m.handlers.reserve(ne);
    for (std::size_t i = 0; i < ne; ++i) {
        std::array<int, 4> h{};
        for (int k = 0; k < 4; ++k) h[k] = cd.u2();
        m.handlers.push_back(h);
    }
}

}  // namespace

void JClass::ensure_field_slots() {
    if (field_slot_ready_.load(std::memory_order_acquire)) return;
    std::lock_guard<std::mutex> lock(slot_map_mutex_);
    if (field_slot_ready_.load(std::memory_order_relaxed)) return;

    // Superclass fields come first, so a subclass slot never shadows an inherited one.
    std::vector<JClass*> chain;
    for (JClass* k = this; k != nullptr; k = k->super.get()) chain.push_back(k);
    std::map<std::string, std::size_t> map;
    std::vector<Value> defaults;
    for (auto it = chain.rbegin(); it != chain.rend(); ++it) {
        JClass* k = *it;
        for (const auto& f : k->inst_fields) {
            const std::string skey = k->name + "." + f.first + ":" + f.second;
            if (map.find(skey) == map.end()) {
                map[skey] = defaults.size();
                defaults.push_back(ClassParser::default_value(f.second));
            }
        }
    }
    default_slot_values = std::move(defaults);
    inst_slot_count = default_slot_values.size();
    field_slot_map = std::move(map);
    field_slot_ready_.store(true, std::memory_order_release);
}

std::shared_ptr<JClass> ClassParser::parse(const std::uint8_t* data, std::size_t size) {
    BigEndianReader d(data, size);
    if (d.u4() != 0xCAFEBABEu) throw ClassFormatException("not a class file");
    d.u2();  // minor
    d.u2();  // major
    const std::size_t n = d.u2();
    std::vector<CpEntry> cp(n);
    for (std::size_t i = 1; i < n; ++i) {
        CpEntry& e = cp[i];
        e.tag = d.u1();
        switch (e.tag) {
            case 1: e.utf8 = d.modified_utf8(); break;
            case 3: e.i32 = d.i4(); break;
            case 4: e.f32 = d.f4(); break;
            case 5: e.i64 = d.i8(); ++i; break;  // takes two slots
            case 6: e.f64 = d.f8(); ++i; break;  // takes two slots
            case 7:
            case 8:
            case 16:
            case 19:
            case 20: e.a = d.u2(); break;
            case 9:
            case 10:
            case 11:
            case 12:
            case 17:
            case 18:
                e.a = d.u2();
                e.b = d.u2();
                break;
            case 15:
                e.a = d.u1();
                e.b = d.u2();
                break;
            default: throw ClassFormatException("bad constant tag " + std::to_string(e.tag));
        }
    }

    const std::uint16_t class_acc = d.u2();
    const std::string name = class_name(cp, d.u2());
    auto c = std::make_shared<JClass>(name);
    c->cp = cp;
    c->is_interface = (class_acc & 0x0200) != 0;
    c->is_abstract = (class_acc & 0x0400) != 0;
    c->is_enum = (class_acc & 0x4000) != 0;

    const std::uint16_t sup = d.u2();
    if (sup != 0) c->super_name = class_name(cp, sup);
    const std::size_t ni = d.u2();
    for (std::size_t k = 0; k < ni; ++k) c->interfaces.push_back(class_name(cp, d.u2()));

    const std::size_t nf = d.u2();
    for (std::size_t k = 0; k < nf; ++k) {
        const std::uint16_t acc = d.u2();
        const std::string fname = cp.at(d.u2()).utf8;
        const std::string fdesc = cp.at(d.u2()).utf8;
        std::optional<Value> cv;
        const std::size_t na = d.u2();
        for (std::size_t a = 0; a < na; ++a) {
            const std::string an = cp.at(d.u2()).utf8;
            const auto len = static_cast<std::size_t>(d.u4());
            const auto ab = d.bytes(len);
            if (an == "ConstantValue") {
                if (ab.size() < 2) throw ClassFormatException("bad ConstantValue");
                cv = constant(cp, static_cast<std::size_t>((ab[0] << 8) | ab[1]));
            }
        }
        if ((acc & 0x0008) != 0) {
            Value val = cv ? *cv : ClassParser::default_value(fdesc);
            const std::string tkey = fname + ":" + fdesc;
            c->statics[fname] = val;
            c->typed_statics[tkey] = val;
            c->static_slot_map[tkey] = c->static_slots.size();
            c->static_slots.push_back(val);
        } else {
            c->inst_fields.emplace_back(fname, fdesc);
        }
    }

    const std::size_t nm = d.u2();
    for (std::size_t k = 0; k < nm; ++k) {
        const std::uint16_t acc = d.u2();
        auto m = std::make_shared<JMethod>();
        m->owner = c.get();
        m->name = cp.at(d.u2()).utf8;
        m->desc = cp.at(d.u2()).utf8;
        m->is_static = (acc & 0x0008) != 0;
        m->is_synchronized = (acc & 0x0020) != 0;
        m->params = param_descs(m->desc);
        m->ret = m->desc.substr(m->desc.find(')') + 1);
        const std::size_t na = d.u2();
        for (std::size_t a = 0; a < na; ++a) {
            const std::string an = cp.at(d.u2()).utf8;
            const auto len = static_cast<std::size_t>(d.u4());
            const auto ab = d.bytes(len);
            if (an == "Code") read_code(*m, ab);
        }
        m->cp_refs.resize(n);
        c->methods.push_back(std::move(m));
    }

    if (d.remaining() >= 2) {
        const std::size_t nca = d.u2();
        for (std::size_t a = 0; a < nca && d.remaining() >= 6; ++a) {
            const std::string an = cp.at(d.u2()).utf8;
            const auto len = static_cast<std::size_t>(d.u4());
            if (len > d.remaining()) break;
            const auto ab = d.bytes(len);
            if (an == "BootstrapMethods") read_bootstrap_methods(*c, ab);
        }
    }
    return c;
}

const std::string& ClassParser::class_name(const std::vector<CpEntry>& cp, std::size_t idx) {
    return cp.at(cp.at(idx).a).utf8;
}

Value ClassParser::constant(const std::vector<CpEntry>& cp, std::size_t idx) {
    const CpEntry& e = cp.at(idx);
    switch (e.tag) {
        case 3: return Value(e.i32);
        case 4: return Value(e.f32);
        case 5: return Value(e.i64);
        case 6: return Value(e.f64);
        case 8: {
            // Decode the stored modified-UTF-8 name back to UTF-16 units for a java.lang.String.
            return Value(Ref(std::make_shared<StringObj>(utf8_to_utf16(cp.at(e.a).utf8))));
        }
        case 7: throw ClassFormatException("class constant must be resolved by the VM");
        default: throw ClassFormatException("bad ldc constant tag " + std::to_string(e.tag));
    }
}

Value ClassParser::default_value(const std::string& d) {
    switch (d.at(0)) {
        case 'J': return Value(std::int64_t{0});
        case 'F': return Value(0.0f);
        case 'D': return Value(0.0);
        case 'L':
        case '[': return Value();
        default: return Value(std::int32_t{0});
    }
}

std::vector<std::string> ClassParser::param_descs(const std::string& desc) {
    std::vector<std::string> out;
    std::size_t i = 1;
    while (desc.at(i) != ')') {
        const std::size_t start = i;
        while (desc.at(i) == '[') ++i;
        if (desc.at(i) == 'L') {
            const std::size_t semi = desc.find(';', i);
            if (semi == std::string::npos) throw ClassFormatException("bad method descriptor");
            i = semi + 1;
        } else {
            ++i;
        }
        out.push_back(desc.substr(start, i - start));
    }
    return out;
}

}  // namespace microemu::interp
