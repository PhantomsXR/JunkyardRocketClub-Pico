using System;
using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEngine.Scripting;
using UnityEngine.XR.ARSubsystems;

namespace UnityEngine.XR.OpenXR.Features
{
    [Preserve]
    public sealed class RokidImageTrackingSubsystem : XRImageTrackingSubsystem
    {
        class RokidImageTrackingProvider : Provider
        {
            public override void Start()
            {
                Debug.Log("RK-ARFoundation-Marker: ImageTrackingProvider Start");
            }

            public override void Stop()
            {
                Debug.Log("RK-ARFoundation-Marker: ImageTrackingProvider Stop");
            }

            public override RuntimeReferenceImageLibrary imageLibrary
            {
                set
                {
                    Debug.Log("RK-ARFoundation-Marker: ImageTrackingProvider set imageLibrary value = " + value);
                    if (value == null)
                    {
                        // No library while ARTrackedImageManager is disabled.
                        return;
                    }

                    if (value is RokidImageDatabase database)
                    {
                        // ImageTracking_SetDatabase((IntPtr)database);
                    }
                    else
                    {
                        throw new ArgumentException($"The {value.GetType().Name} is not a valid Rokid image library.");
                    }
                }
            }

            public unsafe override RuntimeReferenceImageLibrary CreateRuntimeLibrary(
                XRReferenceImageLibrary serializedLibrary)
            {
                if (serializedLibrary != null)
                {
                    Debug.Log("RK-ARFoundation-Marker: CreateRuntimeLibrary serializedLibrary.count=" +
                              serializedLibrary.count + ", serializedLibrary.guid=" + serializedLibrary.guid +
                              ", XRTrackedImage=" + sizeof(XRTrackedImage));
                }
                else
                {
                    Debug.Log("RK-ARFoundation-Marker: CreateRuntimeLibrary serializedLibrary is Null");
                }

                return new RokidImageDatabase(serializedLibrary);
            }

            public unsafe override TrackableChanges<XRTrackedImage> GetChanges(
                XRTrackedImage defaultTrackedImage,
                Allocator allocator)
            {
                void* addedPtr, updatedPtr, removedPtr;
                int addedLength, updatedLength, removedLength, stride;

                var context = ImageTracking_AcquireChanges(
                    out addedPtr, out addedLength,
                    out updatedPtr, out updatedLength,
                    out removedPtr, out removedLength,
                    out stride);

                try
                {
                    return CopyImageChanges((IntPtr)addedPtr,addedLength,(IntPtr)updatedPtr,updatedLength,
                        (IntPtr)removedPtr,removedLength,stride,allocator);
                }
                finally
                {
                    ImageTracking_ReleaseChanges(context);
                }
            }

            public override void Destroy()
            {
                Debug.Log("RK-ARFoundation-Marker: ImageTrackingProvider Destroy");
                ImageTracking_Destroy();
            }

            public override int requestedMaxNumberOfMovingImages
            {
                get => m_RequestedMaxNumberOfMovingImages;
                set => m_RequestedMaxNumberOfMovingImages = value;
            }

            int m_RequestedMaxNumberOfMovingImages;

            public override int currentMaxNumberOfMovingImages => Mathf.Max(m_RequestedMaxNumberOfMovingImages, ImageTracking_GetNumberOfTrackedImages());

            [DllImport("rokid_openxr_api")]
            static extern unsafe void* ImageTracking_AcquireChanges(
                out void* addedPtr, out int addedLength,
                out void* updatedPtr, out int updatedLength,
                out void* removedPtr, out int removedLength,
                out int stride);

            [DllImport("rokid_openxr_api")]
            static extern unsafe void ImageTracking_ReleaseChanges(void* changes);

            [DllImport("rokid_openxr_api")]
            static extern int ImageTracking_GetNumberOfTrackedImages();

            [DllImport("rokid_openxr_api")]
            static extern void ImageTracking_Destroy();
        }

        // ABI of the bundled openxr_loader.aar: native image arrays contain
        // 80-byte records, including removed images. The native entry point
        // incorrectly reports its 192-byte ImageChanges context as the stride.
        // Decode records explicitly; do not read outside those native arrays.
        // The vendor image frame is XY (+X right, +Y image top, +Z inward).
        // AR Foundation uses XZ (+X right, +Z image top, +Y outward). Convert
        // that LOCAL image basis before reference calibration/world registration;
        // never rotate the application scene or change the reported position.
        [StructLayout(LayoutKind.Sequential)]
        internal struct NativeImageRecord
        {
            public TrackableId id;public Guid source;public Pose pose;
            public Vector2 size;public TrackingState tracking;public IntPtr native;
            static readonly Quaternion ImagePlaneAxes=Quaternion.LookRotation(Vector3.up,Vector3.back);
            public XRTrackedImage Image=>new XRTrackedImage(id,source,
                new Pose(pose.position,pose.rotation*ImagePlaneAxes),size,tracking,native);
        }
        internal static TrackableChanges<XRTrackedImage> CopyImageChanges(IntPtr added,int addedCount,
            IntPtr updated,int updatedCount,IntPtr removed,int removedCount,int reportedStride,Allocator allocator)
        {
            const int bytes=80;
            if(Marshal.SizeOf<NativeImageRecord>()!=bytes||reportedStride!=192)
                throw new NotSupportedException("Rokid image ABI changed; review the bundled native image adapter.");
            void Validate(IntPtr pointer,int count)
            {if(count<0||count>256||count>0&&pointer==IntPtr.Zero)throw new InvalidOperationException("Invalid Rokid image changes.");}
            Validate(added,addedCount);Validate(updated,updatedCount);Validate(removed,removedCount);
            var changes=new TrackableChanges<XRTrackedImage>(addedCount,updatedCount,removedCount,allocator);
            try
            {
                var addedImages=changes.added;var updatedImages=changes.updated;var removedImages=changes.removed;
                for(int i=0;i<addedCount;i++)addedImages[i]=Marshal.PtrToStructure<NativeImageRecord>(IntPtr.Add(added,i*bytes)).Image;
                for(int i=0;i<updatedCount;i++)updatedImages[i]=Marshal.PtrToStructure<NativeImageRecord>(IntPtr.Add(updated,i*bytes)).Image;
                for(int i=0;i<removedCount;i++)removedImages[i]=Marshal.PtrToStructure<NativeImageRecord>(IntPtr.Add(removed,i*bytes)).id;
                return changes;
            }
            catch{changes.Dispose();throw;}
        }

        static internal string id { get; private set; }
        static RokidImageTrackingSubsystem() => id = "Rokid-OpenXR-ImageTracking-Subsystem";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void RegisterDescriptor()
        {
#if UNITY_6000_0_OR_NEWER
            XRImageTrackingSubsystemDescriptor.Register(new XRImageTrackingSubsystemDescriptor.Cinfo
#else
            XRImageTrackingSubsystemDescriptor.Create(new XRImageTrackingSubsystemDescriptor.Cinfo
#endif
            {
                id = id,
                providerType = typeof(RokidImageTrackingSubsystem.RokidImageTrackingProvider),
                subsystemTypeOverride = typeof(RokidImageTrackingSubsystem),
                supportsMovingImages = true,
                supportsMutableLibrary = true,
                supportsImageValidation = false,
            });
            Debug.Log("RK-ARFoundation: Register XRImageTrackingSubsystemDescriptor.Create done");
        }
    }
}
