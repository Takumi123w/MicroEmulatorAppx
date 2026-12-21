#include "microemu_cxx.hpp"

#include <algorithm>
#include <cctype>
#include <sstream>

namespace microemu::cxx {

namespace {
std::string trim(const std::string& s) {
    std::size_t a = 0;
    while (a < s.size() && std::isspace(static_cast<unsigned char>(s[a]))) {
        ++a;
    }
    std::size_t b = s.size();
    while (b > a && std::isspace(static_cast<unsigned char>(s[b - 1]))) {
        --b;
    }
    return s.substr(a, b - a);
}
}  // namespace

bool EmulatorEngine::parse_jad(const std::string& jad_text) {
    std::istringstream iss(jad_text);
    std::string line;
    bool found_any = false;
    while (std::getline(iss, line)) {
        const auto colon = line.find(':');
        if (colon == std::string::npos) {
            continue;
        }
        const std::string key = trim(line.substr(0, colon));
        const std::string val = trim(line.substr(colon + 1));
        found_any = true;
        if (key == "MIDlet-Name") {
            manifest_.name = val;
        } else if (key == "MIDlet-Vendor") {
            manifest_.vendor = val;
        } else if (key == "MIDlet-Version") {
            manifest_.version = val;
        } else if (key == "MIDlet-1") {
            const auto comma = val.find(',');
            if (comma != std::string::npos) {
                const auto last_comma = val.rfind(',');
                manifest_.main_class = trim(val.substr(last_comma + 1));
            } else {
                manifest_.main_class = val;
            }
        }
    }
    return found_any;
}

void EmulatorEngine::midlet_start() {
    midlet_state_ = "active";
}

void EmulatorEngine::midlet_pause() {
    midlet_state_ = "paused";
}

void EmulatorEngine::midlet_destroy() {
    midlet_state_ = "destroyed";
}

void EmulatorEngine::set_uwp_config(const UwpAppConfig& cfg) {
    uwp_cfg_ = cfg;
    uwp_cfg_.frameskip = std::clamp(cfg.frameskip, 0, 8);
    uwp_cfg_.cpu_throttle_mhz = std::max(0, cfg.cpu_throttle_mhz);
}

HttpResponse EmulatorEngine::connector_open_stub(const std::string& url) const {
    HttpResponse resp{};
    if (url.rfind("http://", 0) == 0 || url.rfind("https://", 0) == 0) {
        resp.status_code = 200;
        resp.content_type = "application/octet-stream";
    } else if (url.rfind("file://", 0) == 0) {
        resp.status_code = 200;
        resp.content_type = "application/x-java-archive";
    } else {
        resp.status_code = 400;
        resp.content_type = "text/plain";
    }
    return resp;
}

}  // namespace microemu::cxx
