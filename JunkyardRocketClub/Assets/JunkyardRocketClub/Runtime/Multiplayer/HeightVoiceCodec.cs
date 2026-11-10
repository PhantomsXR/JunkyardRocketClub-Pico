using System;
namespace JunkyardRocketClub.Multiplayer
{
    // Independently decodable IMA ADPCM frames: 16 kHz mono, 20 ms, 164 bytes.
    // Each frame carries its predictor/index; a missing frame never corrupts the next.
    public static class HeightVoiceCodec
    {
        public const int Rate=16000,Samples=320,Bytes=164;
        static readonly int[] Steps={7,8,9,10,11,12,13,14,16,17,19,21,23,25,28,31,34,37,41,45,50,55,60,66,73,80,88,97,107,118,130,143,157,173,190,209,230,253,279,307,337,371,408,449,494,544,598,658,724,796,876,963,1060,1166,1282,1411,1552,1707,1878,2066,2272,2499,2749,3024,3327,3660,4026,4428,4871,5358,5894,6484,7132,7845,8630,9493,10442,11487,12635,13899,15289,16818,18500,20350,22385,24623,27086,29794,32767};
        static readonly int[] Indices={-1,-1,-1,-1,2,4,6,8};
        static int Clamp(int n,int a,int b)=>Math.Min(b,Math.Max(a,n));
        static int Advance(int code,ref int predictor,ref int index)
        {int step=Steps[index],diff=step>>3;if((code&1)!=0)diff+=step>>2;if((code&2)!=0)diff+=step>>1;if((code&4)!=0)diff+=step;predictor=Clamp(predictor+((code&8)!=0?-diff:diff),-32768,32767);index=Clamp(index+Indices[code&7],0,88);return predictor;}
        public static byte[] Encode(float[] samples)
        {
            if(samples==null||samples.Length!=Samples)throw new ArgumentException("A voice frame must contain 320 samples");
            int Pcm(float value)=>float.IsFinite(value)?Clamp((int)(value*32767),-32768,32767):0;
            var bytes=new byte[Bytes];int predictor=Pcm(samples[0]),index=40;bytes[0]=(byte)predictor;bytes[1]=(byte)(predictor>>8);bytes[2]=(byte)index;
            for(int i=1;i<Samples;i++)
            {
                int diff=Pcm(samples[i])-predictor,code=diff<0?8:0,step=Steps[index];diff=Math.Abs(diff);if(diff>=step){code|=4;diff-=step;}if(diff>=(step>>1)){code|=2;diff-=step>>1;}if(diff>=(step>>2))code|=1;
                Advance(code,ref predictor,ref index);int n=i-1;bytes[4+n/2]|=(byte)(code<<((n&1)*4));
            }
            return bytes;
        }
        public static bool Valid(byte[] bytes)=>bytes!=null&&bytes.Length==Bytes&&bytes[2]<=88&&bytes[3]==0&&(bytes[Bytes-1]&240)==0;
        public static bool Decode(byte[] bytes,float[] samples)
        {
            if(!Valid(bytes)||samples==null||samples.Length!=Samples)return false;int predictor=(short)(bytes[0]|bytes[1]<<8),index=bytes[2];samples[0]=predictor/32768f;
            for(int i=1;i<Samples;i++){int n=i-1,code=bytes[4+n/2]>>((n&1)*4)&15;samples[i]=Advance(code,ref predictor,ref index)/32768f;}return true;
        }
        public static bool TryPayload(string encoded,out byte[] bytes)
        {bytes=null;if(encoded==null||encoded.Length!=220)return false;try{bytes=Convert.FromBase64String(encoded);return Valid(bytes);}catch(FormatException){return false;}}
    }
    // Audio-thread-safe playout with bounded latency. Arrival jitter adjusts the
    // next priming target; short sequence gaps conceal missing speech in-place.
    public sealed class HeightVoiceBuffer
    {
        const int MaxSamples=HeightVoiceCodec.Samples*8,BlendSamples=80;
        readonly object gate=new();readonly float[] samples=new float[HeightVoiceCodec.Rate/4],lastFrame=new float[HeightVoiceCodec.Samples];
        int read,count,lastSequence,lastEpoch,target=HeightVoiceCodec.Samples*3,blendLeft;bool primed,hasFrame;float last,previous,next,phase,blendFrom;
        double arrival=-1,jitter;int concealed,trimmed,underruns;
        public int Count {get{lock(gate)return count;}}
        public int TargetSamples {get{lock(gate)return target;}}
        public int ConcealedFrames {get{lock(gate)return concealed;}}
        public int TrimmedSamples {get{lock(gate)return trimmed;}}
        public int Underruns {get{lock(gate)return underruns;}}
        public double JitterMilliseconds {get{lock(gate)return jitter*1000;}}
        void ResetAudio()
        {read=count=0;primed=hasFrame=false;last=previous=next=phase=0;blendLeft=0;arrival=-1;jitter=0;target=HeightVoiceCodec.Samples*3;}
        public void Clear(){lock(gate){ResetAudio();lastSequence=lastEpoch=concealed=trimmed=underruns=0;}}
        public void Push(float[] frame,int sequence=0,int epoch=0,double arrivalSeconds=double.NaN)
        {
            if(frame==null||frame.Length!=HeightVoiceCodec.Samples)return;
            lock(gate)
            {
                if(sequence>0&&lastSequence>0&&(epoch<lastEpoch||epoch==lastEpoch&&sequence<=lastSequence))return;
                int missing=sequence>0&&lastSequence>0&&epoch==lastEpoch?sequence-lastSequence-1:0;
                if((sequence>0&&lastSequence>0&&epoch!=lastEpoch)||missing>3)ResetAudio();
                double now=double.IsNaN(arrivalSeconds)?System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency:arrivalSeconds;
                if(arrival>=0&&now-arrival>=.20){ResetAudio();missing=0;}
                if(arrival>=0&&now>=arrival&&now-arrival<.20)
                {
                    double deviation=Math.Abs(now-arrival-.02*(Math.Max(0,missing)+1));jitter+=(deviation-jitter)/16;
                    target=HeightVoiceCodec.Samples*Math.Max(3,Math.Min(6,(int)Math.Round((.06+jitter*3)/.02)));
                }
                arrival=now;
                if(missing>0&&missing<=3&&hasFrame)
                    for(int i=0;i<missing;i++){Append(lastFrame,(float)Math.Pow(.75,i+1),true);concealed++;}
                Append(frame,1,missing>0);Array.Copy(frame,lastFrame,frame.Length);hasFrame=true;
                if(sequence>0){lastSequence=sequence;lastEpoch=epoch;}
            }
        }
        void Append(float[] frame,float gain,bool blend)
        {
            int discard=Math.Max(0,count+frame.Length-MaxSamples);
            if(discard>0)
            {read=(read+discard)%samples.Length;count-=discard;trimmed+=discard;if(primed){blendLeft=BlendSamples;blendFrom=last;}}
            float tail=count>0?samples[(read+count-1)%samples.Length]:0;
            for(int i=0;i<frame.Length;i++)
            {float value=float.IsFinite(frame[i])?frame[i]*gain:0;if(blend&&i<BlendSamples)value=tail+(value-tail)*(i+1)/BlendSamples;samples[(read+count)%samples.Length]=value;count++;}
        }
        float NextSample()
        {
            if(primed&&count>0)
            {
                float value=samples[read];read=(read+1)%samples.Length;count--;
                if(blendLeft>0){value=blendFrom+(value-blendFrom)*(BlendSamples-blendLeft+1)/BlendSamples;blendLeft--;}
                return last=value;
            }
            if(primed){primed=false;underruns++;}last*=.97f;return last;
        }
        public void ReadResampled(float[] data,int channels,int outputRate)
        {
            if(channels<1||outputRate<1){Array.Clear(data,0,data.Length);return;}
            lock(gate)
            {
                if(!primed&&count>=target)primed=true;
                float correction=primed?(float)Math.Max(-.005,Math.Min(.005,(count-target)/(double)(HeightVoiceCodec.Samples*100))):0;
                float step=HeightVoiceCodec.Rate/(float)outputRate*(1+correction);
                for(int i=0;i<data.Length;i+=channels)
                {
                    while(phase>=1){phase-=1;previous=next;next=NextSample();}
                    float value=previous+(next-previous)*phase;for(int c=0;c<channels&&i+c<data.Length;c++)data[i+c]=value;phase+=step;
                }
            }
        }
        public void Read(float[] data)
        {
            lock(gate)
            {if(!primed&&count>=target)primed=true;for(int i=0;i<data.Length;i++)data[i]=NextSample();}
        }
    }
}
