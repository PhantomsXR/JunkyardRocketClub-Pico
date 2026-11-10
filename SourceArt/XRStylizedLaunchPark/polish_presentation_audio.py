"""XR-only edits of the project's original Foley; mobile source bank is read-only."""
from pathlib import Path
import wave,json,numpy as np
R=Path(__file__).resolve().parents[2];source=R/'JunkyardRocketClub/Assets/JunkyardRocketClub/Audio';out=R/'JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/XRLaunchPark/Audio/SFX';out.mkdir(exist_ok=True)
keys={'grab':(.060,2700),'snap':(.095,3800),'snap-paper':(.070,3000),'snap-metal':(.082,5700),'unsnap':(.075,3400),'pour':(.070,4300),'pump':(.075,2600),'vent':(.070,3500),'launch':(.145,4800),'burst':(.14,4500),'land':(.10,3300),'water':(.105,4600),'break':(.10,4400),'separate':(.09,3600),'stage':(.10,4200),'coast':(.075,3800),'apogee':(.075,4200),'record':(.11,5200),'fail':(.065,2700),'count':(.10,3600)}
report=[]
def save(name,data,sr,target):
 data-=data.mean();freq=np.fft.rfftfreq(len(data),1/sr)
 # Zero-phase offline tonal polish; runtime incurs no extra DSP filters.
 data=np.fft.irfft(np.fft.rfft(data)*(freq/(freq+45))/(1+(freq/target[1])**4),n=len(data))
 a=min(len(data)//8,int(.003*sr));b=min(len(data)//5,int(.022*sr));data[:a]*=np.sin(np.linspace(0,np.pi/2,a))**2;data[-b:]*=np.sin(np.linspace(np.pi/2,0,b))**2
 rms=np.sqrt(np.mean(data**2));data*=min(2.5,target[0]/max(.0001,rms));data=np.tanh(data*.85)/.85
 if np.max(np.abs(data))>.72:data*=.72/np.max(np.abs(data))
 with wave.open(str(out/(name+'.wav')),'wb') as w:w.setnchannels(1);w.setsampwidth(2);w.setframerate(sr);w.writeframes((data*32767).astype('<i2').tobytes())
 report.append(dict(key=name,seconds=len(data)/sr,peak=float(np.max(np.abs(data))),rms=float(np.sqrt(np.mean(data**2))),dc=float(data.mean()),endpoint=float(max(abs(data[0]),abs(data[-1])))))
for p in source.glob('*.wav'):
 name=p.stem;key=name.rsplit('-',1)[0] if name.rsplit('-',1)[-1].isdigit() else name
 if key not in keys:continue
 with wave.open(str(p)) as w:
  sr=w.getframerate();channels=w.getnchannels();width=w.getsampwidth();raw=w.readframes(w.getnframes())
  if width==3:
   b=np.frombuffer(raw,np.uint8).astype(np.int32).reshape(-1,3);words=b[:,0]|(b[:,1]<<8)|(b[:,2]<<16);data=((words^0x800000)-0x800000).astype(np.float64)/8388608
  else:
   assert width==2;data=np.frombuffer(raw,'<i2').astype(np.float64)/32768
  data=data.reshape(-1,channels).mean(axis=1)
 save(name,data,sr,keys[key])
for i in range(3):
 sr=48000;rng=np.random.default_rng(8744+i);t=np.arange(round(sr*(.22+i*.012)))/sr;noise=rng.normal(0,1,len(t));freq=np.fft.rfftfreq(len(t),1/sr)
 noise=np.fft.irfft(np.fft.rfft(noise)/(1+(freq/2800)**4),n=len(t));noise/=max(.001,noise.std())
 envelope=(1-np.exp(-t*400))*np.exp(-t*25)*(1+.24*np.sin(t*(190+i*13)))
 data=(noise*.08+np.sin(2*np.pi*(160+i*12)*t)*.012)*envelope
 save('snap-tape'+('' if i==0 else '-'+str(i)),data,sr,(.060,3200))
assert all(x['peak']<=.721 and x['endpoint']<.00001 for x in report)
(R/'Design/XRAudioVisualPolish/sfx-metrics.json').write_text(json.dumps({'originalSourceUnchanged':True,'xrOnly':True,'clips':report},indent=2));print('Created',len(report),'XR Foley clips; no source-bank writes')
