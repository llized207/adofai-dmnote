#!/usr/bin/env python3
# MediaPipe 얼굴 모델(tflite, Apache-2.0) 두 개를 모드가 읽는 작은 파일(data/facenet.bin)로 바꿔요.
# 쓰는 법: pip install tflite numpy; python3 tools/make_facenet.py face_detection_short_range.tflite face_landmark.tflite data/facenet.bin
# 모양: 'FN01', 모델마다 [텐서 수, 텐서(높이 너비 채널), 연산 수, 연산(종류, 인자 int들, 무게 half들)], 입력·출력 번호
import struct, sys
import numpy as np, tflite
from tflite import *

names = {getattr(BuiltinOperator, k): k for k in dir(BuiltinOperator) if not k.startswith('_')}
out = bytearray(b'FN01')
I = lambda *v: out.extend(struct.pack('<%di' % len(v), *[int(x) for x in v]))

def convert(path):
    m = Model.GetRootAsModel(open(path, 'rb').read(), 0); g = m.Subgraphs(0)
    shape = lambda i: g.Tensors(i).ShapeAsNumpy().tolist()
    same = {}   # DEQUANTIZE 결과 → 원래 상수
    def const(i):
        t = g.Tensors(same.get(i, i)); d = m.Buffers(t.Buffer()).DataAsNumpy().tobytes()
        return np.frombuffer(d, {0: np.float32, 1: np.float16, 2: np.int32}[t.Type()]).reshape(t.ShapeAsNumpy())
    half = lambda a: out.extend(np.asarray(a, np.float16).tobytes())
    ids, dims, ops = {}, [], []
    def tid(i):
        if i not in ids:
            s = shape(i); s = s[1:] if len(s) == 4 else [1] + s[1:]; ids[i] = len(dims); dims.append(s)
        return ids[i]
    for i in range(g.OperatorsLength()):
        o = g.Operators(i); c = m.OperatorCodes(o.OpcodeIndex()); k = names[max(c.BuiltinCode(), c.DeprecatedBuiltinCode())]
        a = [int(v) for v in o.InputsAsNumpy()]; b = int(o.Outputs(0)); t = o.BuiltinOptions()
        def opt(C): q = C(); q.Init(t.Bytes, t.Pos); return q
        if k == 'DEQUANTIZE': same[b] = a[0]; continue
        if k in ('CONV_2D', 'DEPTHWISE_CONV_2D'):
            q = opt(Conv2DOptions if k == 'CONV_2D' else DepthwiseConv2DOptions); w = const(a[1])
            assert q.DilationHFactor() == 1 and q.FusedActivationFunction() == 0 and q.StrideH() == q.StrideW()
            if k != 'CONV_2D': assert q.DepthMultiplier() == 1; w = w[0]
            ops.append((1 if k == 'CONV_2D' else 2, [tid(a[0]), tid(b), w.shape[-3] if k == 'CONV_2D' else w.shape[0], q.StrideH(), 1 - q.Padding()], [w, const(a[2])]))
        elif k == 'PRELU': ops.append((3, [tid(a[0]), tid(b)], [const(a[1])]))
        elif k == 'RELU': ops.append((3, [tid(a[0]), tid(b)], [np.zeros(shape(b)[-1])]))
        elif k == 'ADD': assert opt(AddOptions).FusedActivationFunction() == 0; ops.append((4, [tid(a[0]), tid(a[1]), tid(b)], []))
        elif k == 'MAX_POOL_2D': q = opt(Pool2DOptions); assert q.StrideH() == q.FilterHeight() == 2; ops.append((5, [tid(a[0]), tid(b)], []))
        elif k == 'PAD': p = const(a[1]); assert not p[:3].any() and p[3][0] == 0; ops.append((6, [tid(a[0]), tid(b)], []))
        elif k == 'RESHAPE': ops.append((7, [tid(a[0]), tid(a[0]), tid(b)], []))
        elif k == 'CONCATENATION': ops.append((7, [tid(a[0]), tid(a[1]), tid(b)], []))
        else: raise SystemExit('모르는 연산 ' + k)
    ins = [tid(int(v)) for v in g.InputsAsNumpy()]; outs = [(tid(int(v)), g.Tensors(int(v)).Name()) for v in g.OutputsAsNumpy()]
    I(len(dims)); [I(*d) for d in dims]; I(len(ops))
    for kind, args, ws in ops:
        I(kind, *args)
        for w in ws: half(w)
    print(path, len(ops), 'ops', ins, outs)
    I(ins[0], len(outs), *[o[0] for o in outs])

for p in sys.argv[1:3]: convert(p)
open(sys.argv[3], 'wb').write(out); print(len(out), 'bytes')
