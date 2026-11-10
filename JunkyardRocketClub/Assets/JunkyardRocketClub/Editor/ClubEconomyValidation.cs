#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad]
    public static partial class ClubEconomyValidation
    {
        [Serializable]sealed class Report {public bool passed;public string error;public List<string> checks=new();}
        static readonly string Request=Path.GetFullPath("Library/ClubEconomyRequest.json");
        static readonly string Output=Path.GetFullPath("../Design/EconomyV2/validation.json");
        static ClubEconomyValidation(){EditorApplication.update+=Poll;EditorApplication.playModeStateChanged+=FlatStateChanged;}
        static void Poll()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||!File.Exists(Request))return;
            string command=File.ReadAllText(Request).Trim();File.Delete(Request);
            if(command=="rules")Run();
            else if(command=="ui")XRHologramEditor.ValidateEconomy();
            else if(command=="pc"||command=="phone")StartFlat(command=="phone");
        }
        [MenuItem("Junkyard Rocket Club/Validation/Economy V3 inventory rules (no build)")]
        public static void Run()=>MaterialEconomyValidation.Rules();
    }
}
#endif
