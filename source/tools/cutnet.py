# u2netp.onnx (Apache-2.0) → cutout.bin : 320x320 고정, 최종 출력 하나, 가중치 float16
import onnx,numpy as np,struct,sys,onnxruntime as ort
from onnx import numpy_helper,shape_inference
m=onnx.load(sys.argv[1]);g=m.graph
W={i.name:numpy_helper.to_array(i) for i in g.initializer}
# 모든 중간 크기를 실제로 돌려서 구해요
m2=onnx.load(sys.argv[1]); want=[n.output[0] for n in g.node if n.op_type in('Conv','Relu','MaxPool','Resize','Add','Concat','Sigmoid')]
have={o.name for o in m2.graph.output}
for w in want:
    if w not in have: m2.graph.output.append(onnx.helper.make_empty_tensor_value_info(w))
s=ort.InferenceSession(m2.SerializeToString(),providers=['CPUExecutionProvider'])
names=[o.name for o in s.get_outputs()]
r=dict(zip(names,s.run(None,{g.input[0].name:np.random.rand(1,3,320,320).astype('f')})))
shape={k:v.shape for k,v in r.items()}
final=g.output[0].name
P={n.output[0]:n for n in g.node}
order=[];seen=set()
def visit(n):
    if n in seen or n not in P: return
    seen.add(n);nd=P[n]
    ins={'Conv':1,'Relu':1,'MaxPool':1,'Resize':1,'Sigmoid':1}.get(nd.op_type,len(nd.input))
    for i in nd.input[:ins]: visit(i)
    order.append(nd)
sys.setrecursionlimit(10000);visit(final)
cons={}
for nd in order:
    k={'Conv':1,'Relu':1,'MaxPool':1,'Resize':1,'Sigmoid':1}.get(nd.op_type,len(nd.input))
    for i in nd.input[:k]: cons[i]=cons.get(i,0)+1
ids={g.input[0].name:0};ops=[];macs=0
def tid(n):
    if n not in ids: ids[n]=len(set(ids.values()))
    return ids[n]
relu_of={nd.input[0]:nd.output[0] for nd in order if nd.op_type=='Relu'}
nid=1
for nd in order:
    o=nd.output[0];t=nd.op_type;A={a.name:a for a in nd.attribute}
    if t=='Relu':
        ids[o]=ids[nd.input[0]];continue   # Conv에 합쳤어요
    c,h,w=shape[o][1:]
    ids[o]=nid;nid+=1
    if t=='Conv':
        w0=W[nd.input[1]];b=W[nd.input[2]];k=w0.shape[2];d=list(A['dilations'].ints)[0]
        fused=o in relu_of;assert not fused or cons[o]==1
        macs+=w0.size*h*w
        ops.append(struct.pack('<BHHHHHBBB',1,ids[nd.input[0]],ids[o],c,h,w,k,d,1 if fused else 0)+struct.pack('<H',w0.shape[1])+w0.astype('<f2').tobytes()+b.astype('<f4').tobytes())
    elif t=='MaxPool': ops.append(struct.pack('<BHHHHH',2,ids[nd.input[0]],ids[o],c,h,w))
    elif t=='Resize': ops.append(struct.pack('<BHHHHH',3,ids[nd.input[0]],ids[o],c,h,w))
    elif t=='Add': ops.append(struct.pack('<BHHHHHH',4,ids[nd.input[0]],ids[o],c,h,w,ids[nd.input[1]]))
    elif t=='Concat': ops.append(struct.pack('<BHHHHHB',5,ids[nd.input[0]],ids[o],c,h,w,len(nd.input))+b''.join(struct.pack('<H',ids[i]) for i in nd.input))
    elif t=='Sigmoid': ops.append(struct.pack('<BHHHHH',6,ids[nd.input[0]],ids[o],c,h,w))
    else: raise Exception(t)
open(sys.argv[2],'wb').write(b'KVCN'+struct.pack('<HHH',1,nid,len(ops))+b''.join(ops))
print('ops',len(ops),'tensors',nid,'GMac',macs/1e9)
