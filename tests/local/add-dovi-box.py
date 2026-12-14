#!/usr/bin/env python3
"""Add a Dolby Vision configuration box (dvvC) to the HEVC sample entry of an MP4 with a trailing moov.

ffmpeg cannot create Dolby Vision without source metadata. The box is all that ffprobe, and so Jellyfin, reads to
classify a stream: the picture itself carries no Dolby Vision.

Usage: add-dovi-box.py <file.mp4> <profile> <base layer compatibility id>
"""
import struct, sys

def box(data, start, end, name):
    while start < end:
        size, kind = struct.unpack_from(">I4s", data, start)
        if kind == name:
            return start, size
        start += size
    raise SystemExit(f"no {name} box")

path, profile, compat = sys.argv[1], int(sys.argv[2]), int(sys.argv[3])
data = bytearray(open(path, "rb").read())
chain, start, end = [], 0, len(data)
# header length before the children of each box
for name, skip in [(b"moov", 8), (b"trak", 8), (b"mdia", 8), (b"minf", 8), (b"stbl", 8), (b"stsd", 16), (b"hvc1", 86)]:
    at, size = box(data, start, end, name)
    chain.append(at)
    start, end = at + skip, at + size
# version 1.0, then profile(7) level(6) rpu(1) el(1) bl(1), compatibility id(4)
bits = profile << 9 | 6 << 3 | 1 << 2 | (1 if profile == 7 else 0) << 1 | 1
payload = struct.pack(">BBHI", 1, 0, bits, compat << 28) + bytes(16)
extra = struct.pack(">I4s", 8 + len(payload), b"dvvC") + payload
assert chain[0] > data.find(b"mdat"), "moov must follow mdat"
for at in chain:
    struct.pack_into(">I", data, at, struct.unpack_from(">I", data, at)[0] + len(extra))
data[end:end] = extra
open(path, "wb").write(data)
