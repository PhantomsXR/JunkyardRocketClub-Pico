"""Offline asset audition, not a headset recording or spatial audio measurement."""
from pathlib import Path
import wave,json,numpy as np
R=Path(__file__).resolve().parents[2];folder=R/'JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/XRLaunchPark/Audio';sr=24000;length=30;count=sr*length;t=np.arange(count)/sr

def read(path):
 with wave.open(str(path)) as w:
  assert w.getsampwidth()==2
  data=np.frombuffer(w.readframes(w.getnframes()),'<i2').astype(np.float64).reshape(-1,w.getnchannels())/32768;rate=w.getframerate()
 if rate!=sr:data=np.stack([np.interp(np.arange(round(len(data)*sr/rate))*rate/sr,np.arange(len(data)),data[:,i]) for i in range(data.shape[1])],axis=1)
 return data
phase=np.ones(count);phase[(t>=10)&(t<13)]=.25;phase[(t>=13)&(t<21.2)]=.4
# Exponential phase envelope equivalent to the existing five-per-second response.
for i in range(1,len(phase)):phase[i]=phase[i-1]+(phase[i]-phase[i-1])*(1-np.exp(-5/sr))
mix=read(folder/'clubhouse-afternoon.wav')[:count]*(.12*phase[:,None])
for name,gain in [('pond-water-bed',.20),('meadow-wind-bed',.12)]:
 a=read(folder/(name+'.wav'));a=np.tile(a,(int(np.ceil(count/len(a))),1))[:count];mix+=a*gain*(.6+.4*phase[:,None])
events=[(3,'snap-paper',.70,-.12),(5.2,'snap-tape',.70,.08),(7.4,'snap-metal',.70,.14),(10,'count',.55,0),(11,'count',.55,0),(12,'count',.55,0),(13,'launch',.50,0),(15.3,'coast',.15,0),(18,'record',.30,0),(21.2,'water',.40,0)]
for at,key,gain,pan in events:
 a=read(folder/'SFX'/(key+'.wav'));a=a[:,0];offset=int(sr*at);n=min(len(a),count-offset);mix[offset:offset+n,0]+=a[:n]*gain*np.sqrt(1-pan);mix[offset:offset+n,1]+=a[:n]*gain*np.sqrt(1+pan)
mix[:sr//20]*=np.linspace(0,1,sr//20)[:,None];mix[-sr//2:]*=np.linspace(1,0,sr//2)[:,None];assert np.max(np.abs(mix))<.95
out=R/'Design/XRAudioVisualPolish/soundscape-preview.wav'
with wave.open(str(out),'wb') as w:w.setnchannels(2);w.setsampwidth(2);w.setframerate(sr);w.writeframes((mix*32767).astype('<i2').tobytes())
(out.with_suffix('.json')).write_text(json.dumps({'seconds':length,'sampleRate':sr,'peak':float(np.max(np.abs(mix))),'kind':'offline asset audition; not headset or HRTF capture','realMicrophoneUsed':False,'events':events},indent=2));print(out)
