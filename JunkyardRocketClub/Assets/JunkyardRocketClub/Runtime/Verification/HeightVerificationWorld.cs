#if UNITY_EDITOR || UNITY_SERVER
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace JunkyardRocketClub.Verification
{
    // Store plain geometry rather than live native Mesh/Material objects. Physics cooking and
    // source scene teardown cannot change this snapshot between repetitions or restarts.
    public sealed class HeightVerificationWorld:ScriptableObject
    {
        [Serializable] public sealed class Shape
        {
            public string name;public int kind,layer,direction,frictionCombine,bounceCombine;
            public bool stand,convex,hasMaterial;
            public Vector3 position,scale,centre,size;public Quaternion rotation;
            public float radius,height,contactOffset,dynamicFriction,staticFriction,bounciness;
            public Vector3[] vertices=Array.Empty<Vector3>();public int[] triangles=Array.Empty<int>();
        }
        public string revision="HeightWorkshop-6000.6.5f1-p10-fixed72-v1",contentHash;
        public Vector3 gravity;public float bounceThreshold,defaultContactOffset;
        public int[] layerCollisionMasks=new int[32];
        public bool hasLake;public List<Shape> shapes=new List<Shape>();
#if UNITY_EDITOR
        public static HeightVerificationWorld Capture(WorkshopSession source)
        {
            var snapshot=CreateInstance<HeightVerificationWorld>();snapshot.gravity=Physics.gravity;snapshot.bounceThreshold=Physics.bounceThreshold;snapshot.defaultContactOffset=Physics.defaultContactOffset;
            for(int a=0;a<32;a++)for(int b=0;b<32;b++)if(Physics.GetIgnoreLayerCollision(a,b))snapshot.layerCollisionMasks[a]|=1<<b;
            var stand=source.GetComponent<WorkshopLaunchStand>();
            foreach(var root in source.gameObject.scene.GetRootGameObjects())
            foreach(var c in root.GetComponentsInChildren<Collider>())
            {
                if(!c.enabled||c.isTrigger||c.attachedRigidbody)continue;
                var s=new Shape{name=c.name,layer=c.gameObject.layer,position=c.transform.position,rotation=c.transform.rotation,scale=c.transform.lossyScale,contactOffset=c.contactOffset,stand=stand&&stand.Surfaces.Contains(c)};
                if(c.sharedMaterial){var m=c.sharedMaterial;s.hasMaterial=true;s.dynamicFriction=m.dynamicFriction;s.staticFriction=m.staticFriction;s.bounciness=m.bounciness;s.frictionCombine=(int)m.frictionCombine;s.bounceCombine=(int)m.bounceCombine;}
                if(c is BoxCollider b){s.kind=0;s.centre=b.center;s.size=b.size;}
                else if(c is SphereCollider sphere){s.kind=1;s.centre=sphere.center;s.radius=sphere.radius;}
                else if(c is CapsuleCollider cap){s.kind=2;s.centre=cap.center;s.radius=cap.radius;s.height=cap.height;s.direction=cap.direction;}
                else if(c is MeshCollider mesh){s.kind=3;s.vertices=mesh.sharedMesh.vertices;s.triangles=mesh.sharedMesh.triangles;s.convex=mesh.convex;}
                else throw new InvalidOperationException("Unsupported verification collider: "+c.GetType().Name);
                snapshot.shapes.Add(s);
            }
            snapshot.hasLake=source.gameObject.scene.GetRootGameObjects().Any(r=>r.GetComponentInChildren<WorkshopLakeSurface>());
            snapshot.contentHash=snapshot.ComputeHash();return snapshot;
        }
#endif
        public string ComputeHash()
        {
            using(var stream=new System.IO.MemoryStream())
            using(var writer=new System.IO.BinaryWriter(stream))
            {
                writer.Write(revision);writer.Write(hasLake);writer.Write(shapes.Count);writer.Write(gravity.x);writer.Write(gravity.y);writer.Write(gravity.z);writer.Write(bounceThreshold);writer.Write(defaultContactOffset);foreach(int mask in layerCollisionMasks)writer.Write(mask);
                foreach(var s in shapes)
                {
                    writer.Write(s.kind);writer.Write(s.layer);writer.Write(s.stand);writer.Write(s.convex);writer.Write(s.direction);
                    void V(Vector3 v){writer.Write(v.x);writer.Write(v.y);writer.Write(v.z);}
                    V(s.position);V(s.scale);V(s.centre);V(s.size);writer.Write(s.rotation.x);writer.Write(s.rotation.y);writer.Write(s.rotation.z);writer.Write(s.rotation.w);
                    writer.Write(s.radius);writer.Write(s.height);writer.Write(s.contactOffset);writer.Write(s.hasMaterial);
                    writer.Write(s.dynamicFriction);writer.Write(s.staticFriction);writer.Write(s.bounciness);writer.Write(s.frictionCombine);writer.Write(s.bounceCombine);
                    writer.Write(s.vertices.Length);foreach(var v in s.vertices)V(v);writer.Write(s.triangles.Length);foreach(int i in s.triangles)writer.Write(i);
                }
                writer.Flush();using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream.ToArray())).Replace("-","").ToLowerInvariant();
            }
        }
        public WorkshopLakeSurface InstantiateIn(Scene scene,WorkshopSession session)
        {
            if(contentHash!=ComputeHash())throw new InvalidOperationException("Verification world checksum changed");
            if(Physics.gravity!=gravity||Physics.bounceThreshold!=bounceThreshold||Physics.defaultContactOffset!=defaultContactOffset)throw new InvalidOperationException("Global physics settings mismatch");
            for(int a=0;a<32;a++)for(int b=0;b<32;b++)if(Physics.GetIgnoreLayerCollision(a,b)!=((layerCollisionMasks[a]&(1<<b))!=0))throw new InvalidOperationException("Collision layer settings mismatch");
            var surfaces=new List<Collider>();
            foreach(var s in shapes)
            {
                var go=new GameObject(s.name);SceneManager.MoveGameObjectToScene(go,scene);go.layer=s.layer;
                go.transform.SetPositionAndRotation(s.position,s.rotation);go.transform.localScale=s.scale;Collider c;
                var generated=go.AddComponent<HeightVerificationGeometry>();
                if(s.kind==0){var b=go.AddComponent<BoxCollider>();b.center=s.centre;b.size=s.size;c=b;}
                else if(s.kind==1){var b=go.AddComponent<SphereCollider>();b.center=s.centre;b.radius=s.radius;c=b;}
                else if(s.kind==2){var b=go.AddComponent<CapsuleCollider>();b.center=s.centre;b.radius=s.radius;b.height=s.height;b.direction=s.direction;c=b;}
                else {var mesh=new Mesh{name=s.name+" frozen collision"};if(s.vertices.Length>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;mesh.vertices=s.vertices;mesh.triangles=s.triangles;mesh.RecalculateBounds();generated.mesh=mesh;var b=go.AddComponent<MeshCollider>();b.sharedMesh=mesh;b.convex=s.convex;c=b;}
                if(s.hasMaterial){generated.material=new PhysicsMaterial{name="Frozen contact",dynamicFriction=s.dynamicFriction,staticFriction=s.staticFriction,bounciness=s.bounciness,frictionCombine=(PhysicsMaterialCombine)s.frictionCombine,bounceCombine=(PhysicsMaterialCombine)s.bounceCombine};c.sharedMaterial=generated.material;}
                c.contactOffset=s.contactOffset;if(s.stand)surfaces.Add(c);
            }
            session.gameObject.AddComponent<WorkshopLaunchStand>().SetVerificationSurfaces(surfaces.ToArray());
            if(!hasLake)return null;var water=new GameObject("Verification lake physics");SceneManager.MoveGameObjectToScene(water,scene);return water.AddComponent<WorkshopLakeSurface>();
        }
    }
}
#endif
