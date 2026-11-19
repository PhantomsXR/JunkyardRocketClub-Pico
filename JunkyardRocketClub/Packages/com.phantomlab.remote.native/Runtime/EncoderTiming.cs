using System;
using System.Runtime.InteropServices;
namespace PhantomLab.Remote.Native
{
    // Same-frame intervals use the native monotonic clock. GPU prepare includes
    // render dispatch, GPU completion and callback scheduling; codec includes VT
    // callback delivery. GPU command time describes the whole command buffer.
    [Serializable,StructLayout(LayoutKind.Sequential)]
    public struct EncoderTiming
    {
        public double gpuPrepareMs,codecMs,outputWaitMs,renderQueueMs,gpuWaitMs,gpuCommandMs;
        public double TotalMs=>gpuPrepareMs+codecMs+outputWaitMs;
        public bool Valid=>Finite(gpuPrepareMs)&&Finite(codecMs)&&Finite(outputWaitMs)&&Finite(renderQueueMs)&&Finite(gpuWaitMs)&&Finite(gpuCommandMs);
        static bool Finite(double v)=>!double.IsNaN(v)&&!double.IsInfinity(v)&&v>=0;
        public override string ToString()=>"GPU准备 "+gpuPrepareMs.ToString("F2")+" ms / 编码 "+codecMs.ToString("F2")+" ms / 取帧等待 "+outputWaitMs.ToString("F2")+" ms";
    }
    [Serializable]
    public struct EncoderTimingSummary
    {
        public int samples;
        public EncoderTiming mean,p95; // Percentiles are per interval, not additive.
        public double totalMeanMs,totalP95Ms;
    }
    internal sealed class EncoderTimingWindow
    {
        readonly EncoderTiming[] values=new EncoderTiming[300];int count,cursor;
        public void Clear(){count=cursor=0;}
        public void Add(EncoderTiming value){values[cursor]=value;cursor=(cursor+1)%values.Length;count=Math.Min(count+1,values.Length);}
        public EncoderTimingSummary Snapshot()
        {
            var result=new EncoderTimingSummary{samples=count};if(count==0)return result;
            var sorted=new double[count];
            double Field(Func<EncoderTiming,double> read,bool percentile){double sum=0;for(int i=0;i<count;i++){sorted[i]=read(values[i]);sum+=sorted[i];}if(!percentile)return sum/count;Array.Sort(sorted);return sorted[(count-1)*95/100];}
            EncoderTiming Sample(bool percentile)=>new EncoderTiming{gpuPrepareMs=Field(v=>v.gpuPrepareMs,percentile),codecMs=Field(v=>v.codecMs,percentile),outputWaitMs=Field(v=>v.outputWaitMs,percentile),renderQueueMs=Field(v=>v.renderQueueMs,percentile),gpuWaitMs=Field(v=>v.gpuWaitMs,percentile),gpuCommandMs=Field(v=>v.gpuCommandMs,percentile)};
            result.mean=Sample(false);result.p95=Sample(true);result.totalMeanMs=Field(v=>v.TotalMs,false);result.totalP95Ms=Field(v=>v.TotalMs,true);return result;
        }
    }
}
