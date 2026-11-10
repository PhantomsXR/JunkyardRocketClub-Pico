"""Deterministic Meadow score and separated ambience; project-original synthesis.
Run with Blender's bundled Python (numpy), without third-party samples.
"""
from pathlib import Path
import numpy as np, wave, json
R=Path(__file__).resolve().parents[2]
O=R/'JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/XRLaunchPark/Audio';O.mkdir(parents=True,exist_ok=True)
sr=24000;rng=np.random.default_rng(74621);bpm=78;beat=60/bpm;duration=192*beat;n=round(duration*sr);song=np.zeros((n,2),np.float64)
metrics=[]
def save(name,data,loop=False):
 if data.ndim==1:data=data[:,None]
 peak=float(np.max(np.abs(data)));assert peak<.9 and np.isfinite(data).all()
 with wave.open(str(O/(name+'.wav')),'wb') as w:
  w.setnchannels(data.shape[1]);w.setsampwidth(2);w.setframerate(sr);w.writeframes((data*32767).astype('<i2').tobytes())
 metrics.append(dict(name=name,seconds=len(data)/sr,channels=data.shape[1],peak=peak,rms=float(np.sqrt(np.mean(data**2))),seam=float(np.max(np.abs(data[0]-data[-1]))) if loop else None))
def hz(m):return 440*2**((m-69)/12)
def note(at,midi,length,amp,pan=0,kind='felt'):
 t=np.arange(round(length*sr))/sr;f=hz(midi);tone=np.zeros(len(t))
 for j,g in enumerate([1,.17,.045,.012]):
  h=j+1;tone+=g*np.sin(2*np.pi*f*h*(1+.00022*j)*t)*np.exp(-t*(1.7+j*.9)/max(.2,length*.75))
 tone*=(1-np.exp(-t/(.012 if kind=='felt' else .055)))*np.minimum(1,(length-t)/.12)*amp
 tone+=rng.normal(0,1,len(t))*.006*amp*np.exp(-t*70)
 indices=(round(at*sr)+np.arange(len(t)))%n
 song[indices,0]+=tone*np.sqrt((1-pan)*.5);song[indices,1]+=tone*np.sqrt((1+pan)*.5)
chords=[[48,55,59,64,74],[45,52,55,60,67],[41,48,52,57,67],[43,50,55,59,64]]
melody=[[76,None,79,None],[79,None,76,None],[74,None,72,None],[71,None,74,None],[76,79,None,81],[79,None,None,76],[77,None,76,None],[74,None,71,None]]
for bar in range(48):
 start=bar*4*beat;ch=chords[bar%4];section=bar//16;phrase=bar%8
 note(start,ch[0],3.4*beat,.045,0,'bass')
 # Alternate open phrases and sparse picked replies, with room for voices and tools.
 offsets=[.25,2.25] if section==1 or phrase>=6 else [.1,1.65,3.15]
 for j,offset in enumerate(offsets):note(start+offset*beat,ch[1+(j+section)%4],2.5*beat,.07,-.18 if j%2==0 else .18)
 if phrase<5 and section!=1:
  for j,m in enumerate(melody[(bar+section*2)%8]):
   if m is not None:note(start+(j+.22)*beat,m,2.3*beat,.047,.07)
 if section==1 and phrase in [1,4]:note(start+2.2*beat,ch[-1]-12,3.1*beat,.045,-.08)
 if phrase not in [3,7]:
  for m in ch[1:4]:note(start,m,4.7*beat,.010,0,'pad')
wet=song.copy()
for delay,gain in [(.113,.12),(.227,.07),(.353,.035)]:wet+=np.roll(song,round(delay*sr),axis=0)[:,::-1]*gain
wet-=wet.mean(axis=0);wet=np.tanh(wet);wet*=.36/max(.001,np.max(np.abs(wet)))
# Continuous circular synthesis already carries tails across the loop. Remove only
# the tiny endpoint discontinuity, spreading the correction over 20 ms.
def seam(data):
 count=min(int(sr*.02),len(data)//4);d=data[0]-data[-1];data[-count:]+=np.linspace(0,1,count).reshape((-1,)+(1,)*(data.ndim-1))*d
 return data
save('clubhouse-afternoon',seam(wet),True)
count=24*sr;freq=np.fft.rfftfreq(count,1/sr);t=np.arange(count)/sr
water=np.fft.irfft(np.fft.rfft(rng.normal(0,1,count))*(freq/(freq+140))/(1+(freq/1700)**4),n=count)
water/=max(.001,np.std(water));water*=.028+.008*np.sin(2*np.pi*t/8)+.004*np.sin(2*np.pi*t/3)
for at in [1.4,4.6,8.2,12.8,17.5,21.2]:
 tt=np.arange(int(sr*.48))/sr;lap=np.convolve(rng.normal(0,1,len(tt)),np.ones(17)/17,'same');lap*=np.sin(np.pi*tt/.48)**2*.065;begin=int(at*sr);water[begin:begin+len(lap)]+=lap
save('pond-water-bed',seam(water),True)
wind=[]
for c in range(2):
 x=np.fft.irfft(np.fft.rfft(rng.normal(0,1,count))*(freq/(freq+90))/(1+(freq/650)**4),n=count);x/=max(.001,np.std(x));x*=.014*(.8+.2*np.sin(2*np.pi*t/12+c*.35));wind.append(x)
save('meadow-wind-bed',seam(np.stack(wind,axis=1)),True)
for variant,phrase in enumerate([[(.25,2600),(.42,3100),(.65,2800),(1.4,2400),(1.6,2850)],[(.3,2300),(.62,2650),(1.4,2900)],[(.2,3000),(.38,2700),(.82,2450),(1.1,2800)]]):
 bird=np.zeros(sr*3)
 for at,base in phrase:
  tt=np.arange(int(.14*sr))/sr;pitch=base+330*np.sin(tt/.14*np.pi);signal=np.sin(2*np.pi*np.cumsum(pitch)/sr)*np.sin(np.pi*tt/.14)**2*.09;begin=int(at*sr);bird[begin:begin+len(signal)]+=signal
 save('forest-bird-phrase'+('' if variant==0 else '-'+str(variant)),bird)
report={'originalComposition':True,'bpm':bpm,'sections':3,'sampleRate':sr,'license':'Project-original synthesis; no third-party samples','files':metrics}
(R/'SourceArt/XRStylizedLaunchPark/audio-report.json').write_text(json.dumps(report,indent=2))
(R/'Design/XRAudioVisualPolish/soundscape-metrics.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
