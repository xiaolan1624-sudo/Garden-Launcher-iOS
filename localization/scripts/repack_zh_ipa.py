#!/usr/bin/env python3
"""Repack official Garden Launcher iOS IPA with trilingual native framework and IL-patched DLLs."""
import argparse
import hashlib
import os
import plistlib
import shutil
import struct
import zipfile
from pathlib import Path

APP = "Payload/SDViOS.app/"
FRAMEWORK = "SDVModGarden"


def prepare_binary(path: Path, sig_capacity: int = 128 * 1024) -> None:
    data = bytearray(path.read_bytes())
    if data[:4] != bytes.fromhex("cffaedfe"):
        raise ValueError("Expected a thin 64-bit Mach-O")
    count, size = struct.unpack_from("<II", data, 16)
    end = 32 + size
    pos = 32
    sections = []
    linkedit = None
    sig = None
    for _ in range(count):
        cmd, length = struct.unpack_from("<II", data, pos)
        if cmd == 25:
            name = data[pos + 8 : pos + 24].rstrip(b"\0")
            if name == b"__LINKEDIT":
                linkedit = pos
            for j in range(struct.unpack_from("<I", data, pos + 64)[0]):
                offset = struct.unpack_from("<I", data, pos + 72 + 80 * j + 48)[0]
                if offset:
                    sections.append(offset)
        if cmd == 29:
            sig = pos
        pos += length

    commands = bytearray()
    min_needed = (((len(data) // 4096) + 128) * 80 + 65536 + 16383) & ~16383
    if sig is None:
        offset = (len(data) + 15) & ~15
        capacity = max(sig_capacity, min_needed)
        data.extend(bytes(offset + capacity - len(data)))
        commands.extend(struct.pack("<4I", 29, 16, offset, capacity))
        count += 1
        if linkedit is None:
            raise ValueError("Missing __LINKEDIT segment")
        n = len(data) - struct.unpack_from("<Q", data, linkedit + 40)[0]
        struct.pack_into("<Q", data, linkedit + 32, (n + 16383) & ~16383)
        struct.pack_into("<Q", data, linkedit + 48, n)
    else:
        off, old_cap = struct.unpack_from("<2I", data, sig + 8)
        capacity = max(sig_capacity, min_needed)
        if off + old_cap == len(data) and old_cap < capacity:
            if linkedit is None:
                raise ValueError("Missing __LINKEDIT segment")
            data.extend(bytes(capacity - old_cap))
            struct.pack_into("<I", data, sig + 12, capacity)
            n = len(data) - struct.unpack_from("<Q", data, linkedit + 40)[0]
            struct.pack_into("<Q", data, linkedit + 32, (n + 16383) & ~16383)
            struct.pack_into("<Q", data, linkedit + 48, n)

    if commands:
        if end + len(commands) > min(sections) or any(data[end : end + len(commands)]):
            raise ValueError("Insufficient reserved load-command space")
        data[end : end + len(commands)] = commands
        struct.pack_into("<II", data, 16, count, size + len(commands))
    path.write_bytes(data)


def validate_macho(data: bytes, label: str, is_dylib: bool = True, require_chained: bool = True) -> None:
    magic, _, _, filetype, ncmds, _, _, _ = struct.unpack_from("<8I", data, 0)
    assert magic == 0xFEEDFACF, f"{label}: not 64-bit Mach-O"
    assert filetype == (6 if is_dylib else 2), f"{label}: unexpected filetype {filetype}"
    pos = 32
    has_chained = False
    has_sig = False
    for _ in range(ncmds):
        cmd, sz = struct.unpack_from("<II", data, pos)
        if cmd == 0xE and is_dylib:
            raise AssertionError(f"{label}: illegal LC_LOAD_DYLINKER in MH_DYLIB")
        if cmd == 0x80000034:
            has_chained = True
        if cmd == 0x1D:
            off, csz = struct.unpack_from("<2I", data, pos + 8)
            assert off % 16 == 0, f"{label}: LC_CODE_SIGNATURE offset {hex(off)} not 16-byte aligned"
            assert off + csz == len(data), f"{label}: LC_CODE_SIGNATURE end != filelen"
            has_sig = True
        pos += sz
    if require_chained:
        assert has_chained, f"{label}: missing LC_DYLD_CHAINED_FIXUPS"
    assert has_sig, f"{label}: missing LC_CODE_SIGNATURE"


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--orig-ipa", required=True)
    ap.add_argument("--out-ipa", required=True)
    ap.add_argument("--framework", required=True)
    ap.add_argument("--mobile-dll", required=True)
    ap.add_argument("--touch-dll", required=True)
    ap.add_argument("--host-dll", required=True)
    ap.add_argument("--sha256-out", required=True)
    args = ap.parse_args()

    orig_ipa = Path(args.orig_ipa)
    out_ipa = Path(args.out_ipa)
    fw_path = Path(args.framework)
    mobile_dll = Path(args.mobile_dll)
    touch_dll = Path(args.touch_dll)
    host_dll = Path(args.host_dll)

    fw_work = out_ipa.parent / "_tmp_fw"
    shutil.copy2(fw_path, fw_work)
    prepare_binary(fw_work)
    fw_bytes = fw_work.read_bytes()
    fw_work.unlink(missing_ok=True)

    validate_macho(fw_bytes, FRAMEWORK, is_dylib=True, require_chained=True)
    for proof in (
        b"sdv_harmony_detour",
        b"sdv_harmony_allow_method",
        b"sdv_harmony_allow_field",
        b"sdv_harmony_last_error",
    ):
        assert proof in fw_bytes, f"Missing {proof!r} in {FRAMEWORK}"
    assert ("简体中文".encode("utf-8") in fw_bytes) or ("简体中文".encode("utf-16le") in fw_bytes), f"Missing 简体中文 string in {FRAMEWORK}"

    mobile_bytes = mobile_dll.read_bytes()
    touch_bytes = touch_dll.read_bytes()
    host_bytes = host_dll.read_bytes()

    for token in ("背包", "复制 IP", "输入数字"):
        assert token.encode("utf-16le") in mobile_bytes, f"Missing '{token}' in SDVMobileControls.dll"

    replacements = {
        APP + f"Frameworks/{FRAMEWORK}.framework/{FRAMEWORK}": fw_bytes,
        APP + f"Frameworks/{FRAMEWORK}.framework/BundledMods/SDVMobileControls/SDVMobileControls.dll": mobile_bytes,
        APP + "Mods/SDViOSTouchControls/SDViOSTouchControls.dll": touch_bytes,
        APP + "Mods/SDViOSTouchControls/SDViOSTouchControlsMod.dll": touch_bytes,
        APP + "SDViOS.dll": host_bytes,
    }

    out_ipa.parent.mkdir(parents=True, exist_ok=True)
    pending = out_ipa.with_suffix(".ipa.tmp")
    with zipfile.ZipFile(orig_ipa, "r") as zin, zipfile.ZipFile(pending, "w") as zout:
        for info in zin.infolist():
            data = replacements.get(info.filename)
            if data is None:
                data = zin.read(info.filename)
            zi = zipfile.ZipInfo(info.filename, date_time=info.date_time)
            zi.compress_type = info.compress_type
            zi.external_attr = info.external_attr
            zi.create_system = info.create_system
            zout.writestr(zi, data)

    with zipfile.ZipFile(orig_ipa, "r") as zin, zipfile.ZipFile(pending, "r") as zchk:
        bad = zchk.testzip()
        assert bad is None, f"Corrupted zip entry: {bad}"
        orig_names = [i.filename for i in zin.infolist()]
        new_names = [i.filename for i in zchk.infolist()]
        assert orig_names == new_names, "IPA entry list/order mismatch"

        changed = []
        for name in orig_names:
            if name.endswith("/"):
                continue
            h_old = hashlib.sha256(zin.read(name)).digest()
            h_new = hashlib.sha256(zchk.read(name)).digest()
            if h_old != h_new:
                changed.append(name)

        assert set(changed) == set(replacements.keys()), f"Unexpected changed entries: {changed}"
        plist = plistlib.loads(zchk.read(APP + "Info.plist"))
        assert plist.get("CFBundleIdentifier") == "com.gardenlauncher.sdvios", f"Unexpected BundleID: {plist.get('CFBundleIdentifier')}"
        print(f"Verified {len(orig_names)} entries, {len(changed)} replaced, BundleID={plist.get('CFBundleIdentifier')}, Version={plist.get('CFBundleShortVersionString')} ({plist.get('CFBundleVersion')})")

    os.replace(pending, out_ipa)
    digest = hashlib.sha256(out_ipa.read_bytes()).hexdigest()
    Path(args.sha256_out).write_text(f"{digest}  {out_ipa.name}\n", encoding="utf-8")
    print(f"Output: {out_ipa} ({out_ipa.stat().st_size} bytes) sha256={digest}")


if __name__ == "__main__":
    main()
