#!/usr/bin/env python3
# tools/loc.tsv (한국어 \t English \t 中文 \t 日本語) 를 src/Core/LocData.cs 로 바꿔요.
# 번역을 고칠 땐 loc.tsv만 고치고 이 스크립트를 다시 돌려요.
import sys, os
here = os.path.dirname(os.path.abspath(__file__))
rows, seen = [], {}
for n, line in enumerate(open(os.path.join(here, 'loc.tsv'), encoding='utf-8').read().split('\n'), 1):
    if not line: continue
    f = line.split('\t')
    if len(f) != 4 or not all(x.strip() for x in f): sys.exit('loc.tsv %d줄: 칸이 4개가 아니거나 비어 있어요' % n)
    if f[0] in seen:
        if seen[f[0]] != f: sys.exit('loc.tsv %d줄: 같은 키에 다른 번역 %r' % (n, f[0]))
        continue
    seen[f[0]] = f; rows.append(f)
def esc(s): return s.replace('\\n', '\n').replace('\\', '\\\\').replace('"', '\\"').replace('\n', '\\n')
out = ['// 이 파일은 tools/gen_loc.py 가 tools/loc.tsv 에서 만들어요. 직접 고치지 마세요.',
       '// ADOFAI KeyViewer - Copyright (C) 2026 라이즈 llized', '// SPDX-License-Identifier: GPL-3.0-only',
       'namespace DMNoteKeyViewer.Core', '{', '    internal static class LocData', '    {',
       '        // 한국어, English, 中文, 日本語', '        internal static readonly string[][] Rows = {']
for f in rows: out.append('            new[] { %s },' % ', '.join('"%s"' % esc(x) for x in f))
out += ['        };', '    }', '}', '']
open(os.path.join(here, '..', 'src', 'Core', 'LocData.cs'), 'w', encoding='utf-8').write('\n'.join(out))
print(len(rows), '개')
