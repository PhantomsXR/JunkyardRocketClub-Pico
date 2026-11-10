using System;
using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed partial class WorkshopSession
    {
        // Preserve the real design, undo stack and reports while practice uses a
        // disposable profile. The returned action is invoked before persisting completion.
        public Action CaptureXRTutorialReturn()
        {
            var original=progress;string data=JsonUtility.ToJson(original.data);var design=CaptureState();var undo=history.ToArray();var redo=redoHistory.ToArray();
            var current=CurrentReport;var last=LastReport;var previous=PreviousReport;float best=bestHeight;var failure=LastFailure;int earned=LastEarned;bool record=LastWasRecord;float oldHeight=lastHeight,oldRecord=recordHeight;string oldResult=result;var oldFlight=flight;
            var step=heightWorkshop.Step;string notice=notification;float noticeUntil=notifyUntil;
            return ()=>
            {
                ClearAssembly();phase=SessionPhase.Build;heightWorkshop.Back();if(heightWorkshop.Step!=HeightStep.Assembly)heightWorkshop.Back();progress=original;original.data=JsonUtility.FromJson<ClubSave>(data);
                ApplyHistory(design,null,"");
                if(step==HeightStep.Power)heightWorkshop.Advance();heightWorkshop.RestorePreparation(design.preparedPressure);
                original.data=JsonUtility.FromJson<ClubSave>(data);history.Clear();history.AddRange(undo);redoHistory.Clear();redoHistory.AddRange(redo);
                CurrentReport=current;LastReport=last;PreviousReport=previous;bestHeight=best;LastFailure=failure;LastEarned=earned;LastWasRecord=record;lastHeight=oldHeight;recordHeight=oldRecord;result=oldResult;countdown=0;pressure=0;flight=oldFlight;
                notification=notice;notifyUntil=noticeUntil;RefreshRepeatSummary(FlightReportArchive.Read(original.SavePath).flights);foreach(var part in parts)if(part)HeightMaterialDamageVisual.Reset(part.Visual);
                original.Save();RefreshUI();
            };
        }
    }
}
