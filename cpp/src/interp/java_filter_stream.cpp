// Native port of the java.io filter streams from Runtime/src when they wrap a user-defined
// (interpreted) InputStream / OutputStream: DataInputStream, DataOutputStream, InputStreamReader.
// Byte-buffer-backed streams use the JStreamObj fast path in libraries.cpp instead.
#include <cmath>
#include <cstdint>
#include <cstring>
#include <limits>
#include <memory>
#include <string>
#include <vector>

#include "interp/java_throw.hpp"
#include "interp/libraries.hpp"
#include "interp/object_model.hpp"
#include "interp/runtime_objects.hpp"
#include "interp/vm.hpp"

namespace microemu::interp {
namespace {

std::int32_t bool_v(bool b) { return b ? 1 : 0; }
bool truthy(const Value& v) { return as_int(v) != 0; }

Value invoke(Vm& vm, const Value& inner, const char* owner, const char* name, const char* desc,
             std::vector<Value> args) {
    if (inner.is_null()) throw JavaThrow("java/lang/NullPointerException", owner);
    return vm.invoke_virtual_internal(182, inner, owner, name, desc, std::move(args));
}

std::int32_t read_byte(Vm& vm, const JFilterStreamObj& fs) {
    return as_int(invoke(vm, fs.inner, "java/io/InputStream", "read", "()I", {}));
}

void write_byte(Vm& vm, JFilterStreamObj& fs, std::uint8_t b) {
    invoke(vm, fs.inner, "java/io/OutputStream", "write", "(I)V",
           {Value(static_cast<std::int32_t>(b))});
    ++fs.written;
}

void put_be(Vm& vm, JFilterStreamObj& fs, std::uint64_t v, int n) {
    for (int i = n - 1; i >= 0; --i) {
        write_byte(vm, fs, static_cast<std::uint8_t>((v >> (i * 8)) & 0xFF));
    }
}

std::int32_t byte_array_length(const Value& v) {
    if (!v.is_ref() || !v.as_ref()) return -1;
    if (auto* ba = dynamic_cast<ByteArray*>(v.as_ref().get())) return static_cast<int>(ba->data.size());
    if (auto* a = dynamic_cast<ArrayObj*>(v.as_ref().get()); a && a->component == 'B') {
        return static_cast<int>(a->length());
    }
    return -1;
}

void check_range(int off, int len, int size, const char* what) {
    if (off < 0 || len < 0 || off > size - len) throw JavaThrow("java/lang/IndexOutOfBoundsException", what);
}

void set_byte(const Value& dst, int idx, std::uint8_t b) {
    if (auto* ba = dynamic_cast<ByteArray*>(dst.as_ref().get())) {
        ba->data[static_cast<std::size_t>(idx)] = static_cast<std::int8_t>(b);
    } else if (auto* a = dynamic_cast<ArrayObj*>(dst.as_ref().get())) {
        a->elements[static_cast<std::size_t>(idx)] = Value(static_cast<std::int32_t>(static_cast<std::int8_t>(b)));
    }
}

std::uint8_t get_byte(const Value& src, int idx) {
    if (auto* ba = dynamic_cast<ByteArray*>(src.as_ref().get())) {
        return static_cast<std::uint8_t>(ba->data[static_cast<std::size_t>(idx)]);
    }
    auto* a = dynamic_cast<ArrayObj*>(src.as_ref().get());
    return static_cast<std::uint8_t>(as_int(a->elements[static_cast<std::size_t>(idx)]));
}

// DataInputStream.readFully: loops over in.read(b, off + n, len - n), throwing EOFException.
void read_fully(Vm& vm, JFilterStreamObj& fs, const Value& dst, int off, int len) {
    const int size = byte_array_length(dst);
    if (size < 0) throw JavaThrow("java/lang/NullPointerException", "DataInputStream.readFully");
    check_range(off, len, size, "DataInputStream.readFully");
    int n = 0;
    while (n < len) {
        const std::int32_t count = as_int(invoke(vm, fs.inner, "java/io/InputStream", "read", "([BII)I",
                                                 {dst, Value(off + n), Value(len - n)}));
        if (count < 0) throw JavaThrow("java/io/EOFException", "DataInputStream.readFully");
        n += count;
    }
}

std::uint64_t read_uint(Vm& vm, JFilterStreamObj& fs, int n) {
    auto buf = std::make_shared<ByteArray>(static_cast<std::size_t>(n));
    read_fully(vm, fs, Value(Ref(buf)), 0, n);
    std::uint64_t v = 0;
    for (int i = 0; i < n; ++i) v = (v << 8) | static_cast<std::uint8_t>(buf->data[static_cast<std::size_t>(i)]);
    return v;
}

std::int32_t input_read_byte(Vm& vm, JFilterStreamObj& fs, const char* what) {
    const std::int32_t c = read_byte(vm, fs);
    if (c < 0) throw JavaThrow("java/io/EOFException", what);
    return c;
}

std::u16string decode_utf(const std::vector<std::uint8_t>& bytes) {
    std::u16string s;
    for (std::size_t i = 0; i < bytes.size();) {
        const std::uint8_t c = bytes[i];
        if (c < 0x80) {
            s.push_back(static_cast<char16_t>(c));
            ++i;
        } else if ((c & 0xE0) == 0xC0) {
            if (i + 1 >= bytes.size()) throw JavaThrow("java/io/UTFDataFormatException", "truncated");
            const std::uint8_t c2 = bytes[i + 1];
            if ((c2 & 0xC0) != 0x80) throw JavaThrow("java/io/UTFDataFormatException", "bad byte");
            s.push_back(static_cast<char16_t>(((c & 0x1F) << 6) | (c2 & 0x3F)));
            i += 2;
        } else if ((c & 0xF0) == 0xE0) {
            if (i + 2 >= bytes.size()) throw JavaThrow("java/io/UTFDataFormatException", "truncated");
            const std::uint8_t c2 = bytes[i + 1];
            const std::uint8_t c3 = bytes[i + 2];
            if ((c2 & 0xC0) != 0x80 || (c3 & 0xC0) != 0x80) {
                throw JavaThrow("java/io/UTFDataFormatException", "bad byte");
            }
            s.push_back(static_cast<char16_t>(((c & 0x0F) << 12) | ((c2 & 0x3F) << 6) | (c3 & 0x3F)));
            i += 3;
        } else {
            throw JavaThrow("java/io/UTFDataFormatException", "bad byte");
        }
    }
    return s;
}

std::int32_t reader_unit(Vm& vm, JFilterStreamObj& fs) {
    if (fs.pending_low >= 0) {
        const std::int32_t c = fs.pending_low;
        fs.pending_low = -1;
        return c;
    }
    const std::int32_t b0 = read_byte(vm, fs);
    if (b0 < 0) return -1;
    if (b0 < 0x80) return b0;

    int need = 0;
    std::int32_t cp = 0;
    if ((b0 & 0xE0) == 0xC0) { need = 1; cp = b0 & 0x1F; }
    else if ((b0 & 0xF0) == 0xE0) { need = 2; cp = b0 & 0x0F; }
    else if ((b0 & 0xF8) == 0xF0) { need = 3; cp = b0 & 0x07; }
    else return 0xFFFD;
    for (int i = 0; i < need; ++i) {
        const std::int32_t b = read_byte(vm, fs);
        if (b < 0) return 0xFFFD;
        cp = (cp << 6) | (b & 0x3F);
    }
    if (cp >= 0x10000) {
        const std::int32_t v = cp - 0x10000;
        fs.pending_low = 0xDC00 | (v & 0x3FF);
        return 0xD800 | (v >> 10);
    }
    return cp;
}

bool data_input(Vm& vm, JFilterStreamObj& fs, const std::string& name, const std::string& desc,
                const std::vector<Value>& a, Value& result) {
    const std::string sig = name + desc;
    if (sig == "read()I") { result = Value(read_byte(vm, fs)); return true; }
    if (sig == "read([BII)I" || sig == "read([B)I") {
        const int off = a.size() > 1 ? as_int(a[1]) : 0;
        const int len = a.size() > 2 ? as_int(a[2]) : byte_array_length(a[0]) - off;
        result = invoke(vm, fs.inner, "java/io/InputStream", "read", "([BII)I",
                        {a[0], Value(off), Value(len)});
        return true;
    }
    if (sig == "available()I") {
        result = invoke(vm, fs.inner, "java/io/InputStream", "available", "()I", {});
        return true;
    }
    if (sig == "markSupported()Z") {
        result = invoke(vm, fs.inner, "java/io/InputStream", "markSupported", "()Z", {});
        return true;
    }
    if (sig == "mark(I)V") {
        invoke(vm, fs.inner, "java/io/InputStream", "mark", "(I)V", {a.at(0)});
        return true;
    }
    if (sig == "reset()V") {
        invoke(vm, fs.inner, "java/io/InputStream", "reset", "()V", {});
        return true;
    }
    if (sig == "close()V") {
        invoke(vm, fs.inner, "java/io/InputStream", "close", "()V", {});
        return true;
    }
    if (name == "readFully") {
        if (a.empty()) throw JavaThrow("java/lang/NullPointerException", "DataInputStream.readFully");
        const int size = byte_array_length(a[0]);
        const int off = a.size() > 1 ? as_int(a[1]) : 0;
        const int len = a.size() > 2 ? as_int(a[2]) : size - off;
        read_fully(vm, fs, a[0], off, len);
        return true;
    }
    if (name == "skipBytes") {
        const std::int32_t n = as_int(a.at(0));
        std::int32_t total = 0;
        while (total < n && read_byte(vm, fs) != -1) ++total;
        result = Value(total);
        return true;
    }
    if (name == "readUnsignedByte") { result = Value(input_read_byte(vm, fs, name.c_str())); return true; }
    if (name == "readByte") {
        result = Value(static_cast<std::int32_t>(static_cast<std::int8_t>(input_read_byte(vm, fs, name.c_str()))));
        return true;
    }
    if (name == "readBoolean") { result = Value(bool_v(input_read_byte(vm, fs, name.c_str()) != 0)); return true; }
    if (name == "readUnsignedShort" || name == "readChar") {
        result = Value(static_cast<std::int32_t>(read_uint(vm, fs, 2)));
        return true;
    }
    if (name == "readShort") {
        result = Value(static_cast<std::int32_t>(static_cast<std::int16_t>(read_uint(vm, fs, 2))));
        return true;
    }
    if (name == "readInt") { result = Value(static_cast<std::int32_t>(read_uint(vm, fs, 4))); return true; }
    if (name == "readLong") { result = Value(static_cast<std::int64_t>(read_uint(vm, fs, 8))); return true; }
    if (name == "readFloat") {
        result = Value(std::bit_cast<float>(static_cast<std::uint32_t>(read_uint(vm, fs, 4))));
        return true;
    }
    if (name == "readDouble") { result = Value(std::bit_cast<double>(read_uint(vm, fs, 8))); return true; }
    if (name == "readUTF") {
        const std::size_t len = static_cast<std::size_t>(read_uint(vm, fs, 2));
        auto bytes = std::make_shared<ByteArray>(len);
        read_fully(vm, fs, Value(Ref(bytes)), 0, static_cast<int>(len));
        std::vector<std::uint8_t> raw(len);
        for (std::size_t i = 0; i < len; ++i) raw[i] = static_cast<std::uint8_t>(bytes->data[i]);
        result = make_jstring(decode_utf(raw));
        return true;
    }
    return false;
}

bool data_output(Vm& vm, JFilterStreamObj& fs, const std::string& name, const std::string& desc,
                 const std::vector<Value>& a, Value& result) {
    const std::string sig = name + desc;
    if (sig == "write(I)V") {
        write_byte(vm, fs, static_cast<std::uint8_t>(as_int(a.at(0))));
        return true;
    }
    if (sig == "write([BII)V" || sig == "write([B)V") {
        if (a[0].is_null()) throw JavaThrow("java/lang/NullPointerException", "DataOutputStream.write");
        const int size = byte_array_length(a[0]);
        const int off = a.size() > 1 ? as_int(a[1]) : 0;
        const int len = a.size() > 2 ? as_int(a[2]) : size - off;
        check_range(off, len, size, "DataOutputStream.write");
        invoke(vm, fs.inner, "java/io/OutputStream", "write", "([BII)V",
               {a[0], Value(off), Value(len)});
        fs.written += static_cast<std::size_t>(len);
        return true;
    }
    if (sig == "flush()V") {
        invoke(vm, fs.inner, "java/io/OutputStream", "flush", "()V", {});
        return true;
    }
    if (sig == "close()V") {
        invoke(vm, fs.inner, "java/io/OutputStream", "close", "()V", {});
        return true;
    }
    if (sig == "size()I") { result = Value(static_cast<std::int32_t>(fs.written)); return true; }
    if (name == "writeBoolean") { put_be(vm, fs, truthy(a.at(0)) ? 1 : 0, 1); return true; }
    if (name == "writeByte") { put_be(vm, fs, static_cast<std::uint8_t>(as_int(a.at(0))), 1); return true; }
    if (name == "writeShort" || name == "writeChar") {
        put_be(vm, fs, static_cast<std::uint16_t>(as_int(a.at(0))), 2);
        return true;
    }
    if (name == "writeInt") { put_be(vm, fs, static_cast<std::uint32_t>(as_int(a.at(0))), 4); return true; }
    if (name == "writeLong") { put_be(vm, fs, static_cast<std::uint64_t>(as_long(a.at(0))), 8); return true; }
    if (name == "writeFloat") {
        const float f = as_float(a.at(0));
        put_be(vm, fs, std::isnan(f) ? 0x7fc00000u : std::bit_cast<std::uint32_t>(f), 4);
        return true;
    }
    if (name == "writeDouble") {
        const double d = as_double(a.at(0));
        put_be(vm, fs, std::isnan(d) ? 0x7ff8000000000000ULL : std::bit_cast<std::uint64_t>(d), 8);
        return true;
    }
    if (name == "writeUTF") {
        if (a.empty() || a[0].is_null()) throw JavaThrow("java/lang/NullPointerException", "DataOutputStream.writeUTF");
        const std::u16string s = jstring_value(a[0]);
        std::size_t utflen = 0;
        for (char16_t c : s) utflen += (c >= 0x0001 && c <= 0x007F) ? 1 : (c <= 0x07FF ? 2 : 3);
        if (utflen > 65535) throw JavaThrow("java/io/UTFDataFormatException", "encoded string too long");
        put_be(vm, fs, static_cast<std::uint16_t>(utflen), 2);
        for (char16_t c : s) {
            if (c >= 0x0001 && c <= 0x007F) {
                put_be(vm, fs, c, 1);
            } else if (c <= 0x07FF) {
                put_be(vm, fs, 0xC0 | (c >> 6), 1);
                put_be(vm, fs, 0x80 | (c & 0x3F), 1);
            } else {
                put_be(vm, fs, 0xE0 | (c >> 12), 1);
                put_be(vm, fs, 0x80 | ((c >> 6) & 0x3F), 1);
                put_be(vm, fs, 0x80 | (c & 0x3F), 1);
            }
        }
        return true;
    }
    return false;
}

bool input_stream_reader(Vm& vm, JFilterStreamObj& fs, const std::string& name,
                         const std::vector<Value>& a, Value& result) {
    if (name == "read") {
        if (a.empty()) {
            result = Value(reader_unit(vm, fs));
            return true;
        }
        if (a[0].is_null()) throw JavaThrow("java/lang/NullPointerException", "InputStreamReader.read");
        auto* cbuf = dynamic_cast<CharArray*>(a[0].as_ref().get());
        if (!cbuf) return false;
        const std::int32_t length = static_cast<std::int32_t>(cbuf->data.size());
        const std::int32_t off = a.size() >= 3 ? as_int(a[1]) : 0;
        const std::int32_t len = a.size() >= 3 ? as_int(a[2]) : length;
        if (len == 0) { result = Value(static_cast<std::int32_t>(0)); return true; }
        if (off < 0 || len < 0 || off > length - len) {
            throw JavaThrow("java/lang/ArrayIndexOutOfBoundsException", "InputStreamReader.read");
        }
        std::int32_t n = 0;
        while (n < len) {
            const std::int32_t c = reader_unit(vm, fs);
            if (c < 0) break;
            cbuf->data[static_cast<std::size_t>(off + n)] = static_cast<std::uint16_t>(c);
            ++n;
        }
        result = Value(static_cast<std::int32_t>(n == 0 ? -1 : n));
        return true;
    }
    if (name == "ready") {
        const std::int32_t avail = as_int(invoke(vm, fs.inner, "java/io/InputStream", "available", "()I", {}));
        result = Value(bool_v(fs.pending_low >= 0 || avail > 0));
        return true;
    }
    if (name == "close") {
        invoke(vm, fs.inner, "java/io/InputStream", "close", "()V", {});
        return true;
    }
    return false;
}

}  // namespace

bool Libraries::try_invoke_filter_stream(Vm& vm, const std::shared_ptr<JFilterStreamObj>& fs,
                                         const std::string& name, const std::string& desc,
                                         const std::vector<Value>& args, Value& result) {
    if (!fs) return false;
    if (fs->java_class == "java/io/DataInputStream") return data_input(vm, *fs, name, desc, args, result);
    if (fs->java_class == "java/io/DataOutputStream") return data_output(vm, *fs, name, desc, args, result);
    if (fs->java_class == "java/io/InputStreamReader") return input_stream_reader(vm, *fs, name, args, result);
    return false;
}

}  // namespace microemu::interp
