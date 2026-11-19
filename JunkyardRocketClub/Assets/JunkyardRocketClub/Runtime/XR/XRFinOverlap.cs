using System.Collections.Generic;
using UnityEngine;

namespace JunkyardRocketClub
{
    // The catalogue fins share SeparatedFin, scaled differently by each prefab.
    // Its stepped plate and flared mounting tab form three convex solids. A
    // single hull would fill the step and block placements in empty space.
    internal sealed class XRFinOverlap
    {
        const float PlateHalfWidth=.003271409f;
        static readonly Bounds ModelBounds=new Bounds(new Vector3(.07f,-.025f,0),new Vector3(.14f,.17f,.018f));
        readonly Dictionary<RocketPartDefinition,Shape> shapes=new();
        readonly Dictionary<(RocketPartDefinition nozzle,RocketPartDefinition bottle),Shape> nozzleShapes=new();
        GameObject queryRoot;
        Mesh[] solids;

        sealed class Shape
        {
            public Bounds bounds;
            public Vector3 meshOrigin;
            public MeshCollider[] moving,stationary;
            public Mesh ownedMesh;
        }

        internal bool Intersects(RocketPartDefinition incoming,Pose preview,RocketPartDefinition installed,Pose mount)
            =>Intersects(ShapeFor(incoming),preview,ShapeFor(installed),mount);

        internal bool IntersectsNozzle(RocketPartDefinition incoming,Pose preview,RocketPartDefinition nozzle,
            RocketPartDefinition bottle,Pose mount)
            =>Intersects(ShapeFor(incoming),preview,NozzleShapeFor(nozzle,bottle),mount);

        static bool Intersects(Shape a,Pose preview,Shape b,Pose mount)
        {
            if(!TransformedBounds(a.bounds,preview).Intersects(TransformedBounds(b.bounds,mount)))return false;

            var aOrigin=preview.position+preview.rotation*a.meshOrigin;
            var bOrigin=mount.position+mount.rotation*b.meshOrigin;
            foreach(var moving in a.moving)
                foreach(var stationary in b.stationary)
                    if(Physics.ComputePenetration(moving,aOrigin,preview.rotation,stationary,bOrigin,mount.rotation,
                        out _,out float depth)&&depth>.00001f)return true;
            return false;
        }

        static Bounds TransformedBounds(Bounds bounds,Pose pose)
        {
            var x=pose.rotation*Vector3.right*bounds.extents.x;
            var y=pose.rotation*Vector3.up*bounds.extents.y;
            var z=pose.rotation*Vector3.forward*bounds.extents.z;
            var extents=new Vector3(Mathf.Abs(x.x)+Mathf.Abs(y.x)+Mathf.Abs(z.x),
                Mathf.Abs(x.y)+Mathf.Abs(y.y)+Mathf.Abs(z.y),Mathf.Abs(x.z)+Mathf.Abs(y.z)+Mathf.Abs(z.z));
            return new Bounds(pose.position+pose.rotation*bounds.center,2*extents);
        }

        Shape ShapeFor(RocketPartDefinition definition)
        {
            if(shapes.TryGetValue(definition,out var shape))return shape;
            if(solids==null)
            {
                solids=new[]{
                    Prism(new[]{new Vector2(0,-.099375f),new Vector2(.14f,-.099375f),new Vector2(.14f,-.04625f),new Vector2(.035f,.06f),new Vector2(0,.06f)},-PlateHalfWidth,PlateHalfWidth),
                    Prism(new[]{new Vector2(.105f,-.11f),new Vector2(.14f,-.11f),new Vector2(.14f,-.099375f),new Vector2(.105f,-.099375f)},-PlateHalfWidth,PlateHalfWidth),
                    Prism(new[]{new Vector2(0,-.009f),new Vector2(.035f,-PlateHalfWidth),new Vector2(.035f,PlateHalfWidth),new Vector2(0,.009f)},.014375f,.025f,true)
                };
            }

            var reference=new GameObject("Fin geometry reference"){hideFlags=HideFlags.HideAndDontSave};
            reference.SetActive(false);
            var visual=XRPartGeometry.Create(definition,reference.transform);
            var bounds=XRPartGeometry.BoundsIn(visual,reference.transform);
            Object.Destroy(reference);
            var scale=new Vector3(bounds.size.x/ModelBounds.size.x,bounds.size.y/ModelBounds.size.y,bounds.size.z/ModelBounds.size.z);
            shape=new Shape{bounds=bounds,meshOrigin=bounds.center-Vector3.Scale(ModelBounds.center,scale),
                moving=CreateColliders(scale),stationary=CreateColliders(scale)};
            shapes.Add(definition,shape);
            return shape;
        }

        Shape NozzleShapeFor(RocketPartDefinition nozzle,RocketPartDefinition bottle)
        {
            var key=(nozzle,bottle);
            if(nozzleShapes.TryGetValue(key,out var shape))return shape;

            var reference=new GameObject("Mounted nozzle geometry reference"){hideFlags=HideFlags.HideAndDontSave};
            reference.SetActive(false);
            var visual=XRPartGeometry.CreateMounted(nozzle,bottle,reference.transform);
            var filters=visual.GetComponentsInChildren<MeshFilter>(true);
            var sections=new CombineInstance[filters.Length];
            for(int i=0;i<filters.Length;i++)
            {
                sections[i].mesh=filters[i].sharedMesh;
                sections[i].transform=reference.transform.worldToLocalMatrix*filters[i].transform.localToWorldMatrix;
            }
            var mesh=new Mesh{name="Mounted nozzle overlap surface"};
            mesh.CombineMeshes(sections);
            Object.Destroy(reference);

            // Keep the tapered sides and open bore. A convex hull of the whole nozzle closes the bore.
            var proxy=new GameObject("Nozzle query shape"){layer=2};
            proxy.transform.SetParent(QueryRoot(),false);
            var collider=proxy.AddComponent<MeshCollider>();
            collider.sharedMesh=mesh;
            shape=new Shape{bounds=mesh.bounds,stationary=new[]{collider},ownedMesh=mesh};
            nozzleShapes.Add(key,shape);
            return shape;
        }

        Transform QueryRoot()
        {
            if(!queryRoot)
            {
                queryRoot=new GameObject("Fin overlap query geometry"){hideFlags=HideFlags.HideAndDontSave,layer=2};
                queryRoot.transform.position=Vector3.down*1000;
            }
            return queryRoot.transform;
        }

        MeshCollider[] CreateColliders(Vector3 scale)
        {
            var proxy=new GameObject("Fin query shape"){layer=2};
            proxy.transform.SetParent(QueryRoot(),false);
            proxy.transform.localScale=scale;
            var colliders=new MeshCollider[solids.Length];
            for(int i=0;i<solids.Length;i++)
            {
                var collider=proxy.AddComponent<MeshCollider>();
                collider.convex=true;
                collider.isTrigger=true;
                collider.sharedMesh=solids[i];
                colliders[i]=collider;
            }
            return colliders;
        }

        // Counterclockwise outline, extruded perpendicular to its plane. The
        // tab uses the same construction rotated from XY into XZ.
        static Mesh Prism(Vector2[] outline,float back,float front,bool tab=false)
        {
            int count=outline.Length;
            var vertices=new Vector3[2*count];
            Vector3 Point(Vector2 p,float depth)=>tab?new Vector3(p.x,-depth,p.y):new Vector3(p.x,p.y,depth);
            for(int i=0;i<count;i++)
            {vertices[i]=Point(outline[i],back);vertices[i+count]=Point(outline[i],front);}
            var faces=new List<int>();
            for(int i=1;i<count-1;i++)
            {faces.AddRange(new[]{0,i+1,i,count,count+i,count+i+1});}
            for(int i=0;i<count;i++)
            {int j=(i+1)%count;faces.AddRange(new[]{i,j,j+count,i,j+count,i+count});}
            var mesh=new Mesh{name="Separated fin convex section",vertices=vertices,triangles=faces.ToArray()};
            mesh.RecalculateBounds();
            return mesh;
        }

        internal void Dispose()
        {
            foreach(var shape in nozzleShapes.Values)Object.Destroy(shape.ownedMesh);
            if(queryRoot)Object.Destroy(queryRoot);
            if(solids!=null)foreach(var mesh in solids)Object.Destroy(mesh);
        }
    }
}
