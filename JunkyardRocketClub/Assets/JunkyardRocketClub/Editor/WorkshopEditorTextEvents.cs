using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    public static class WorkshopEditorTextEvents
    {
        // The installed TMP editor retains callbacks from some unloaded prefab staging objects.
        // Remove only destroyed Unity targets. Live scene text and the package itself are untouched.
        public static int PurgeDestroyedTargets()
        {
            int removed=0;
            foreach(var field in typeof(TMPro.TMPro_EventManager).GetFields(BindingFlags.Static|BindingFlags.Public))
            {
                var events=field.GetValue(null);if(events==null)continue;
                var delegates=events.GetType().GetField("delegates",BindingFlags.Instance|BindingFlags.NonPublic);
                var remove=events.GetType().GetMethod("Remove");if(delegates==null||remove==null)continue;
                if(!(delegates.GetValue(events) is IEnumerable sequence))continue;
                foreach(var callback in sequence.Cast<System.Delegate>().ToArray())
                    if(callback.Target is Object target&&!target){remove.Invoke(events,new object[]{callback});removed++;}
            }
            return removed;
        }
    }
}
