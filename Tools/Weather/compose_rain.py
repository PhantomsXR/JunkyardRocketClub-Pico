import numpy as np,wave
from pathlib import Path
rate=24000;seconds=16;n=rate*seconds;rng=np.random.default_rng(6679)
f=np.fft.rfftfreq(n,1/rate);phase=rng.uniform(0,2*np.pi,len(f));shape=(f/180)**.7/(1+(f/1700)**1.6);shape[0]=0
signal=np.fft.irfft(shape*np.exp(phase*1j),n);signal/=max(1e-9,np.std(signal));t=np.arange(n)/rate
signal*=.08*(1+.12*np.sin(t*2*np.pi/8)+.06*np.sin(t*2*np.pi/2))
for _ in range(145):
 start=int(rng.integers(n));duration=int(rate*.045);d=np.arange(duration)/rate
 drop=.018*np.sin(2*np.pi*(rng.uniform(900,1900)*d-650*d*d))*np.exp(-d*110)*np.minimum(1,d*1000)
 np.add.at(signal,(start+np.arange(duration))%n,drop)
signal=np.tanh(signal*1.7)*.8
out=Path('JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/XRLaunchPark/Audio/MeadowRain.wav');out.parent.mkdir(parents=True,exist_ok=True)
with wave.open(str(out),'wb') as w:w.setnchannels(1);w.setsampwidth(2);w.setframerate(rate);w.writeframes((signal*32767).astype('<i2').tobytes())
print(str(out),out.stat().st_size)
