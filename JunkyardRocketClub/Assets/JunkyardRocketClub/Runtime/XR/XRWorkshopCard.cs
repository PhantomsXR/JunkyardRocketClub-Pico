using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;
using JunkyardRocketClub.Multiplayer;
using XRObserver;
using XRObserver.ARFoundation;

namespace JunkyardRocketClub
{
    [CreateAssetMenu(menuName="Junkyard Rocket Club/XR/Workshop Card")]
    public sealed class XRWorkshopCard:ScriptableObject
    {
        public const string ReferenceId="jrc-tabletop-card-v1";
        public const string PreferredImageName="WorkshopCard2";
        public const string Resource="XRShared/WorkshopCard";
        public XRReferenceImageLibrary images;public GameObject landscape;
        public float width=.24f,height=.18f,qrSize=.12f;
        public Vector3 qrCentreInCard=new Vector3(.04f,0,0);
        public Quaternion questQrAxes=Quaternion.AngleAxis(180,Vector3.forward)*Quaternion.AngleAxis(90,Vector3.right);
        // Fractions of the full source image, measured from its top-left corner.
        // Unity tracked-image local +X is right and +Z is toward the image top.
        public Vector2 preferredQrCenter=new Vector2(1308.2507f/1578f,515.5218f/996f);
        public float preferredQrYaw=.1663f;
        public string CalibrationSignature()
        {
            var text=new StringBuilder(ReferenceId+"/rokid-image-plane-xz-1");
            void Values(params float[] values){foreach(float value in values)text.Append('/').Append(value.ToString("R",CultureInfo.InvariantCulture));}
            Values(width,height,qrSize,qrCentreInCard.x,qrCentreInCard.y,qrCentreInCard.z,questQrAxes.x,questQrAxes.y,questQrAxes.z,questQrAxes.w,preferredQrCenter.x,preferredQrCenter.y,preferredQrYaw);
            if(images)foreach(var image in images.OrderBy(i=>i.name,System.StringComparer.Ordinal)){text.Append('/').Append(image.name).Append('/').Append(image.textureGuid.ToString("N")).Append('/').Append(image.specifySize);Values(image.size.x,image.size.y);}
            return XRObserver.ObserverProtocol.Hash(text.ToString());
        }
        public static string CurrentCalibrationSignature(){var card=Resources.Load<XRWorkshopCard>(Resource);return card?card.CalibrationSignature():"missing-card";}
        public static ObserverReferenceIdentity CurrentObserverReference()
        {
            var card = Resources.Load<XRWorkshopCard>(Resource);
            return card ? new ObserverReferenceIdentity(ReferenceId, card.CalibrationSignature()) : default;
        }

        public Pose FromQuestQr(Pose marker)
        {
            var markerToReference = new Pose(-(questQrAxes * qrCentreInCard), questQrAxes);
            return ObserverReferenceMaintenance.Compose(marker, markerToReference);
        }
        public ObserverImageReference[] ImageReferences()
        {
            var legacy=new ObserverImageReference{imageName=ReferenceId,referenceInImage=Pose.identity};
            if(images!=null)foreach(var image in images)if(image.name==ReferenceId&&image.specifySize)
                legacy.referenceInImage=new Pose(new Vector3(image.size.x/6,0,0)-qrCentreInCard,Quaternion.identity);
            if(images!=null)foreach(var image in images)if(image.name==PreferredImageName&&image.specifySize)
            {
                var axes=Quaternion.Euler(0,preferredQrYaw,0);
                var qr = ObserverMarkerCalibration.ImagePoint(preferredQrCenter, image.size);
                // Preserve the original reference ID/origin: QR centre minus
                // the legacy 40 mm offset, identically on Quest and AR Foundation.
                var preferred=new ObserverImageReference{imageName=PreferredImageName,referenceInImage=new Pose(qr-axes*qrCentreInCard,axes)};
                return new[]{preferred,legacy};
            }
            return new[]{legacy};
        }
    }
}
