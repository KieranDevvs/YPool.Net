#!/usr/bin/env python3
"""Replays the client side of a .ycap capture against a running game server, in real time, over TCP,
and compares what the server sends each client with what the recorded server sent (LCS diff).

Usage: python replay_tcp.py <capture.ycap> <server port> <web base url>
  e.g. python replay_tcp.py ../protocol/pool_session_20261025_001243.ycap 12998 http://127.0.0.1:5080

The recorded players must exist on the server with password "pw" (register them first, e.g.
curl -d "username=capture1&password=pw&confirm_password=pw" http://127.0.0.1:5080/applet/register).
Login tokens in the capture are replaced by fresh ones from the web login endpoint.
"""
import socket, struct, sys, threading, time, urllib.request, urllib.parse
import os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ycap_decode as yd

HOST, PORT, WEB = '127.0.0.1', int(sys.argv[2]), sys.argv[3]
cap = sys.argv[1]

# --- load chunks with timestamps
chunks = {}
for line in open(cap, encoding='ascii'):
    p = line.split()
    if len(p) == 4 and p[1] in ('C>S', 'S>C'):
        chunks.setdefault((int(p[0]), p[1]), []).append((int(p[2][2:]), bytes.fromhex(p[3])))

def frames_with_times(cid, d):
    raw = b''.join(c for _, c in chunks[(cid, d)])
    ends, acc = [], 0
    for t, c in chunks[(cid, d)]:
        acc += len(c); ends.append((acc, t))
    s2c = b''.join(c for _, c in chunks[(cid, 'S>C')])
    k1, k2 = struct.unpack_from('>ii', s2c, 6)
    start, key = (1, k1) if d == 'C>S' else (14, k2)
    dec, _ = yd.keystream_xor(raw[start:], key)
    out, prev = [], 0
    for end, desc, payload in yd.frames(dec, d):
        t = next(t for e, t in ends if e >= end + start)
        out.append((t, dec[prev:end], desc, payload)); prev = end
    return out

def login_token(name):
    data = urllib.parse.urlencode({'username': name, 'password': 'pw'}).encode()
    body = urllib.request.urlopen(WEB + '/applet/login', data).read().decode()
    return dict(l.split('=', 1) for l in body.splitlines() if '=' in l)['ycookie']

def utf(s): b = s.encode(); return struct.pack('>H', len(b)) + b

conns = sorted({c for c, _ in chunks})
events = []
for cid in conns:
    for t, raw, desc, payload in frames_with_times(cid, 'C>S'):
        events.append((t, cid, raw, payload))
events.sort(key=lambda e: e[0])
expected = {cid: [p for _, _, desc, p in frames_with_times(cid, 'S>C') if desc.startswith('data')] for cid in conns}

class Conn:
    def __init__(self, cid):
        self.cid = cid; self.s = socket.create_connection((HOST, PORT)); self.got = []; self.buf = b''
        hello = self.recv_exact(6); assert hello == b'YAHOO!', hello
        self.s.sendall(b'Y')
        k1, k2 = struct.unpack('>ii', self.recv_exact(8))
        self.ekey, self.dkey = k1, k2
        threading.Thread(target=self.reader, daemon=True).start()
    def recv_exact(self, n):
        b = b''
        while len(b) < n:
            c = self.s.recv(n - len(b))
            if not c: raise EOFError
            b += c
        return b
    def send(self, plain):
        enc, self.ekey = yd.keystream_xor(plain, self.ekey); self.s.sendall(enc)
    def reader(self):
        try:
            while True:
                c = self.s.recv(65536)
                if not c: break
                dec, self.dkey = yd.keystream_xor(c, self.dkey); self.buf += dec
                consumed = 0
                for end, desc, payload in yd.frames(self.buf, 'S>C'):
                    if desc.startswith('truncated') or desc.startswith('??'): break
                    consumed = end
                    if desc.startswith('data'): self.got.append(payload)
                    else: self.got.append(('T', desc))
                self.buf = self.buf[consumed:]
        except OSError: pass

tokens = {}
live = {}
t0 = time.time()
for t, cid, raw, payload in events:
    delay = t / 1000 - (time.time() - t0)
    if delay > 0: time.sleep(delay)
    if cid not in live:
        live[cid] = Conn(cid)
    if raw[:1] == b'd' and payload[:2] == b'\x00\x00':
        # login: replace the recorded token with a fresh one from the web endpoint
        n = struct.unpack_from('>H', payload, 1)[0]; cookie = payload[3:3 + n].decode()
        name = cookie[3:]; m = 3 + n; tn = struct.unpack_from('>H', payload, m)[0]
        newp = payload[:m] + utf(login_token(name)) + payload[m + 2 + tn:]
        raw = b'd' + raw[1:5] + struct.pack('>H', len(newp)) + newp
    live[cid].send(raw)
time.sleep(5)

total = 0
for cid in conns:
    got = [g for g in live[cid].got if not isinstance(g, tuple)]
    exp = expected[cid]
    # LCS diff
    E, A = [e.hex() for e in exp], [g.hex() for g in got]
    L = [[0] * (len(A) + 1) for _ in range(len(E) + 1)]
    for i in range(len(E) - 1, -1, -1):
        for j in range(len(A) - 1, -1, -1):
            L[i][j] = L[i+1][j+1] + 1 if E[i] == A[j] else max(L[i+1][j], L[i][j+1])
    i = j = 0; diffs = []
    while i < len(E) or j < len(A):
        if i < len(E) and j < len(A) and E[i] == A[j]: i += 1; j += 1
        elif j < len(A) and (i == len(E) or L[i][j+1] >= L[i+1][j]): diffs.append(f'  + [{j}] {A[j][:120]}'); j += 1
        else: diffs.append(f'  - [{i}] {E[i][:120]}'); i += 1
    print(f'connection {cid}: expected {len(E)}, got {len(A)}, differences {len(diffs)}')
    print('\n'.join(diffs[:40]))
    print('  transport:', [g for g in live[cid].got if isinstance(g, tuple)])
    total += len(diffs)
print('TOTAL DIFFERENCES', total)
