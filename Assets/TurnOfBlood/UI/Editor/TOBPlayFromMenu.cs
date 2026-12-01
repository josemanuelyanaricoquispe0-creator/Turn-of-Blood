using UnityEditor;
using UnityEditor.SceneManagement;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// En el editor, Play siempre empieza en el menú principal (como en el juego compilado),
    /// tengas abierta la escena que tengas. Se desactiva en Turn of Blood → Menú → Play empieza en el menú.
    /// </summary>
    [InitializeOnLoad]
    public static class TOBPlayFromMenu
    {
        private const string Pref = "TOB.PlayFromMenu";
        private const string Item = "Turn of Blood/Menú/Play empieza en el menú";

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(Pref, true);
            set { EditorPrefs.SetBool(Pref, value); Apply(); }
        }

        static TOBPlayFromMenu() => EditorApplication.delayCall += Apply;

        public static void Apply()
        {
            EditorSceneManager.playModeStartScene = Enabled
                ? AssetDatabase.LoadAssetAtPath<SceneAsset>(TOBMenuBuilder.MenuScenePath)
                : null;
        }

        [MenuItem(Item)]
        private static void Toggle() => Enabled = !Enabled;

        [MenuItem(Item, true)]
        private static bool ToggleValidate() { Menu.SetChecked(Item, Enabled); return true; }
    }
}
