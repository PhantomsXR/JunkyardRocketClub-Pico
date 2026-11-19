using UnityEngine;

namespace JunkyardRocketClub
{
    // Authored scene references. Gameplay supplies changing catalogue/build/flight data.
    public sealed class XRAssemblySceneLayout:MonoBehaviour
    {
        public XRTabletopDiorama diorama;
        [System.NonSerialized]public XRFreeRoomMode freeRoom;
        public Transform materialAnchor,assemblyAnchor,playSpaceAnchor;
        public GameObject projector,editPreview,authoredRoom;
        public Light keyLight,fillLight;
        public ReflectionProbe previewReflection;
        public Material backdropMaterial;
        public XRTabletopLightingProfile lighting;
        public GameObject lightingPreview;
        public Color backdropColor=new Color(.12f,.17f,.18f);
        public const float InteractionRowRadius=.295f,AssemblyFootprintRadius=.118f;
        [InspectorName("装配模型固定显示比例"),Range(.15f,1f),Tooltip("组装全过程使用此固定比例；增加宽大配件或多级结构不会缩小整枚火箭，不改变飞行物理。")]public float assemblyDisplayScale=.65f;
        [InspectorName("发射模型相对场景比例"),Range(.025f,.25f),Tooltip("相对于原始景观尺寸的模型比例；随场地整体缩放，保留不同设计的长度差异。")]public float launchDisplayScale=.12f;
        [InspectorName("飞行距离相对场景比例"),Range(.002f,.06f),Tooltip("每米物理位移在原始景观中的展示距离；同时决定可见速度与加速度，不改变物理参数和记录。")]public float flightDistanceScale=.025f;
        public float LandscapeDisplayScale=>diorama&&diorama.Root?Mathf.Abs(diorama.Root.lossyScale.x):1;
        public float FlightModelScale=>freeRoom&&freeRoom.Active?freeRoom.ModelScale:launchDisplayScale*LandscapeDisplayScale;
        public float FlightDistanceScale=>freeRoom&&freeRoom.Active?freeRoom.DistanceScale:flightDistanceScale*LandscapeDisplayScale;
        public Vector3 PlacementReferenceLocal
        {get{var point=playSpaceAnchor&&assemblyAnchor?playSpaceAnchor.InverseTransformPoint(assemblyAnchor.position):new Vector3(-.04f,0,-.05f);point.y=0;return point+Vector3.back*(InteractionRowRadius*XRDisplayPolicy.WorkspaceScale);}}
        public Pose ResolvePalmPlacement(Pose surface)=>new Pose(surface.position-surface.rotation*PlacementReferenceLocal,surface.rotation);
        public void Place(Pose pose)
        {if(playSpaceAnchor)playSpaceAnchor.SetPositionAndRotation(pose.position,pose.rotation);}
        public void ApplyBackdrop(Camera camera)
        {
            if(!camera)return;
            if(XRDisplayPolicy.OpticalSeeThrough)
            {
                XRQuestPassthrough.Apply(camera,false);
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.clear;
                return;
            }
            bool free=freeRoom&&freeRoom.Active,device=UnityEngine.XR.XRSettings.isDeviceActive;
            XRQuestPassthrough.Apply(camera,free);
            camera.clearFlags=!free&&backdropMaterial?CameraClearFlags.Skybox:CameraClearFlags.SolidColor;
            if(!free&&backdropMaterial&&RenderSettings.skybox!=backdropMaterial)RenderSettings.skybox=backdropMaterial;
            camera.backgroundColor=free&&device?Color.clear:new Color(backdropColor.r,backdropColor.g,backdropColor.b,1);

        }
        public void ApplyLighting()
        {
            if(lighting)
            {
                if(Application.isPlaying){var rig=GetComponent<XRTabletopLighting>()??gameObject.AddComponent<XRTabletopLighting>();rig.Configure(this,lighting);}
                else lighting.Apply(this);
                return;
            }
            if(backdropMaterial)RenderSettings.skybox=backdropMaterial;
            if(keyLight){keyLight.color=new Color(1,.97f,.91f);keyLight.intensity=1.2f;keyLight.transform.rotation=Quaternion.Euler(48,-32,0);keyLight.shadows=LightShadows.Soft;keyLight.shadowStrength=.65f;keyLight.shadowBias=.006f;keyLight.shadowNormalBias=.004f;RenderSettings.sun=keyLight;}
            if(backdropMaterial&&keyLight){keyLight.color=new Color(1,.92f,.80f);keyLight.intensity=1.08f;}
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.53f,.59f,.62f);RenderSettings.ambientEquatorColor=new Color(.42f,.45f,.44f);RenderSettings.ambientGroundColor=new Color(.27f,.25f,.22f);RenderSettings.reflectionIntensity=.7f;RenderSettings.fog=false;
        }
        public void BeginSession(){if(lightingPreview)lightingPreview.SetActive(false);else if(lighting&&playSpaceAnchor){var preview=playSpaceAnchor.Find("Authored lighting · baked reflections");if(preview)preview.gameObject.SetActive(false);}if(editPreview)editPreview.SetActive(false);if(previewReflection)previewReflection.gameObject.SetActive(false);}
        void OnDrawGizmosSelected()
        {
            Gizmos.color=Color.cyan;
            if(materialAnchor)Gizmos.DrawWireCube(materialAnchor.position+Vector3.up*.20f,new Vector3(.42f,.30f,.20f));
            if(assemblyAnchor)Gizmos.DrawWireCube(assemblyAnchor.position+Vector3.up*.125f,new Vector3(.29f,.25f,.29f));
        }
    }
}
