using NUnit.Framework;
using UnityEngine;
namespace XRObserver.Tests
{
    public class ObserverReferenceMaintenanceTests
    {
        static readonly Pose Image=new Pose(new Vector3(.3f,.7f,-.2f),Quaternion.Euler(0,37,0));
        static ObserverReferenceMaintenance Create()
        {
            var state=new ObserverReferenceMaintenance(new StableObserverReference{MinimumSeconds=.3f});
            for(int i=0;i<=6;i++)state.Tick(i*.05f,true,true,Image,false,Pose.identity);
            Assert.True(state.Reference.Ready);return state;
        }
        [Test]public void KeepsOriginalLockContractForUnmaintainedProviders()
        {var r=Create().Reference;var before=r.Pose;r.Observe(new Pose(Vector3.one,Quaternion.identity),2);Assert.AreEqual(before,r.Pose);}
        [Test]public void AnchorMapCorrectionAppliesImmediatelyWithoutImageOrDamping()
        {
            var s=Create();Assert.True(s.BindAnchor(Image));var correction=new Pose(new Vector3(.05f,0,0),Quaternion.Euler(0,3,0));var anchor=ObserverReferenceMaintenance.Compose(correction,Image);
            s.Tick(.4f,true,false,default,true,anchor);Assert.Less(Vector3.Distance(anchor.position,s.Reference.Pose.position),.00001f);Assert.Less(Quaternion.Angle(anchor.rotation,s.Reference.Pose.rotation),.05f);
        }
        [Test]public void AnchorPreservesReferenceOutsideCardView()
        {var s=Create();s.BindAnchor(Image);for(int i=1;i<100;i++)Assert.True(s.Tick(.3f+i*.1f,true,false,default,true,Image));}
        [Test]public void NoAnchorFallbackExpiresWhenImageIsLost()
        {var s=Create();Assert.False(s.Tick(1,true,false,default,false,default));Assert.False(s.Reference.Ready);}
        [Test]public void SessionLossInvalidatesEvenAnOtherwiseTrackingAnchor()
        {var s=Create();s.BindAnchor(Image);Assert.False(s.Tick(.4f,false,true,Image,true,Image));Assert.False(s.HasAnchor);Assert.False(s.Reference.Ready);Assert.False(s.Tick(.5f,true,false,default,false,default));}
        [Test]public void AcquisitionCannotAccumulateAcrossTrackingLoss()
        {
            var s=new ObserverReferenceMaintenance(new StableObserverReference{MinimumSeconds=.3f});s.Tick(0,true,true,Image,false,default);s.Tick(.1f,true,true,Image,false,default);s.Tick(.2f,false,false,default,false,default);
            for(int i=0;i<4;i++)Assert.False(s.Tick(.3f+i*.05f,true,true,Image,false,default));
            Assert.True(s.Tick(.65f,true,true,Image,false,default));
        }
        [Test]public void AnchorTrackingLossRequiresFreshImageAcquisition()
        {var s=Create();s.BindAnchor(Image);Assert.False(s.Tick(.4f,true,false,default,false,default));Assert.False(s.Tick(.5f,true,true,Image,false,default));for(int i=1;i<=7;i++)s.Tick(.5f+i*.05f,true,true,Image,false,default);Assert.True(s.Reference.Ready);}
        [Test]public void StableVisibleCardRefinesTheAnchorResidual()
        {
            var s=Create();s.BindAnchor(Image);var refined=new Pose(Image.position+Vector3.right*.01f,Image.rotation*Quaternion.Euler(0,1,0));
            for(int i=1;i<=80;i++)s.Tick(.3f+i*.025f,true,true,refined,true,Image);
            Assert.Less(Vector3.Distance(s.Reference.Pose.position,refined.position),.0005f);Assert.Less(Quaternion.Angle(s.Reference.Pose.rotation,refined.rotation),.1f);
        }
        [Test]public void FiveCentimetreMapRefinementNoLongerRemainsFrozen()
        {
            var s=Create();var refined=new Pose(Image.position+Vector3.right*.05f,Image.rotation);
            for(int i=1;i<=80;i++)s.Tick(.3f+i*.025f,true,true,refined,false,default);
            Assert.Less(Vector3.Distance(s.Reference.Pose.position,refined.position),.001f);
        }
        [Test]public void SinglePlanarFlipCannotMoveAReadyReference()
        {
            var s=Create();s.BindAnchor(Image);var flipped=new Pose(Image.position+Vector3.right,Image.rotation*Quaternion.Euler(180,0,0));
            s.Tick(.4f,true,true,flipped,true,Image);for(int i=1;i<=30;i++)s.Tick(.4f+i*.025f,true,true,Image,true,Image);
            Assert.Less(Vector3.Distance(s.Reference.Pose.position,Image.position),.0001f);Assert.Less(Quaternion.Angle(s.Reference.Pose.rotation,Image.rotation),.05f);
        }
        static ObserverReferenceMaintenance Shared()
        {
            var state=new ObserverReferenceMaintenance(new StableObserverReference{MinimumSeconds=.3f}){KeepSessionReference=true};
            for(int i=0;i<=7;i++)state.Tick(i*.05f,true,true,Image,false,default,Pose.identity);
            Assert.True(state.Reference.Ready&&state.HasSessionReference);return state;
        }
        [Test]public void SharedSpaceSurvivesAFullMinuteWithoutVisibleImageOrNativeAnchor()
        {var s=Shared();for(int i=1;i<=600;i++)Assert.True(s.Tick(.35f+i*.1f,true,false,default,false,default,Pose.identity));Assert.Less(Vector3.Distance(Image.position,s.Reference.Pose.position),.00001f);}
        [Test]public void ReappearingOrMovedCardCannotDragAnEstablishedSharedWorld()
        {
            var s=Shared();for(int i=1;i<=100;i++)s.Tick(.35f+i*.05f,true,true,new Pose(Image.position+Vector3.right*(i<50?.02f:1),Quaternion.Euler(30,170,10)),false,default,Pose.identity);
            Assert.Less(Vector3.Distance(Image.position,s.Reference.Pose.position),.00001f);Assert.Less(Quaternion.Angle(Image.rotation,s.Reference.Pose.rotation),.01f);
        }
        [Test]public void SharedSpaceFollowsTheTrackedSessionCoordinateTransform()
        {
            var s=Shared();var frame=new Pose(new Vector3(2,.15f,-1),Quaternion.Euler(3,63,7));s.Tick(.4f,true,false,default,false,default,frame);
            var expected=ObserverReferenceMaintenance.Compose(frame,Image);Assert.Less(Vector3.Distance(expected.position,s.Reference.Pose.position),.00001f);Assert.Less(Quaternion.Angle(expected.rotation,s.Reference.Pose.rotation),.03f);
        }
        [Test]public void SharedSpaceStillInvalidatesOnActualWorldTrackingLoss()
        {var s=Shared();Assert.False(s.Tick(.4f,false,false,default,false,default,Pose.identity));Assert.False(s.Tick(.5f,true,false,default,false,default,Pose.identity));for(int i=0;i<=8;i++)s.Tick(.6f+i*.05f,true,true,Image,false,default,Pose.identity);Assert.True(s.Reference.Ready);}
        [Test]public void SessionFallbackRetainsTheLastNativeAnchorCorrection()
        {
            var s=Shared();s.BindAnchor(Image);var adjusted=new Pose(Image.position+Vector3.up*.03f,Image.rotation);s.Tick(.4f,true,false,default,true,adjusted,Pose.identity);
            Assert.True(s.Tick(.5f,true,false,default,false,default,Pose.identity));Assert.False(s.HasAnchor);Assert.Less(Vector3.Distance(adjusted.position,s.Reference.Pose.position),.00001f);
        }
        [Test]public void SharedModeCannotClaimAlignmentWithoutATrackingFrame()
        {var s=Shared();Assert.False(s.Tick(.4f,true,true,Image,false,default));Assert.False(s.HasSessionReference);}
        [Test]public void SessionFallbackRetainsABeforeRenderAnchorCorrection()
        {
            var s=Shared();s.BindAnchor(Image);var refined=new Pose(Image.position+Vector3.right*.03f,Image.rotation);s.FollowAnchor(refined,Pose.identity);
            s.Tick(.4f,true,false,default,false,default,Pose.identity);Assert.Less(Vector3.Distance(refined.position,s.Reference.Pose.position),.00001f);
        }
        [Test]public void RigOriginChangeFollowsAnchorWithCalibratedOffset()
        {
            var s=Create();var anchor=new Pose(Image.position+new Vector3(.03f,-.01f,.02f),Quaternion.Euler(10,20,30));s.BindAnchor(anchor);
            var worldDelta=new Pose(new Vector3(1,.2f,-2),Quaternion.Euler(7,63,11));var changed=ObserverReferenceMaintenance.Compose(worldDelta,anchor);s.Tick(.4f,true,false,default,true,changed);
            var expected=ObserverReferenceMaintenance.Compose(worldDelta,Image);Assert.Less(Vector3.Distance(expected.position,s.Reference.Pose.position),.00001f);Assert.Less(Quaternion.Angle(expected.rotation,s.Reference.Pose.rotation),.05f);
        }
    }
}
