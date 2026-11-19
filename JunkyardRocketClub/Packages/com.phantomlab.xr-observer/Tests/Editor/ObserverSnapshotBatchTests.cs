using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
namespace XRObserver.Tests
{
    public class ObserverSnapshotBatchTests
    {
        [Serializable]sealed class Envelope{public ObserverSnapshot snapshot;}
        static ObserverSnapshot Frame(int count=1)
        {
            var texture=new Texture2D(2,2);string png;
            try{png=Convert.ToBase64String(texture.EncodeToPNG());}finally{UnityEngine.Object.DestroyImmediate(texture);}
            return new ObserverSnapshot{sourceId="source",streamId="stream",referenceId="reference",entities=Enumerable.Range(0,count).Select(i=>new ObserverEntityState{id="image-"+i,visualKey="image",image=new ObserverImageFrame{width=2,height=2,png=png,hash=ObserverProtocol.Hash(png)}}).ToArray()};
        }
        [Test]public void PreparedButUnsentBatchDoesNotConsumeImages()
        {
            var cache=new Dictionary<string,string>();var frame=Frame();
            var discarded=new ObserverSnapshotBatch("session",new[]{frame},cache,null);
            Assert.AreEqual(0,cache.Count);var retry=new ObserverSnapshotBatch("session",new[]{frame},cache,null);
            Assert.AreEqual(discarded.Messages[1],retry.Messages[1]);retry.Commit(cache);Assert.AreEqual(1,cache.Count);
            Assert.AreEqual(0,new ObserverSnapshotBatch("session",new[]{frame},cache,retry.Manifest).ImageCharacters);
        }
        [Test]public void OversizedLaterSourceRollsBackAllStagedImages()
        {
            var cache=new Dictionary<string,string>();var frame=Frame();var oversized=Frame(140);oversized.sourceId="large";
            foreach(var entity in oversized.entities)entity.payload=new string('x',ObserverProtocol.MaxPayload);
            Assert.True(oversized.Valid());
            Assert.Throws<InvalidOperationException>(()=>new ObserverSnapshotBatch("session",new[]{frame,oversized},cache,null));
            Assert.AreEqual(0,cache.Count);Assert.Greater(new ObserverSnapshotBatch("session",new[]{frame},cache,null).ImageCharacters,0);
        }
        [Test]public void ImageBudgetDefersPixelsAndEventuallySendsEverySurface()
        {
            var cache=new Dictionary<string,string>();var frame=Frame(3);int length=frame.entities[0].image.png.Length;string manifest=null;
            for(int i=0;i<3;i++)
            {
                var batch=new ObserverSnapshotBatch("session",new[]{frame},cache,manifest,length);
                Assert.AreEqual(length,batch.ImageCharacters);batch.Commit(cache);manifest=batch.Manifest;Assert.AreEqual(i+1,cache.Count);
            }
            Assert.AreEqual(0,new ObserverSnapshotBatch("session",new[]{frame},cache,manifest,length).ImageCharacters);
        }
        [Test]public void HashOnlyUpstreamNeverAcknowledgesMissingPixels()
        {
            var cache=new Dictionary<string,string>();var frame=Frame();string png=frame.entities[0].image.png;frame.entities[0].image.png=null;
            var batch=new ObserverSnapshotBatch("session",new[]{frame},cache,null);batch.Commit(cache);Assert.AreEqual(0,cache.Count);
            frame.entities[0].image.png=png;Assert.Greater(new ObserverSnapshotBatch("session",new[]{frame},cache,batch.Manifest).ImageCharacters,0);
        }
        [Test]public void StreamReplacementRequiresFreshPixelsWithoutClearingLiveCacheEarly()
        {
            var cache=new Dictionary<string,string>();var frame=Frame();var sent=new ObserverSnapshotBatch("session",new[]{frame},cache,null);sent.Commit(cache);
            frame.streamId="new";var replacement=new ObserverSnapshotBatch("session",new[]{frame},cache,sent.Manifest);
            Assert.AreEqual(1,cache.Count);Assert.Greater(replacement.ImageCharacters,0);
        }
        [Test]public void ChangingFirstImagesCannotStarveOtherSourcesOrSurfaces()
        {
            var frames=new[]{Frame(2),Frame(2),Frame(2)};for(int i=0;i<frames.Length;i++)frames[i].sourceId="source"+i;
            var seen=new bool[3];var cache=new Dictionary<string,string>();string manifest=null;int budget=frames[0].entities[0].image.png.Length;
            for(int round=0;round<9;round++)
            {
                foreach(var frame in frames)frame.entities[0].variant="changing-"+round;
                var batch=new ObserverSnapshotBatch("session",frames,cache,manifest,budget,round);
                foreach(var message in batch.Messages.Skip(1))
                {var frame=JsonUtility.FromJson<Envelope>(message).snapshot;if(!string.IsNullOrEmpty(frame.entities[1].image.png))seen[int.Parse(frame.sourceId.Substring(6))]=true;}
                batch.Commit(cache);manifest=batch.Manifest;
            }
            Assert.True(seen.All(value=>value),"Every static surface must receive pixels despite changing first surfaces");
        }
    }
}
