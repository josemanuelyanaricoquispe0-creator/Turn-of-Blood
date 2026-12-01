using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace TurnOfBlood.EditorTools
{
    /// <summary>Configura el FBX de animaciones de interacción (nombres de clip, bucles) y comprueba que los huesos coincidan con Mateo.</summary>
    public static class TOBInteraccionImport
    {
        private const string Fbx = "Assets/TurnOfBlood/Characters/Mateo/Resources/Interacciones/Mateo_Interacciones_V017.fbx";
        private const string Mateo = "Assets/TurnOfBlood/Characters/Mateo/Models/Mateo_V015.fbx";

        [MenuItem("Turn of Blood/Mateo/Importar animaciones de interacción")]
        public static void Run()
        {
            AssetDatabase.Refresh();
            var imp = AssetImporter.GetAtPath(Fbx) as ModelImporter;
            if (!imp) { Debug.LogWarning("[Interacciones] falta " + Fbx); return; }
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            imp.importAnimation = true; imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
            var clips = imp.defaultClipAnimations;
            foreach (var c in clips)
            {
                var n = c.takeName.Split('|').Last();
                c.name = n; c.loopTime = n.EndsWith("_Loop");
            }
            imp.clipAnimations = clips;
            imp.SaveAndReimport();

            var log = new StringBuilder("[Interacciones] clips: ");
            var loaded = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>().Where(a => !a.name.StartsWith("__")).ToList();
            log.Append(string.Join(", ", loaded.Select(a => $"{a.name} {a.length:F2}s")));
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Mateo);
            if (model && loaded.Count > 0)
            {
                var binds = AnimationUtility.GetCurveBindings(loaded[0]).Select(b => b.path).Distinct().ToList();
                int ok = binds.Count(p => p.Length == 0 || model.transform.Find(p));
                log.Append($" | huesos que coinciden con Mateo: {ok}/{binds.Count}");
                if (ok < binds.Count) log.Append(" | ej. sin pareja: " + string.Join(" ; ", binds.Where(p => p.Length > 0 && !model.transform.Find(p)).Take(4)));
                log.Append(" | raíz de Mateo: " + string.Join(",", model.transform.Cast<Transform>().Select(t => t.name).Take(6)));
            }
            Debug.Log(log.ToString());
        }
    }
}
