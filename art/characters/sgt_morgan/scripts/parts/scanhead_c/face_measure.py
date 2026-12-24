"""His face in a rendered still against the drawing: distances between landmarks, each over the eye distance, and the jaw
lines laid over each other (cache/scanhead/jaw.png). For settling "the jaw is too broad" and the like before touching the shape.

  "$SGT_PYIMG" scripts/parts/scanhead/face_measure.py renders/scene/still_18_2x.png        (a 200 % still, from still.sh --big)
"""
import sys; sys.path.insert(0,'scripts/parts/scanhead')
import cv2,numpy as np, geom as G
r=cv2.imread('ref/reference_full.png')[0:165,735:880,:3]; o=cv2.imread(sys.argv[1])[0:330,1470:1760,:3]
z=lambda i:cv2.resize(i,(870,990),interpolation=cv2.INTER_CUBIC); A,B=z(r),z(o)
f=lambda i:np.asarray(G.landmarks(cv2.cvtColor(i,cv2.COLOR_BGR2RGB)))[:,:2]
a,b=f(A),f(B); print(a.shape)
eye=lambda p:(p[33]+p[133])/2; eyl=lambda p:(p[362]+p[263])/2; nose=lambda p:p[1]; chin=lambda p:p[152]
d=lambda p,i,j:np.linalg.norm(p[i]-p[j])
S=lambda p:np.linalg.norm(eye(p)-eyl(p))
for n,(i,j) in {'cheekbones 234-454':(234,454),'jaw 172-397':(172,397),'lower jaw 136-365':(136,365),'chin width 149-378':(149,378),'brow-chin 9-152':(9,152),'nose-chin 1-152':(1,152),'nose length 6-1':(6,1),'nose width 129-358':(129,358),'mouth 61-291':(61,291),'R eye height 159-145':(159,145),'L eye height 386-374':(386,374),'brow-eye R 105-159':(105,159),'brow-eye L 334-386':(334,386)}.items():
    print('%-22s drawn %.3f ours %.3f  ratio %.3f'%(n,d(a,i,j)/S(a),d(b,i,j)/S(b),d(b,i,j)/S(b)/(d(a,i,j)/S(a))))
print('eye distance px (at 6x): drawn %.1f ours %.1f'%(S(a),S(b)))
# similarity-align ours to the drawing on eyes+nose+mouth, show ovals
k=[33,133,362,263,1,61,291,6]; X=b[k]; Y=a[k]; mx,my=X.mean(0),Y.mean(0); U,s,Vt=np.linalg.svd((Y-my).T@(X-mx)); R=U@np.diag([1,np.sign(np.linalg.det(U@Vt))])@Vt; c=s.sum()/((X-mx)**2).sum(); bb=(b-mx)@(c*R).T+my
ov=[234,93,132,58,172,136,150,149,176,148,152,377,400,378,379,365,397,288,361,323,454]; e=bb[ov]-a[ov]; print('oval offsets px at 1x (x,y):',(e/6).round(1).tolist())
C=A.copy(); [cv2.polylines(C,[p[ov].astype(int).reshape(-1,1,2)],False,q,2) for p,q in ((a,(0,255,0)),(bb,(0,0,255)))]; cv2.imwrite('cache/scanhead/jaw.png',np.concatenate([C,B],1))
