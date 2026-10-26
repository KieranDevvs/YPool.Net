#!/usr/bin/env python3
r"""Converts Java string literals to exact C# string literals.

Usage: java_strings.py <file.java> <line-number> [<occurrence>]
Prints the C# literal for the n-th (default 1st) string literal that starts on that line (the literal may continue
over several lines with '+'; adjacent concatenated literals are joined). Java octal escapes (\0..\377) and \uXXXX
are decoded exactly; the result is re-encoded with \uXXXX for anything outside printable ASCII.
"""
import sys

def parse_java_literal(src, i):
    assert src[i] == '"'
    i += 1
    out = []
    while src[i] != '"':
        c = src[i]
        if c == '\\':
            n = src[i + 1]
            if n in '01234567':
                j = i + 1
                digits = ''
                maxlen = 3 if n in '0123' else 2
                while j < len(src) and len(digits) < maxlen and src[j] in '01234567':
                    digits += src[j]
                    j += 1
                out.append(chr(int(digits, 8)))
                i = j
                continue
            if n == 'u':
                k = i + 1
                while src[k] == 'u':
                    k += 1
                out.append(chr(int(src[k:k + 4], 16)))
                i = k + 4
                continue
            out.append({'n': '\n', 't': '\t', 'b': '\b', 'r': '\r', 'f': '\f', '"': '"', "'": "'", '\\': '\\'}[n])
            i += 2
            continue
        out.append(c)
        i += 1
    return ''.join(out), i + 1

def read_literal(src, start):
    """Reads one literal or a '+'-joined chain of literals starting at src[start] == '"'."""
    text, i = parse_java_literal(src, start)
    while True:
        j = i
        while j < len(src) and src[j] in ' \t\r\n':
            j += 1
        if j < len(src) and src[j] == '+':
            k = j + 1
            while src[k] in ' \t\r\n':
                k += 1
            if src[k] == '"':
                more, i = parse_java_literal(src, k)
                text += more
                continue
        return text

def to_cs(text):
    parts = []
    for ch in text:
        o = ord(ch)
        if ch == '"':
            parts.append('\\"')
        elif ch == '\\':
            parts.append('\\\\')
        elif 32 <= o < 127:
            parts.append(ch)
        else:
            parts.append('\\u%04x' % o)
    return '"' + ''.join(parts) + '"'

def literal_at(path, line, occurrence=1):
    raw = open(path, encoding='latin-1').read()
    lines = raw.split('\n')
    offset = sum(len(l) + 1 for l in lines[:line - 1])
    i = offset
    for _ in range(occurrence):
        i = raw.index('"', i)
        if _ < occurrence - 1:
            _, i = parse_java_literal(raw, i)
    return read_literal(raw, i)

if __name__ == '__main__':
    print(to_cs(literal_at(sys.argv[1], int(sys.argv[2]), int(sys.argv[3]) if len(sys.argv) > 3 else 1)))
