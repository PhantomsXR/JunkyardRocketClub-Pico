using System;
using System.Runtime.InteropServices;
namespace PhantomLab.Remote.Native
{
    [Serializable,StructLayout(LayoutKind.Sequential)]
    public struct DecoderStatistics
    {
        public ulong accepted,submitted,decoded,discardedOutputs,queueResets,latched;
        // Same PTS as the last latched image, using the native monotonic clock.
        public double queueMs,decodeMs,renderWaitMs;
    }
}
