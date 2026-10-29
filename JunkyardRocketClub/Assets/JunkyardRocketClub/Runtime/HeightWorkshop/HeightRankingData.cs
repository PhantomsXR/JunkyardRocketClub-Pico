using System;
using System.Threading;
using System.Threading.Tasks;
namespace JunkyardRocketClub
{
    public enum HeightRankingPeriod { Weekly, AllTime }
    public enum HeightRankingRange { Top, AroundPlayer }
    public enum HeightRankingState { Ready, Offline, Unavailable, Error }
    public enum HeightRankingReceiptState { Pending, Verified, Rejected }
    [Serializable] public sealed class HeightRankingChallenge
    {
        public string id,title,summary,materialPool,materials,rulesVersion;public int budget;public float maximumPressure;
        public string[] allowedParts;
        public string gasDescription="空气 / 氮气",liquidDescription="水";public string endsUtc;public SavedDesign referenceDesign;
    }
    [Serializable] public sealed class HeightRankingEntry
    {
        // Rank is one-based, score is the canonical server score, not a client FlightReport.
        public string playerId,playerName,workName;public int rank;public float height;public bool verified;
        public string gas="空气",structure="单瓶 · 3 片尾翼";public float fill=.3f;public int budgetUsed;public SavedDesign design;
    }
    [Serializable] public sealed class HeightRankingPage
    {
        public HeightRankingState state;public HeightRankingChallenge challenge;public HeightRankingEntry[] entries=Array.Empty<HeightRankingEntry>();
        public HeightRankingEntry self;public string updatedUtc;public float? nextHeight;public bool previewData;
    }
    [Serializable] public sealed class HeightRankingReceipt
    {
        public string flightId,challengeId;public int physicsVersion;public HeightRankingReceiptState state;public HeightRankingPeriod period;
        public int rank;public float height;public float? nextHeight;
    }
    // Implementations deliver Changed on Unity's main thread. No credentials belong in a UI adapter.
    public interface IHeightRankingSource
    {
        event Action Changed;
        Task<HeightRankingPage> ReadAsync(HeightRankingPeriod period,HeightRankingRange range,CancellationToken cancellation);
        bool TryGetReceipt(string flightId,out HeightRankingReceipt receipt);
    }
    // Shipping fallback: no invented competitors, fake verification or failed-network claims.
    public sealed class HeightRankingUnavailableSource:IHeightRankingSource
    {
        public event Action Changed {add{} remove{}}
        public Task<HeightRankingPage> ReadAsync(HeightRankingPeriod period,HeightRankingRange range,CancellationToken cancellation)
        {cancellation.ThrowIfCancellationRequested();return Task.FromResult(new HeightRankingPage{state=HeightRankingState.Unavailable});}
        public bool TryGetReceipt(string flightId,out HeightRankingReceipt receipt){receipt=null;return false;}
    }
}
