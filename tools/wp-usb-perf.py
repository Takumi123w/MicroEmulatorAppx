#!/usr/bin/env python3
"""
Direct USB WDP performance & log monitor for MicroEmulatorAppx.

Talks to IpOverUsbTransport / WdpClient directly (with automatic retry on
"Incomplete HTTP response over USB", GPU Adreno telemetry, PID lookup,
optional launch/stop, and CSV/JSONL logging).
"""

import argparse
import csv
import importlib.machinery
import importlib.util
import json
import os
import sys
import time
import urllib.parse

DEFAULT_WP_USB_DEBUG = os.environ.get("WP_USB_DEBUG", "/home/takurukagami/bin/wp-usb-debug")
DEFAULT_PACKAGE_FILTER = "MicroEmulator"


def load_wp_module(path):
    loader = importlib.machinery.SourceFileLoader("wp_usb_debug", path)
    spec = importlib.util.spec_from_loader(loader.name, loader)
    mod = importlib.util.module_from_spec(spec)
    loader.exec_module(mod)
    return mod


def wdp_get_json_retry(wdp, path, retries=4, timeout=10.0):
    last_err = None
    for attempt in range(retries):
        try:
            status, _hdrs, body = wdp.request("GET", path, timeout=timeout)
            if status != 200:
                raise RuntimeError(f"HTTP {status} for {path}")
            return json.loads(body.decode("utf-8", errors="replace"))
        except Exception as exc:
            last_err = exc
            time.sleep(0.25 * (attempt + 1))
    raise RuntimeError(f"{path} failed after {retries} retries: {last_err}")


def extract_gpu_metrics(perf):
    gpu = perf.get("GPUData") or {}
    adapters = gpu.get("AvailableAdapters") or []
    if not adapters:
        return "", 0.0, 0.0
    a0 = adapters[0]
    desc = a0.get("Description", "")
    engines = a0.get("EnginesUtilization") or []
    util = float(engines[0]) if engines else 0.0
    sys_used_mb = float(a0.get("SystemMemoryUsed", 0)) / (1024 * 1024)
    return desc, util, sys_used_mb


def find_matching_procs(procs, pkg_filter):
    q = pkg_filter.lower()
    out = []
    for p in procs:
        img = (p.get("ImageName") or "").lower()
        pfn = (p.get("PackageFullName") or "").lower()
        if q in img or q in pfn:
            out.append(p)
    return out


def resolve_package_full_name(wdp, pkg_filter):
    data = wdp_get_json_retry(wdp, "/api/appx/packagemanager/packages", retries=4, timeout=15.0)
    pkgs = data.get("InstalledPackages") or []
    q = pkg_filter.lower()
    for p in pkgs:
        pfn = p.get("PackageFullName") or ""
        name = p.get("Name") or ""
        if q in pfn.lower() or q in name.lower():
            return pfn
    return ""


def main():
    ap = argparse.ArgumentParser(
        description="Capture MicroEmulator performance logs over USB WDP (IpOverUsb)."
    )
    ap.add_argument("--package", default=DEFAULT_PACKAGE_FILTER, help="Package/image substring")
    ap.add_argument("--duration", type=float, default=15.0, help="Total sampling seconds")
    ap.add_argument("--interval", type=float, default=1.0, help="Seconds between samples")
    ap.add_argument("--retries", type=int, default=4, help="Retries on USB HTTP truncation")
    ap.add_argument("--launch", action="store_true", help="Launch matching app before sampling")
    ap.add_argument("--stop-on-exit", action="store_true", help="Stop app after sampling")
    ap.add_argument("--dumps", action="store_true", help="Also query user-mode crash dumps")
    ap.add_argument("--out-dir", default="/tmp/microemulator-usb-perf", help="Log output dir")
    ap.add_argument("--dev", help="Explicit USB device path (e.g. /dev/bus/usb/003/004)")
    ap.add_argument("--iface", type=int, help="Explicit USB interface number")
    ap.add_argument("--wifi", help="Optional Wi-Fi WDP IP instead of USB")
    ap.add_argument("--wp-tool", default=DEFAULT_WP_USB_DEBUG, help="Path to wp-usb-debug")
    args = ap.parse_args()

    mod = load_wp_module(args.wp_tool)
    transport = None
    if args.wifi:
        wdp = mod.WdpClient(wifi_host=args.wifi)
    else:
        dev = mod.discover_windows_phone(explicit_dev=args.dev, explicit_iface=args.iface)
        transport = mod.IpOverUsbTransport(dev)
        transport.open()
        wdp = mod.WdpClient(usb_transport=transport)

    os.makedirs(args.out_dir, exist_ok=True)
    stamp = time.strftime("%Y%m%d-%H%M%S")
    csv_path = os.path.join(args.out_dir, f"usb-perf-{stamp}.csv")
    jsonl_path = os.path.join(args.out_dir, f"usb-perf-{stamp}.jsonl")

    pfn = resolve_package_full_name(wdp, args.package)

    try:
        if args.launch and pfn:
            qs = urllib.parse.urlencode({"package": pfn})
            wdp.request("POST", f"/api/taskmanager/app?{qs}", timeout=15.0)
            time.sleep(1.5)

        samples = []
        deadline = time.monotonic() + args.duration
        t0 = time.monotonic()

        with open(csv_path, "w", newline="", encoding="utf-8") as f_csv, open(
            jsonl_path, "w", encoding="utf-8"
        ) as f_jsonl:
            writer = csv.writer(f_csv)
            writer.writerow([
                "elapsed_s",
                "sys_cpu_pct",
                "free_ram_mb",
                "gpu_eng0_pct",
                "gpu_sys_mb",
                "io_read_kbps",
                "io_write_kbps",
                "proc_count",
                "app_cpu_pct",
                "app_ws_mb",
                "pids",
            ])

            while time.monotonic() < deadline:
                now_rel = round(time.monotonic() - t0, 2)
                perf = wdp_get_json_retry(wdp, "/api/resourcemanager/systemperf", retries=args.retries)
                proc_data = wdp_get_json_retry(wdp, "/api/resourcemanager/processes", retries=args.retries)
                procs = find_matching_procs(proc_data.get("Processes") or [], args.package)

                page_size = perf.get("PageSize", 4096)
                free_mb = (perf.get("AvailablePages", 0) * page_size) / (1024 * 1024)
                sys_cpu = float(perf.get("CpuLoad", 0.0))
                _gpu_desc, gpu_eng0, gpu_sys_mb = extract_gpu_metrics(perf)
                io_read_kbps = float(perf.get("IOReadSpeed", 0)) / 1024.0
                io_write_kbps = float(perf.get("IOWriteSpeed", 0)) / 1024.0

                app_cpu = sum(float(p.get("CPUUsage", 0.0)) for p in procs)
                app_ws_mb = sum(float(p.get("WorkingSetSize", 0)) for p in procs) / (1024 * 1024)
                pids = ",".join(str(p.get("ProcessId")) for p in procs)

                row = {
                    "elapsed_s": now_rel,
                    "sys_cpu_pct": sys_cpu,
                    "free_ram_mb": round(free_mb, 1),
                    "gpu_eng0_pct": round(gpu_eng0, 2),
                    "gpu_sys_mb": round(gpu_sys_mb, 1),
                    "io_read_kbps": round(io_read_kbps, 1),
                    "io_write_kbps": round(io_write_kbps, 1),
                    "proc_count": len(procs),
                    "app_cpu_pct": round(app_cpu, 2),
                    "app_ws_mb": round(app_ws_mb, 1),
                    "pids": pids,
                    "procs": procs,
                }
                samples.append(row)

                writer.writerow([
                    row["elapsed_s"],
                    row["sys_cpu_pct"],
                    row["free_ram_mb"],
                    row["gpu_eng0_pct"],
                    row["gpu_sys_mb"],
                    row["io_read_kbps"],
                    row["io_write_kbps"],
                    row["proc_count"],
                    row["app_cpu_pct"],
                    row["app_ws_mb"],
                    row["pids"],
                ])
                f_csv.flush()
                f_jsonl.write(json.dumps(row) + "\n")
                f_jsonl.flush()

                print(
                    f"[{now_rel:5.1f}s] sys_cpu={sys_cpu:5.1f}%  free_ram={free_mb:6.1f}MB  "
                    f"gpu0={gpu_eng0:5.2f}%  app_cpu={app_cpu:5.2f}%  app_ws={app_ws_mb:6.1f}MB  pids=[{pids}]"
                )

                rem = deadline - time.monotonic()
                if rem <= 0:
                    break
                time.sleep(min(args.interval, rem))

        if args.dumps:
            dumps = wdp_get_json_retry(wdp, "/api/debug/dump/usermode/dumps", retries=args.retries)
            dumps_path = os.path.join(args.out_dir, f"dumps-{stamp}.json")
            with open(dumps_path, "w", encoding="utf-8") as f:
                json.dump(dumps, f, indent=2)
            print(f"Dumps log : {dumps_path}")

        if args.stop_on_exit and pfn:
            qs = urllib.parse.urlencode({"package": pfn})
            wdp.request("DELETE", f"/api/taskmanager/app?{qs}", timeout=15.0)

        if not samples:
            print("No samples collected.", file=sys.stderr)
            sys.exit(1)

        print("\nSummary:")
        print(f"  Package   : {pfn or args.package}")
        print(f"  Samples   : {len(samples)}")
        print(f"  Sys CPU   : avg {sum(s['sys_cpu_pct'] for s in samples)/len(samples):.1f}% / peak {max(s['sys_cpu_pct'] for s in samples):.1f}%")
        print(f"  App CPU   : avg {sum(s['app_cpu_pct'] for s in samples)/len(samples):.2f}% / peak {max(s['app_cpu_pct'] for s in samples):.2f}%")
        print(f"  App WS    : peak {max(s['app_ws_mb'] for s in samples):.1f} MB")
        print(f"  GPU Eng0  : peak {max(s['gpu_eng0_pct'] for s in samples):.2f}%")
        print(f"  CSV log   : {csv_path}")
        print(f"  JSONL log : {jsonl_path}")
    finally:
        if transport is not None:
            transport.close()


if __name__ == "__main__":
    try:
        main()
    except Exception as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        sys.exit(1)
