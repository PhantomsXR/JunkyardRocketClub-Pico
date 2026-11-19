using System;
using System.Linq;
using UnityEngine;
namespace XRObserver
{
    public sealed class ObserverParticleEvents:MonoBehaviour
    {
        [Serializable]public sealed class Binding{public string key;public ParticleSystem prefab;[Range(.1f,10)]public float lifetime=2;}
        public ObserverReplicaWorld world;public Binding[] bindings=Array.Empty<Binding>();[Range(1,32)]public int poolCapacity=12;
        sealed class Slot{public string key;public ParticleSystem system;public float until;}
        Slot[] slots;
        void OnEnable(){slots=new Slot[Mathf.Clamp(poolCapacity,1,32)];if(world)world.VisualEvent+=Play;}
        void Play(string source,ObserverVisualEvent cue)
        {
            var binding=bindings.FirstOrDefault(b=>b.key==cue.key&&b.prefab);if(binding==null)return;ObserverVisualCatalog.ValidateVisual(binding.prefab.gameObject);
            int index=Array.FindIndex(slots,s=>s==null||s.until<=Time.unscaledTime);if(index<0)return;
            var slot=slots[index];if(slot==null||!slot.system||slot.key!=cue.key){if(slot?.system)Destroy(slot.system.gameObject);slots[index]=slot=new Slot{key=cue.key,system=Instantiate(binding.prefab,world.ReferenceRoot)};}
            slot.until=Time.unscaledTime+binding.lifetime;slot.system.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);slot.system.transform.SetParent(world.SourceFrame(source),false);slot.system.transform.SetLocalPositionAndRotation(cue.position,cue.rotation);slot.system.gameObject.SetActive(true);slot.system.Play(true);
        }
        void Update(){if(slots==null)return;foreach(var slot in slots)if(slot?.system&&Time.unscaledTime>=slot.until)slot.system.gameObject.SetActive(false);}
        void OnDisable(){if(world)world.VisualEvent-=Play;if(slots!=null)foreach(var slot in slots)if(slot?.system)Destroy(slot.system.gameObject);slots=null;}
    }
}
