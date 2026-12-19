#!/usr/bin/env python3
"""
Helper for profiling MicroEmulatorAppx on Windows 10 Mobile using wp-usb-debug.

Samples WDP CPU/RAM/process metrics over USB (or --wifi), optionally launches
the app, captures CSV/JSONL traces, and prints a concise summary.
"""

import argparse
import csv
import json
import os
import subprocess
import sys
import time

WP_USB_DEBUG = os.environ.get("WP_USB_DEBUG", "/home/takurukagami/bin/wp-usb-debug")
DEFAULT_PACKAGE_FILTER = "MicroEmulator"


def run_wp_json(args, extra_args):
    cmd = [WP_USB_DEBUG]
    if args.dev:
        cmd.extend(["--dev", args.dev])
    if args.iface is not None:
        cmd.extend(["--iface", str(args.iface)])
    if args.wifi:
        cmd.extend(["--wifi", args.wifi])
    cmd.append("--json")
    cmd.extend(extra_args)

    proc = subprocess.run(cmd, capture_output=True, text=True, timeout=45)
    if proc.returncode != 0:
        raise RuntimeError(f"wp-usb-debug failed ({proc.returncode}): {proc.stderr.strip()}")
    return json.loads(proc.stdout)


def find_target_procs(procs, package_filter):
    q = package_filter.lower()
    matched = []
    for p in procs:
        img = (p.get("ImageName") or "").lower()
        pkg = (p.get("PackageFullName") or "").lower()
        if q in img or q in pkg:
            matched.append(p)
    return matched


def main():
    parser = argparse.ArgumentParser(
        description="Performance debug helper for MicroEmulatorAppx using wp-usb-debug."
    )
    parser.add_argument("--package", default=DEFAULT_PACKAGE_FILTER, help="Package or image filter")
    parser.add_argument("--duration", type=float, default=30.0, help="Sampling duration in seconds")
    parser.add_argument("--interval", type=float, default=1.0, help="Sampling interval in seconds")
    parser.add_argument("--launch", action="store_true", help="Launch matching package before sampling")
    parser.add_argument("--stop-on-exit", action="store_true", help="Stop package after sampling")
    parser.add_argument("--out-dir", default="/tmp/microemulator-perf", help="Output directory for logs")
    parser.add_argument("--dev", help="Explicit USB device path passed to wp-usb-debug")
    parser.add_argument("--iface", type=int, help="Explicit USB interface passed to wp-usb-debug")
    parser.add_argument("--wifi", help="Optional Wi-Fi WDP host passed to wp-usb-debug")
    args = parser.parse_args()

    os.makedirs(args.out_dir, exist_ok=True)
    stamp = time.strftime("%Y%m%d-%H%M%S")
    csv_path = os.path.join(args.out_dir, f"perf-{stamp}.csv")
    jsonl_path = os.path.join(args.out_dir, f"perf-{stamp}.jsonl")

    if args.launch:
        cmd = [WP_USB_DEBUG]
        if args.dev:
            cmd.extend(["--dev", args.dev])
        if args.iface is not None:
            cmd.extend(["--iface", str(args.iface)])
        if args.wifi:
            cmd.extend(["--wifi", args.wifi])
        cmd.extend(["launch", args.package])
        res = subprocess.run(cmd, capture_output=True, text=True, timeout=45)
        if res.returncode != 0:
            raise RuntimeError(f"Launch failed: {res.stderr.strip()}")
        time.sleep(1.5)

    samples = []
    cpu_loads = []
    ws_peaks_mb = []
    free_ram_samples_mb = []

    deadline = time.monotonic() + args.duration
    try:
        with open(csv_path, "w", newline="", encoding="utf-8") as f_csv, open(
            jsonl_path, "w", encoding="utf-8"
        ) as f_jsonl:
            writer = csv.writer(f_csv)
            writer.writerow([
                "elapsed_s",
                "sys_cpu_pct",
                "free_ram_mb",
                "proc_count",
                "proc_cpu_pct",
                "proc_ws_mb",
                "images",
            ])

            t0 = time.monotonic()
            while time.monotonic() < deadline:
                now_rel = round(time.monotonic() - t0, 2)
                perf = run_wp_json(args, ["perf"])
                procs = run_wp_json(args, ["procs", "--filter", args.package])

                page_size = perf.get("PageSize", 4096)
                free_mb = (perf.get("AvailablePages", 0) * page_size) / (1024 * 1024)
                sys_cpu = float(perf.get("CpuLoad", 0.0))

                proc_cpu = sum(float(p.get("CPUUsage", 0.0)) for p in procs)
                proc_ws_mb = sum(float(p.get("WorkingSetSize", 0)) for p in procs) / (1024 * 1024)
                images = ";".join(sorted({p.get("ImageName", "") for p in procs if p.get("ImageName")}))

                row = {
                    "elapsed_s": now_rel,
                    "sys_cpu_pct": sys_cpu,
                    "free_ram_mb": round(free_mb, 1),
                    "proc_count": len(procs),
                    "proc_cpu_pct": round(proc_cpu, 1),
                    "proc_ws_mb": round(proc_ws_mb, 1),
                    "images": images,
                    "procs": procs,
                }
                samples.append(row)
                cpu_loads.append(sys_cpu)
                ws_peaks_mb.append(proc_ws_mb)
                free_ram_samples_mb.append(free_mb)

                writer.writerow([
                    row["elapsed_s"],
                    row["sys_cpu_pct"],
                    row["free_ram_mb"],
                    row["proc_count"],
                    row["proc_cpu_pct"],
                    row["proc_ws_mb"],
                    row["images"],
                ])
                f_csv.flush()

                f_jsonl.write(json.dumps(row) + "\n")
                f_jsonl.flush()

                print(
                    f"[{now_rel:5.1f}s] sys_cpu={sys_cpu:5.1f}%  free_ram={free_mb:6.1f}MB  "
                    f"app_procs={len(procs)}  app_cpu={proc_cpu:5.1f}%  app_ws={proc_ws_mb:6.1f}MB"
                )

                remaining = deadline - time.monotonic()
                if remaining <= 0:
                    break
                time.sleep(min(args.interval, remaining))
    finally:
        if args.stop_on_exit:
            cmd = [WP_USB_DEBUG]
            if args.dev:
                cmd.extend(["--dev", args.dev])
            if args.iface is not None:
                cmd.extend(["--iface", str(args.iface)])
            if args.wifi:
                cmd.extend(["--wifi", args.wifi])
            cmd.extend(["stop", args.package])
            subprocess.run(cmd, capture_output=True, text=True, timeout=30)

    if samples:
        avg_cpu = sum(cpu_loads) / len(cpu_loads)
        max_cpu = max(cpu_loads)
        max_ws = max(ws_peaks_mb)
        min_free = min(free_ram_samples_mb)
        print("\nSummary:")
        print(f"  Samples   : {len(samples)}")
        print(f"  Sys CPU   : avg {avg_cpu:.1f}% / peak {max_cpu:.1f}%")
        print(f"  App WS    : peak {max_ws:.1f} MB")
        print(f"  Free RAM  : min {min_free:.1f} MB")
        print(f"  CSV log   : {csv_path}")
        print(f"  JSONL log : {jsonl_path}")
    else:
        print("No samples collected.", file=sys.stderr)
        sys.exit(1)


if __name__ == "__main__":
    try:
        main()
    except Exception as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        sys.exit(1)
