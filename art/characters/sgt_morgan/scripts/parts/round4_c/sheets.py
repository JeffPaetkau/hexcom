import cv2,numpy as np
R='renders/head_engine/'; O=R+'round4/'; g=lambda n:cv2.imread(R+n+'.png'); ref=cv2.imread('ref/reference_full.png'); K=3840/1672
def lab(im,t): im=im.copy(); cv2.rectangle(im,(0,0),(14*len(t)+20,40),(0,0,0),-1); cv2.putText(im,t,(10,29),cv2.FONT_HERSHEY_SIMPLEX,.8,(255,255,255),2,cv2.LINE_AA); return im
def sheet(out,x0,x1,y0,y1,sc,ns,dx=-56):
    W,H=int((x1-x0)*K*sc),int((y1-y0)*K*sc); f=lambda im:cv2.resize(im,(W,H),interpolation=cv2.INTER_CUBIC); a=[lab(f(ref[y0:y1,x0:x1]),'drawing')]
    for n,t in ns: a.append(lab(f(g(n)[int(y0*K):int(y1*K),int((x0+dx)*K):int((x1+dx)*K)]),t))
    cv2.imwrite(O+out,np.concatenate(a,1))
N=[('game/k10_hero','game now'),('game/kF_hero','round 3'),('r4/game/r4_hero','round 4')]; M=[('game/k10_hero63','game now 63 s'),('game/kF_hero63','round 3 63 s'),('r4/game/r4_hero63','round 4 63 s')]
sheet('1_hero_head.png',725,890,0,200,1.6,N); sheet('2_chest_up.png',640,1010,0,400,1.0,N); sheet('3_hero_63s.png',725,890,0,200,1.6,M,-14)
S=lambda d,v:cv2.imread(R+'r4/'+d+'/'+v+'.png'); f=lambda i,h=520:cv2.resize(i,(int(i.shape[1]*h/i.shape[0]),h),interpolation=cv2.INTER_AREA)
deg=[('r40','40 right'),('r20','20 right'),('r15','15 right'),('m0','0'),('l15','15 left'),('l20','20 left'),('l40','40 left')]
for v,o in (('neckR','4_turned_near.png'),('riseF','5_turned_raised.png')):
    a=[np.concatenate([lab(f(S(p+'_'+k,v)),t+' '+n) for k,n in deg[i:i+4]],1) for p,t in (('r3','round 3'),('tF','round 4')) for i in (0,3)]
    cv2.imwrite(O+o,np.concatenate(a,0))
cv2.imwrite(O+'6_profiles_behind.png',np.concatenate([np.concatenate([lab(f(S(p+'_h',v),760),t+' '+n) for v,n in (('R','his right'),('L','his left'),('back','behind'))],1) for p,t in (('r3','round 3'),('tF','round 4'))],0))
cv2.imwrite(O+'7_raised_close.png',np.concatenate([np.concatenate([lab(f(S(p+'_h',v),600),t+' '+n) for v,n in (('rise','raised'),('riseR','raised right'),('riseL','raised left'),('riseB','raised behind'))],1) for p,t in (('r3','round 3'),('tF','round 4'))],0))
