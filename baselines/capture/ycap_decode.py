#!/usr/bin/env python3
"""Decode a .ycap capture of the legacy Yahoo Pool protocol into readable frames.

Usage: python ycap_decode.py <file.ycap> [--hex]

Handshake (per TCP connection):
  S>C  "YAHOO!" int32 k1 int32 k2      (server: sendAlgorithm(decodeKey, encodeKey))
  C>S  'Y'                              (client: responseProxyHeader)
  then every byte is XORed with a keystream: key = key*83 (int32 wrap), byte ^= key & 0xff
  C>S uses k1, S>C uses k2.
Frames (both directions, after decryption):
  'o' UTF(name) [S>C: int32 portIndex]   open yport
  'f' UTF(reason)                        open failed (S>C)
  'c' int32 portIndex                    close yport (C>S)
  'c' uint16(4) int32 portIndex          close yport (S>C) -- Java server quirk: a length
                                          prefix the client never reads (the C# server omits it)
  'd' int32 portIndex uint16 len payload data
  'e' int32 portIndex int32  len payload data (large)
  'X'                                    exit
"""
import sys, struct

def keystream_xor(data, key):
    out = bytearray(len(data))
    for i, b in enumerate(data):
        key = (key * 83) & 0xffffffff
        out[i] = b ^ (key & 0xff)
    return bytes(out), key

def load(path):
    conns = {}
    for line in open(path, encoding='ascii'):
        p = line.split()
        if len(p) == 4 and p[1] in ('C>S', 'S>C'):
            c = conns.setdefault(int(p[0]), {'C>S': [], 'S>C': []})
            c[p[1]].append((int(p[2][2:]), bytes.fromhex(p[3])))
    return conns

def utf(b, i):
    n = struct.unpack_from('>H', b, i)[0]
    return b[i + 2:i + 2 + n].decode('utf-8', 'replace'), i + 2 + n

def frames(stream, direction):
    i = 0
    while i < len(stream):
        t = chr(stream[i]); i += 1
        try:
            if t == 'o':
                name, i = utf(stream, i)
                if direction == 'S>C':
                    idx = struct.unpack_from('>i', stream, i)[0]; i += 4
                    yield i, f"open {name!r} -> port {idx}", b''
                else:
                    yield i, f"open {name!r}", b''
            elif t == 'f':
                why, i = utf(stream, i); yield i, f"fail {why!r}", b''
            elif t == 'c':
                if direction == 'S>C' and stream[i:i + 2] == b'\x00\x04':
                    i += 2  # the Java server writes writeShort(4) before the int (server.io.YahooBufferedOutputStream.writeInt); the C# server doesn't
                idx = struct.unpack_from('>i', stream, i)[0]; i += 4; yield i, f"close port {idx}", b''
            elif t in 'de':
                idx = struct.unpack_from('>i', stream, i)[0]; i += 4
                n = struct.unpack_from('>H' if t == 'd' else '>i', stream, i)[0]; i += 2 if t == 'd' else 4
                payload = stream[i:i + n]; i += n
                yield i, f"data port {idx} len {n}", payload
            elif t == 'X':
                yield i, "exit", b''
            else:
                yield i, f"?? unknown frame type 0x{ord(t):02x} at {i-1}; rest {len(stream)-i+1} bytes", b''
                return
        except struct.error:
            yield i, "truncated frame", b''
            return

def printable(b):
    return ''.join(chr(x) if 32 <= x < 127 else '.' for x in b)

def main():
    path = sys.argv[1]; show_hex = '--hex' in sys.argv
    for cid, c in sorted(load(path).items()):
        s2c = b''.join(d for _, d in c['S>C']); c2s = b''.join(d for _, d in c['C>S'])
        assert s2c[:6] == b'YAHOO!', 'missing YAHOO! header'
        k1, k2 = struct.unpack_from('>ii', s2c, 6)
        assert c2s[:1] == b'Y', 'missing Y reply'
        c2s_dec, _ = keystream_xor(c2s[1:], k1)
        s2c_dec, _ = keystream_xor(s2c[14:], k2)
        print(f"=== connection {cid}: keys C>S={k1} S>C={k2}, {len(c2s)} bytes up, {len(s2c)} bytes down")
        for d, st in (('C>S', c2s_dec), ('S>C', s2c_dec)):
            n = 0
            for _, desc, payload in frames(st, d):
                n += 1
                extra = ''
                if payload:
                    op = struct.unpack_from('>H', payload, 0)[0] if len(payload) >= 2 else None
                    extra = f" op=0x{op:04x}" if op is not None else ''
                    extra += f"  {printable(payload[:60])!r}"
                    if show_hex: extra += '  ' + payload.hex()
                print(f"  {d} {desc}{extra}")
            print(f"  ({d}: {n} frames)")

if __name__ == '__main__':
    main()
