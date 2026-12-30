from pathlib import Path
from array import array
import subprocess as sp
import math, wave

work=Path('Library/SafestPlace/12')
root=Path('Assets/CrowdPunch/Marketing/Cartoons')
cartoon=root/'The Safest Place'/'Audio'
old=root/'A Little to the Left'/'Audio'
fx=Path('Assets/CrowdPunch/SFX')
mix=[0.]*(2*48000*2)

def hit(file, frame, rate, level, pan, hp, lp, length, tail=.06):
    filt=f'aresample=48000,asetrate={round(48000*rate)},aresample=48000,highpass=f={hp},lowpass=f={lp}'
    src=array('f',sp.check_output(['ffmpeg','-v','error','-i',str(file),'-af',filt,'-ac','1','-f','f32le','-']))
    peak=max(range(0,len(src),80),key=lambda j:sum(x*x for x in src[j:j+80]))
    start=round(800*frame)-peak
    gain=level/max(map(abs,src))
    n=min(len(src),round(48000*length))
    print(file.name,start,peak,round(n/800,2))
    for j in range(n):
        pos=(j+start)*2
        if not (0<=pos<len(mix)-1): continue
        v=src[j]*gain*min(1,j/80,(n-j-1)/(48000*tail))
        mix[pos]+=v*math.sqrt(1-pan)
        mix[pos+1]+=v*math.sqrt(1+pan)

# Air, felt on the letter, a small round plop, the second contact and the hatband glint.
hit(cartoon/'Brim.wav',35.3,.57,.13,-.22,170,5100,.43)
hit(cartoon/'Hat bob.wav',40,.77,.26,-.33,80,4400,.23)
hit(fx/'water-splash-slime-sfx'/'bubble_02.ogg',40.75,1.3,.27,-.32,120,3500,.27)
hit(cartoon/'Hat bob.wav',54,1.25,.13,-.28,210,5200,.12)
hit(old/'Moral support - ping.wav',57,1.12,.14,-.24,620,9600,.85,.14)
hit(old/'Moral support - ping.wav',60,1.12,.039,.41,780,6900,.72,.19)
print('Peak',max(map(abs,mix)))
assert max(map(abs,mix))<.95
with wave.open(str(work/'Landing.wav'),'wb') as sound:
    sound.setparams((2,2,48000,0,'NONE','NONE'))
    sound.writeframes(array('h',[round(v*32767) for v in mix]).tobytes())

