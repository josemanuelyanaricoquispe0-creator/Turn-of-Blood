using UnityEditor;
using UnityEngine;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Reconstruye la escena de juego completa desde cero, en este orden: hospital V013 con Mateo → ambientación (sangre, suciedad,
    /// muebles volcados) → puertas, armarios, NavMesh y monstruos → garita con cámaras CCTV.
    /// Línea de comandos: Unity.exe -batchmode -nographics -projectPath … -executeMethod TurnOfBlood.EditorTools.TOBBuildAll.Run -quit
    /// </summary>
    public static class TOBBuildAll
    {
        [MenuItem("Turn of Blood/Reconstruir escena de juego completa")]
        public static void Run()
        {
            TOBInteraccionImport.Run();   // animaciones de Mateo (silla, puertas, armario)
            TOBMonsterImport.Run();   // regenera los prefabs de monstruos (relay de pasos con script válido)
            TOBCreatureImport.Run();   // las 13 criaturas nuevas (screamers y perseguidores)
            TOBAmbientSetup.EnsureRuntimeBloodAssets();
            MateoHospital.PlaceInHospital();
            TOBWallSkin.Run();   // paredes, piso y techo abandonados
            TOBFacadeSkin.Run();   // fachada de concreto envejecido
            TOBReplaceBlocks.Run();   // muebles de bloques originales -> modelos reales
            TOBAmbientSetup.Run();
            TOBDecor.Run();   // carteles, cuadros, pintadas, escombros y escenas
            TOBHorror.Run();   // recepción, cuerpos colgados, pintadas, luces rojas y figura
            TOBGameplaySetup.Run();
            TOBGuardSetup.Run();
            TOBGarita.Run();   // silla, monitores, teclado y objetos de la garita
            TOBNightSetup.Run();   // postes de ronda de las noches
            TOBPowerSetup.Run();   // generador, palanca, llaves y autos
            TOBSafetySetup.Run();   // paredes invisibles en el borde del mapa
            TOBAutoRebuildPrompt.MarkDone();
            Debug.Log("[TOBBuildAll] terminado");
        }
    }
}
