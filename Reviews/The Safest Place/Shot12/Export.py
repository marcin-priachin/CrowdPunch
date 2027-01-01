from pathlib import Path
import subprocess as sp
import shutil,json,array,argparse,wave
parser=argparse.ArgumentParser()
parser.add_argument('take',type=int,nargs='?',default=1)
parser.add_argument('--no-hat',action='store_true')
args=parser.parse_args()
work=Path('Library/SafestPlace/12')
if args.no_hat:
    work=work/'no-hat'
reviews=Path('Reviews/The Safest Place')
old=reviews/'The-Safest-Place-v02.mp4'
variant='-no-hat' if args.no_hat else ''
shot=reviews/f'Shot-12{variant}-v{args.take:02d}.mp4'
cut=reviews/f'The-Safest-Place-with-Shot-12{variant}-v{args.take:02d}.mp4'
if shot.exists() or cut.exists() or shot.with_suffix('.png').exists():
    raise SystemExit('Take already exists. Supply an unused take number.')
def ff(*args):
    return sp.check_output(['ffmpeg','-hide_banner','-v','error',*map(str,args)])

audio=work/'Landing.wav'
if args.no_hat:
    audio=work/'Silence.wav'
    with wave.open(str(audio),'wb') as sound:
        sound.setparams((2,2,48000,0,'NONE','NONE'))
        sound.writeframes(bytes(2*48000*2*2))
ff('-n','-framerate',60,'-i',work/'frames/%03d.png','-i',audio,
   '-vf','scale=out_color_matrix=bt709:flags=accurate_rnd+full_chroma_int,format=yuv420p',
   '-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709',
   '-c:v','libx264','-preset','medium','-qp',15,'-c:a','aac','-b:a','256k','-movflags','+faststart',shot)
# Copy both H.264 streams directly. Join the audio at the exact sample, before AAC padding.
for title,file in [('body',old),('title',shot)]:
    ff('-y','-i',file,'-map','0:v','-c:v','copy',work/(title+'.mp4'))
(work/'splice.txt').write_text("file 'body.mp4'\nduration 13.800\nfile 'title.mp4'\nduration 2.000\n")
ff('-n','-f','concat','-safe',0,'-i',work/'splice.txt','-i',old,'-i',audio,
   '-filter_complex','[1:a]atrim=end_sample=662400,asetpts=PTS-STARTPTS[body];[body][2:a]concat=n=2:v=0:a=1[a]',
   '-map','0:v','-map','[a]','-c:v','copy','-c:a','aac','-b:a','320k','-movflags','+faststart',cut)

def frames(path):
    return [l.split(b',')[-1] for l in ff('-i',path,'-map','0:v','-f','framemd5','-').splitlines() if not l.startswith(b'#')]
def verify(path,n):
    v,a=json.loads(sp.check_output(['ffprobe','-v','error','-show_streams','-of','json',str(path)]))['streams']
    print(path,v['width'],v['height'],v['avg_frame_rate'],v['nb_frames'],v['duration'],a['duration'],a['sample_rate'],a['channels'])
    assert (v['width'],v['height'],v['avg_frame_rate'],int(v['nb_frames']))==(1080,1920,'60/1',n)
    assert float(v['duration'])==n/60==float(a['duration'])
    assert (a['sample_rate'],a['channels'])==('48000',2)
    x=array.array('f',ff('-i',path,'-vn','-f','f32le','-'))
    print('peak',max(map(abs,x)))
    if not args.no_hat or n==948:
        assert .1<max(map(abs,x))<1
    if n==948:
        print('hold',max(map(abs,x[720*1600:750*1600])))
        assert not any(x[720*1600:750*1600])
    offset=(n-120)*1600
    if args.no_hat:
        assert not any(x[offset:])
        print('Silent end card verified')
        return
    print('plop and chime',[(f,round(max(map(abs,x[offset+f*1600:offset+(f+1)*1600])),3)) for f in (0,25,35,40,41,54,57,62,88,119)])
verify(shot,120)
verify(cut,948)
assert frames(old)+frames(shot)==frames(cut)
print('All 948 picture frames match their sources.')
shutil.copyfile(work/'frames/062.png',shot.with_suffix('.png'))

