using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
namespace XRObserver.Tests
{
    public class ObserverSynchronizationTests
    {
        sealed class Factory:IObserverVisualFactory
        {
            public int states,visibility;public Transform root;public bool everySnapshot;
            public bool Knows(string key)=>key=="box";
            public ObserverVisualInstance Create(ObserverEntityState state,Transform parent)
            {root=new GameObject("replica").transform;root.SetParent(parent,false);return new ObserverVisualInstance{Root=root,ApplyUnchangedState=everySnapshot,ApplyState=_=>states++,VisibilityChanged=_=>visibility++};}
        }
        static ObserverSnapshot Frame(int sequence,double time,float x=0)=>new ObserverSnapshot{sourceId="source",streamId="stream",referenceId="ref",sequence=sequence,hasCaptureTime=true,captureTime=time,entities=new[]{new ObserverEntityState{id="object",visualKey="box",position=Vector3.right*x,payload="same"}}};
        [Test]public void TimestampIsOptionalValidatedAndPreservedByImageTransfer()
        {
            var frame=Frame(0,123.4);var copy=ObserverImageTransfer.Coalesce(ObserverImageTransfer.Delta(frame,new System.Collections.Generic.Dictionary<string,string>()),frame);
            Assert.True(copy.hasCaptureTime);Assert.AreEqual(frame.captureTime,copy.captureTime);
            frame.captureTime=double.NaN;Assert.False(frame.Valid());frame.captureTime=double.PositiveInfinity;Assert.False(frame.Valid());frame.captureTime=-1;Assert.False(frame.Valid());frame.hasCaptureTime=false;Assert.True(frame.Valid());
        }
        [Test]public void PoseBufferSamplesCaptureTimeAndNeverExtrapolates()
        {
            var buffer=new ObserverPoseBuffer();buffer.Add(100,Vector3.zero,Quaternion.identity,Vector3.one);buffer.Add(100.1,Vector3.right,Quaternion.identity,Vector3.one*2);buffer.Add(100.2,Vector3.right*2,Quaternion.identity,Vector3.one*3);
            Assert.True(buffer.Evaluate(100.15,out var p,out _,out var scale));Assert.AreEqual(1.5f,p.x,.0001f);Assert.AreEqual(2.5f,scale.x,.0001f);
            buffer.Evaluate(300,out p,out _,out _);Assert.AreEqual(2,p.x);
            for(int i=0;i<100;i++)buffer.Add(400+i,Vector3.right*i,Quaternion.identity,Vector3.one);Assert.LessOrEqual(buffer.Count,16);
            buffer.Add(1,Vector3.left,Quaternion.identity,Vector3.one);Assert.AreEqual(1,buffer.Count);
        }
        [Test]public void ReplicaUsesSourceClockDespiteVariableArrivalDelay()
        {
            var go=new GameObject("world");var factory=new Factory();var world=go.AddComponent<ObserverReplicaWorld>();world.Setup(factory);
            try
            {
                world.Accept(Frame(0,100,0),10);world.Accept(Frame(1,100.1,1),10.18f);world.Accept(Frame(2,100.2,2),10.22f);world.Tick(10.25f);
                Assert.AreEqual(1.5f,factory.root.localPosition.x,.001f,"Arrival jitter must not restart a lerp from the last displayed position");
                world.Tick(11);Assert.AreEqual(2,factory.root.localPosition.x,.001f);
                world.Tick(12);Assert.False(factory.root.gameObject.activeSelf,"A stalled stream still expires");
            }finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test]public void UnchangedStateAndVisibilityAreAppliedOnce()
        {
            var go=new GameObject("world");var factory=new Factory();var world=go.AddComponent<ObserverReplicaWorld>();world.Setup(factory);
            try
            {
                world.Accept(Frame(0,0),0);for(int i=0;i<20;i++)world.Tick(i*.01f);
                world.Accept(Frame(1,.2),.2f);world.Tick(.2f);Assert.AreEqual(1,factory.states);Assert.AreEqual(1,factory.visibility);
                var changed=Frame(2,.3);changed.entities[0].payload="changed";changed.entities[0].visible=false;world.Accept(changed,.3f);world.Tick(.3f);Assert.AreEqual(2,factory.states);Assert.AreEqual(2,factory.visibility);
            }finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test]public void CoalescingKeepsOneShotEventsWithoutReplayingDuplicates()
        {
            var go=new GameObject("world");var world=go.AddComponent<ObserverReplicaWorld>();world.Setup(new Factory());int delivered=0;world.VisualEvent+=(_,__)=>delivered++;
            try
            {
                world.Accept(Frame(0,0),0);var first=Frame(1,.1);first.events=new[]{new ObserverVisualEvent{key="spark",sequence=1}};
                var latest=Frame(2,.2);latest.events=new[]{new ObserverVisualEvent{key="spark",sequence=2}};
                world.Accept(ObserverImageTransfer.Coalesce(latest,first),.2f);Assert.AreEqual(2,delivered);
                latest=Frame(3,.3);world.Accept(ObserverImageTransfer.Coalesce(latest,first),.3f);Assert.AreEqual(2,delivered);
                var bounded=Frame(4,.4);bounded.events=Enumerable.Range(3,32).Select(i=>new ObserverVisualEvent{key="spark",sequence=i}).ToArray();Assert.AreEqual(32,ObserverImageTransfer.Coalesce(bounded,first).events.Length);
            }finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test]public void LegacyUntimestampedSnapshotsKeepExistingInterpolation()
        {
            var go=new GameObject("world");var factory=new Factory();var world=go.AddComponent<ObserverReplicaWorld>();world.Setup(factory);
            try
            {
                var frame=Frame(0,0);frame.hasCaptureTime=false;world.Accept(frame,0);world.Tick(0);
                frame=Frame(1,0,1);frame.hasCaptureTime=false;world.Accept(frame,1);world.Tick(1.05f);Assert.AreEqual(.5f,factory.root.localPosition.x,.001f);
            }finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test]public void ExistingBindersKeepRepeatedPayloadHeartbeatsByDefault()
        {
            Assert.True(new ObserverVisualInstance().ApplyUnchangedState);
            var go=new GameObject("world");var factory=new Factory{everySnapshot=true};var world=go.AddComponent<ObserverReplicaWorld>();world.Setup(factory);
            try{world.Accept(Frame(0,0),0);world.Accept(Frame(1,.1),.1f);Assert.AreEqual(2,factory.states,"Stationary avatars and other heartbeat-driven visuals must not expire after deduplication");}
            finally{UnityEngine.Object.DestroyImmediate(go);}
        }
    }
}
