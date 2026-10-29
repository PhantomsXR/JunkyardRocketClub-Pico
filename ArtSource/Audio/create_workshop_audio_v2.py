"""Original workshop Foley v2: aerated water, PET, paper and small metal.
All source signals are synthesized here, with a fixed seed. No downloaded recordings.
48 kHz mono PCM, bounded peaks, click-free one-shots and periodic noise loops.
"""
from pathlib import Path
import json, wave
import numpy as np
ROOT=Path(__file__).resolve().parents[2]/"JunkyardRocketClub"
OUT=ROOT/'Assets/JunkyardRocketClub/Audio'
QA=ROOT.parent/'Design/AudioV18'
QA.mkdir(parents=True,exist_ok=True)
SR=48000
rng=np.random.default_rng(281026)
clips={}; stats={}
def t(d): return np.arange(round(d*SR))/SR
def band(n,lo,hi):
    f=np.fft.rfftfreq(n,1/SR)
    shape=(1-np.exp(-(f/max(lo,1))**4))*np.exp(-(f/hi)**4)
    y=np.fft.irfft(np.fft.rfft(rng.normal(size=n))*shape,n=n)
    return y/(np.std(y)+1e-12)
def edge(x,a=.002,r=.04):
    x=x.copy(); na=min(len(x)//2,round(a*SR));nr=min(len(x)//2,round(r*SR))
    x[:na]*=np.sin(np.linspace(0,np.pi/2,na))**2
    x[-nr:]*=np.cos(np.linspace(0,np.pi/2,nr))**2
    return x
def modes(time,freqs,decay):
    y=np.zeros(len(time))
    for i,f in enumerate(freqs):
        y+=np.sin(2*np.pi*f*time+rng.uniform(-.1,.1))*np.exp(-time*(decay+i*11))/(i+1)**1.5
    return y
def place(x,y,at,gain=1):
    start=round(at*SR); n=min(len(x)-start,len(y))
    if n>0:x[start:start+n]+=y[:n]*gain
def bubble(d=.075):
    u=t(d);f=rng.uniform(450,1600)
    return np.sin(2*np.pi*(f*u+f*2.7*u*u))*np.exp(-u*rng.uniform(45,95))*(1-np.exp(-u*2200))
def water(d,rate=90):
    u=t(d); x=.25*band(len(u),250,6500)
    # Irregular droplets, not a repeated musical pitch or evenly spaced oscillator.
    for at in rng.uniform(0,d,round(d*rate)):place(x,bubble(rng.uniform(.025,.085)),at,rng.uniform(.04,.17))
    return x
def pet(d=.28):
    u=t(d)
    return .45*modes(u,[rng.uniform(155,200),420,1020,1840],24)+.12*band(len(u),700,6500)*np.exp(-u*65)
def metal(d=.2):
    u=t(d)
    return .4*modes(u,[rng.uniform(880,1100),2530,4370],43)+.08*band(len(u),1500,8500)*np.exp(-u*150)
def paper(d=.2):
    u=t(d); env=np.exp(-u*23)*(.6+.4*np.sin(2*np.pi*29*u)**2)
    return .28*band(len(u),600,6400)*env+.11*modes(u,[310,710],52)
def save(name,x,peak=.5,loop=False):
    if not loop:x=edge(x)
    x-=np.mean(x);x*=peak/(np.max(np.abs(x))+1e-12)
    if not loop:x[0]=x[-1]=0
    # Periodic FFT source plus an integral-cycle modulation gives a continuous loop.
    if loop:
        correction=x[-1]-x[0]
        x[-96:]-=np.linspace(0,correction,96)
    assert np.isfinite(x).all() and max(abs(x))<.86
    pcm=np.round(x*8388607).astype('<i4').view(np.uint8).reshape(-1,4)[:,:3].tobytes()
    with wave.open(str(OUT/(name+'.wav')),'wb') as w:
        w.setnchannels(1);w.setsampwidth(3);w.setframerate(SR);w.writeframes(pcm)
    up=np.fft.irfft(np.fft.rfft(x),n=4*len(x))*4
    clips[name]=x
    stats[name]=dict(seconds=round(len(x)/SR,3),peak_dbfs=round(20*np.log10(max(abs(x))+1e-12),2),
        true_peak_dbfs=round(20*np.log10(max(abs(up))+1e-12),2),
        rms_dbfs=round(20*np.log10(np.sqrt(np.mean(x*x))+1e-12),2),loop=loop,
        edge_step=float(abs(x[0]-x[-1])))
def variants(name,recipe,peak):
    for i in range(3):save(name+('' if i==0 else '-'+str(i)),recipe(i),peak)
# Physical actions retain distinct acoustic identities.
variants('tap',lambda i:pet(.085)*np.exp(-t(.085)*35),.29)
variants('grab',lambda i:paper(.13)+pet(.13)*.28,.25)
variants('snap',lambda i:pet(.24)+metal(.24)*.2,.52)
variants('snap-paper',lambda i:paper(.24)+pet(.24)*.15,.46)
variants('snap-metal',lambda i:metal(.25)+pet(.25)*.2,.48)
variants('unsnap',lambda i:paper(.2)+pet(.2)*.35,.35)
variants('pour',lambda i:water(.38)*np.sin(np.pi*t(.38)/.38)**1.2,.43)
u=t(.32);save('pump',band(len(u),160,3800)*np.sin(np.pi*u/.32)**1.3+pet(.32)*.24,.48)
u=t(.43);save('vent',band(len(u),650,7000)*(1-np.exp(-u*180))*np.exp(-u*10),.49)
u=t(.09);save('count',modes(u,[760,1540,3200],62)+band(len(u),1800,5500)*np.exp(-u*180)*.09,.37)
def launch(i):
    u=t(.62);x=.48*water(.62)*(1-np.exp(-u*140))*np.exp(-u*6.2)
    place(x,pet(.28),0,.42);place(x,metal(.13),.008,.11)
    return x
variants('launch',launch,.78)
u=t(6)
for name,lo,hi,peak in [('thrust-loop',240,7200,.42),('pressure-air-loop',900,7400,.31),('flight-air',120,2300,.24)]:
    x=band(len(u),lo,hi)*(.85+.10*np.cos(2*np.pi*7*u/6)+.05*np.sin(2*np.pi*19*u/6))
    # No fixed isolated bubble chirps inside the repeating bed.
    save(name,x,peak,True)
u=t(.3);save('coast',band(len(u),550,6000)*np.exp(-u*16)*(1-np.exp(-u*450)),.32)
def splash(i):
    u=t(.95);x=water(.95,150)*(1-np.exp(-u*320))*np.exp(-u*6)
    x+=.2*band(len(u),90,850)*np.exp(-u*23)
    for at in [.18,.27,.39,.51]:place(x,bubble(.13),at,.16)
    return x
variants('water',splash,.69)
def burst(i):
    u=t(.65);x=pet(.65)*.45+band(len(u),650,8500)*(1-np.exp(-u*900))*np.exp(-u*13)*.45
    for at in [.022,.052,.103,.18]:place(x,pet(.15),at,.14*np.exp(-at*6))
    return x
variants('burst',burst,.78)
variants('break',lambda i:paper(.32)+metal(.32)*.23+pet(.32)*.3,.50)
variants('separate',lambda i:metal(.24)*.4+band(round(.24*SR),600,6000)*np.exp(-t(.24)*20)*.16,.46)
variants('stage',lambda i:launch(i)*np.exp(-t(.62)*2),.60)
def land(i):
    u=t(.6);x=pet(.6)*.8+paper(.6)*.45
    for at in [.035,.09,.18]:place(x,pet(.13),at,.18*np.exp(-at*4))
    return x
variants('land',land,.66)
# Restrained, warm club motifs; no musical layer under every action.
for name,notes,d,peak in [('apogee',[(0,784),(.105,1046.5)],.42,.24),
                          ('record',[(0,523.25),(.11,659.25),(.24,784),(.38,1046.5)],.85,.39)]:
    u=t(d);x=np.zeros(len(u))
    for at,f in notes:
        v=np.maximum(0,u-at);x+=(u>=at)*modes(v,[f,f*2.76,f*5.4],16)*(1-np.exp(-v*800))
    save(name,x,peak)
u=t(.21);save('fail',pet(.21)*np.exp(-u*16)+paper(.21)*.6,.24)
order=['tap','snap-paper','snap-metal','pump','pour','count','launch','thrust-loop','pressure-air-loop','coast','apogee','land','water','burst','separate','record']
reel=[]
for key in order:
    x=clips[key]
    if stats[key]['loop']:x=edge(x[:round(1.25*SR)],.04,.09)
    reel.extend([x,np.zeros(round(.22*SR))])
x=np.concatenate(reel)
with wave.open(str(QA/'audio-palette.wav'),'wb') as w:
    w.setnchannels(1);w.setsampwidth(2);w.setframerate(SR);w.writeframes(np.round(x*32767).astype('<i2').tobytes())
(QA/'asset-analysis.json').write_text(json.dumps(dict(source='Original deterministic procedural Foley; no third-party samples',sample_rate=SR,clips=stats,audition_order=order),indent=2))
print(json.dumps(dict(clips=len(stats),seconds=sum(v['seconds'] for v in stats.values()),max_true_peak_dbfs=max(v['true_peak_dbfs'] for v in stats.values())),indent=2))
