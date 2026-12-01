using System.Linq;
using UnityEditor;
using UnityEngine;
namespace TurnOfBlood.EditorTools
{
    public static class MateoDump
    {
        public static void Dump()
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/TurnOfBlood/Characters/Mateo/Models/Mateo_V015.fbx");
            var names = go.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToArray();
            System.IO.File.WriteAllLines(System.IO.Path.Combine(Application.dataPath, "..", "Logs", "Mateo_nodes.txt"), names);
        }
    }
}
