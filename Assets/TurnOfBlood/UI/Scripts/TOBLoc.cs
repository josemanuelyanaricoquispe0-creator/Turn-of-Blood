using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TurnOfBlood.UI
{
    /// <summary>Textos del juego en español e inglés. TOBLoc.T("clave") devuelve el texto en el idioma activo.</summary>
    public static class TOBLoc
    {
        public static event Action Changed;
        public static readonly string[] LanguageNames = { "ESPAÑOL", "ENGLISH" };

        public static int Language
        {
            get => TOBSettings.Language;
            set { if (TOBSettings.Language == value) return; TOBSettings.Language = value; Changed?.Invoke(); }
        }

        public static void RaiseChanged() => Changed?.Invoke();

        public static string T(string key)
        {
            if (Table.TryGetValue(key, out var v)) return Language == 1 ? v.en : v.es;
            return key;
        }

        private static readonly Dictionary<string, (string es, string en)> Table = new()
        {
            // aviso inicial
            ["splash.warning"] = ("Este juego contiene violencia, sangre y escenas de terror.\nSe recomienda jugar a oscuras y con auriculares.",
                                  "This game contains violence, blood and scenes of horror.\nPlaying in the dark with headphones is recommended."),
            ["splash.skip"] = ("Pulsa cualquier tecla", "Press any key"),
            ["intro.skip"] = ("Mantén Espacio para saltar", "Hold Space to skip"),
            // menú principal
            ["menu.continue"] = ("Continuar", "Continue"),
            ["menu.new"] = ("Nueva partida", "New game"),
            ["menu.load"] = ("Cargar", "Load"),
            ["menu.options"] = ("Opciones", "Options"),
            ["menu.credits"] = ("Créditos", "Credits"),
            ["menu.quit"] = ("Salir", "Quit"),
            // diálogos
            ["dlg.quit.title"] = ("¿Salir?", "Quit?"),
            ["dlg.quit.text"] = ("¿Seguro que quieres salir?", "Are you sure you want to quit?"),
            ["dlg.new.title"] = ("¿Nueva partida?", "New game?"),
            ["dlg.new.text"] = ("Se perderá el progreso guardado.", "Your saved progress will be lost."),
            ["dlg.savequit.title"] = ("¿Salir?", "Quit?"),
            ["dlg.savequit.text"] = ("Se guardará la partida y volverás al menú.", "Your game will be saved and you will return to the menu."),
            ["dlg.yes"] = ("Sí", "Yes"),
            ["dlg.no"] = ("No", "No"),
            // cargar
            ["load.title"] = ("Cargar partida", "Load game"),
            ["load.empty"] = ("No hay partidas guardadas.", "There are no saved games."),
            ["load.slot"] = ("Hospital — Noche {1} — guardado {0}", "Hospital — Night {1} — saved {0}"),
            ["night.title"] = ("NOCHE {0}", "NIGHT {0}"),
            ["night.hours"] = ("22:00 — 06:00", "10 PM — 6 AM"),
            // pausa
            ["pause.resume"] = ("Volver al juego", "Resume game"),
            ["pause.options"] = ("Opciones", "Options"),
            ["pause.savequit"] = ("Guardar y salir", "Save and quit"),
            // opciones: pie y pestañas
            ["opt.general"] = ("General", "General"),
            ["opt.graphics"] = ("Gráficos", "Graphics"),
            ["opt.controls"] = ("Controles", "Controls"),
            ["opt.back"] = ("Atrás", "Back"),
            ["opt.reset"] = ("Restaurar opciones", "Restore defaults"),
            ["opt.apply"] = ("Aplicar", "Apply"),
            // general
            ["opt.language"] = ("Idioma", "Language"),
            ["opt.tutorials"] = ("Mostrar tutoriales", "Show tutorials"),
            ["opt.hints"] = ("Mostrar indicaciones", "Show hints"),
            ["opt.invertY"] = ("Invertir eje vertical", "Invert vertical axis"),
            ["opt.toggleCrouch"] = ("Agacharse alterna", "Toggle crouch"),
            ["opt.sensitivity"] = ("Sensibilidad", "Sensitivity"),
            ["opt.subtitles"] = ("Subtítulos", "Subtitles"),
            ["opt.volume"] = ("Volumen", "Volume"),
            ["opt.headbob"] = ("Balanceo de cámara", "Camera bob"),
            // gráficos
            ["opt.quality"] = ("Calidad", "Quality"),
            ["opt.shadows"] = ("Sombras", "Shadows"),
            ["opt.motionblur"] = ("Desactivar desenfoque", "Disable motion blur"),
            ["opt.vsync"] = ("VSync", "VSync"),
            ["opt.fullscreen"] = ("Pantalla completa", "Fullscreen"),
            ["opt.resolution"] = ("Resolución", "Resolution"),
            ["opt.gamma"] = ("Gamma", "Gamma"),
            ["opt.low"] = ("BAJA", "LOW"),
            ["opt.medium"] = ("MEDIA", "MEDIUM"),
            ["opt.high"] = ("ALTA", "HIGH"),
            ["opt.off"] = ("NO", "OFF"),
            // controles
            ["ctl.forward"] = ("Mover hacia delante", "Move forward"),
            ["ctl.back"] = ("Mover hacia atrás", "Move back"),
            ["ctl.left"] = ("Mover a la izquierda", "Move left"),
            ["ctl.right"] = ("Mover a la derecha", "Move right"),
            ["ctl.run"] = ("Correr", "Run"),
            ["ctl.crouch"] = ("Agacharse", "Crouch"),
            ["ctl.jump"] = ("Saltar", "Jump"),
            ["ctl.flashlight"] = ("Sacar / guardar linterna", "Draw / holster flashlight"),
            ["ctl.light"] = ("Encender linterna", "Toggle flashlight"),
            ["ctl.camera"] = ("Mirar por la cámara", "Raise camera"),
            ["ctl.lower"] = ("Bajar la cámara", "Lower camera"),
            ["ctl.camera2"] = ("Sacar / guardar cámara", "Draw / holster camera"),
            ["ctl.zoom"] = ("Acercar / alejar cámara", "Camera zoom"),
            ["ctl.battery"] = ("Cambiar pila", "Replace battery"),
            ["ctl.notebook"] = ("Ver la lista de tareas (mantener)", "Show task list (hold)"),
            ["ctl.view"] = ("Vista 1.ª / 3.ª persona", "1st / 3rd person view"),
            ["ctl.pause"] = ("Pausa", "Pause"),
            ["key.lmb"] = ("BOTÓN IZQUIERDO DEL RATÓN", "LEFT MOUSE BUTTON"),
            ["key.rmb"] = ("BOTÓN DERECHO DEL RATÓN", "RIGHT MOUSE BUTTON"),
            ["key.wheel"] = ("RUEDA DEL RATÓN", "MOUSE WHEEL"),
            ["key.shift"] = ("MAYÚS IZQ", "LEFT SHIFT"),
            ["key.ctrl"] = ("C / CTRL IZQ", "C / LEFT CTRL"),
            ["key.space"] = ("ESPACIO", "SPACE"),
            ["key.esc"] = ("ESC", "ESC"),
            // carga
            ["loading"] = ("Cargando", "Loading"),
            // créditos
            ["cr.game"] = ("Un juego de terror en primera persona", "A first-person horror game"),
            ["cr.direction"] = ("Dirección y diseño", "Direction and design"),
            ["cr.team"] = ("Equipo de TURN OF BLOOD", "TURN OF BLOOD team"),
            ["cr.character"] = ("Personaje de Mateo — modelado y animación", "Mateo character — modeling and animation"),
            ["cr.world"] = ("Hospital y entorno", "Hospital and environment"),
            ["cr.code"] = ("Programación y sistemas", "Programming and systems"),
            ["cr.tools"] = ("Herramientas", "Tools"),
            ["cr.font"] = ("Tipografía", "Typeface"),
            ["cr.thanks"] = ("Gracias por jugar", "Thank you for playing"),
            ["cr.myteam"] = ("Mi equipo", "My team"),
            ["cr.by"] = ("Un juego creado por", "A game by"),
            ["cr.story"] = ("Historia", "Story"),
            ["cr.sound"] = ("Sonido y ambiente", "Sound and atmosphere"),
            ["cr.warn"] = ("No vuelvas a mirar la cámara 12.", "Do not look at camera 12 again."),
            // indicaciones en juego
            ["tip.move"] = ("Usa (W A S D) para moverte y (MAYÚS) para correr.", "Use (W A S D) to move and (SHIFT) to run."),
            ["tip.light"] = ("Pulsa (1) para sacar la linterna y (F) para encenderla.", "Press (1) to draw the flashlight and (F) to turn it on."),
            ["tip.camera"] = ("Pulsa (BOTÓN DERECHO) para mirar por la cámara y (BOTÓN IZQUIERDO) para bajarla.", "Press (RIGHT MOUSE) to look through the camera and (LEFT MOUSE) to lower it."),
            ["tip.battery"] = ("La visión nocturna gasta pila. Pulsa (R) para cambiarla.", "Night vision drains the battery. Press (R) to replace it."),
            ["death.title"] = ("HAS MUERTO", "YOU DIED"),
            ["death.collapse"] = ("COLAPSO", "COLLAPSE"),
            ["death.fired"] = ("DESPEDIDO", "FIRED"),
            ["death.retry"] = ("Reintentar", "Retry"),
            ["death.menu"] = ("Menú principal", "Main menu"),
            ["tip.jump"] = ("Para saltar por encima de algo, pulsa (ESPACIO) mientras avanzas en su dirección.", "To jump over something, press (SPACE) while moving towards it."),
        };
    }

    /// <summary>Pone en un Text el texto localizado de una clave y lo actualiza al cambiar de idioma.</summary>
    [RequireComponent(typeof(Text))]
    public sealed class TOBLocText : MonoBehaviour
    {
        public string key;
        public string format;          // opcional: "{0}" se reemplaza por el texto
        public bool upper;
        private Text text;

        private void Awake() { text = GetComponent<Text>(); }
        private void OnEnable() { TOBLoc.Changed += Refresh; Refresh(); }
        private void OnDisable() { TOBLoc.Changed -= Refresh; }

        public void Refresh()
        {
            if (!text) text = GetComponent<Text>();
            if (string.IsNullOrEmpty(key)) return;
            string s = TOBLoc.T(key);
            if (!string.IsNullOrEmpty(format)) s = string.Format(format, s);
            text.text = upper ? s.ToUpperInvariant() : s;
        }
    }
}
