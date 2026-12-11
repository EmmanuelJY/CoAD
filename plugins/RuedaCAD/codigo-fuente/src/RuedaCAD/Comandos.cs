using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Threading;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace RuedaCAD
{
    public sealed class Comandos
    {
        private static Editor Ed => AcCore.DocumentManager.MdiActiveDocument.Editor;

        /// <summary>Abre la rueda según el contexto (igual que la tecla). Útil para un botón, un alias o el CUI.</summary>
        [CommandMethod("WHEEL", CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw | CommandFlags.NoHistory)]
        public void Rueda()
        {
            Plugin.Abrir(null, null, false);
        }

        /// <summary>Pregunta el nombre de una rueda y la abre.</summary>
        [CommandMethod("WHEELOPEN", CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void RuedaAbrir()
        {
            var nombres = Plugin.Cfg.Ruedas.Select(r => r.Nombre).ToList();
            var pso = new PromptStringOptions("\nNombre de la rueda [" + string.Join("/", nombres) + "]: ") { AllowSpaces = true };
            var res = Ed.GetString(pso);
            if (res.Status != PromptStatus.OK || string.IsNullOrWhiteSpace(res.StringResult)) return;
            Plugin.Abrir(res.StringResult.Trim(), null, false);
        }

        /// <summary>(wheel "Edicion") abre una rueda concreta desde LISP, macros o botones.</summary>
        [LispFunction("WHEEL")]
        public object RuedaLisp(ResultBuffer args)
        {
            string nombre = null;
            if (args != null)
                foreach (TypedValue tv in args)
                    if (tv.TypeCode == (int)LispDataType.Text) { nombre = (string)tv.Value; break; }
            Plugin.Ui.BeginInvoke(DispatcherPriority.Input, new Action(() => Plugin.Abrir(nombre, null, false)));
            return true;
        }

        /// <summary>Editor visual de la configuración.</summary>
        [CommandMethod("WHEELCFG")]
        public void WheelCfg()
        {
            try { Editor_.Mostrar(); }
            catch (System.Exception ex) { Ed.WriteMessage("\nRuedaCAD: no se pudo abrir el editor: " + ex.Message); }
        }

        /// <summary>Abre el archivo de configuración en el Bloc de notas. Se recarga solo al guardarlo.</summary>
        [CommandMethod("WHEELJSON")]
        public void WheelJson()
        {
            if (!File.Exists(Config.Archivo)) Plugin.Cfg.Guardar();
            try
            {
                Process.Start(new ProcessStartInfo("notepad.exe", "\"" + Config.Archivo + "\"") { UseShellExecute = true });
                Ed.WriteMessage("\nRuedaCAD: editando " + Config.Archivo +
                                "\n  Al guardar el archivo, la rueda se actualiza sola.");
            }
            catch (System.Exception ex) { Ed.WriteMessage("\nNo se pudo abrir el Bloc de notas: " + ex.Message + "\n  Archivo: " + Config.Archivo); }
        }

        [CommandMethod("WHEELFOLDER")]
        public void RuedaCarpeta()
        {
            try { Process.Start(new ProcessStartInfo("explorer.exe", "\"" + Config.Carpeta + "\"") { UseShellExecute = true }); }
            catch (System.Exception ex) { Ed.WriteMessage("\n" + ex.Message); }
        }

        [CommandMethod("WHEELRELOAD")]
        public void RuedaRecargar() => Plugin.Recargar(true);

        /// <summary>Activa o desactiva la tecla (la rueda sigue disponible con el comando WHEEL).</summary>
        [CommandMethod("WHEELKEY")]
        public void RuedaTecla()
        {
            Plugin.Cfg.Activa = !Plugin.Cfg.Activa;
            Ed.WriteMessage("\nRuedaCAD: tecla " + Plugin.Cfg.Tecla + (Plugin.Cfg.Activa ? " ACTIVADA." : " DESACTIVADA (hasta reiniciar o WHEELKEY).") );
        }

        /// <summary>Agrega un sector a una rueda desde la línea de comandos.</summary>
        [CommandMethod("WHEELADD")]
        public void RuedaAgregar()
        {
            var cfg = Plugin.Cfg;
            var nombres = cfg.Ruedas.Select(r => r.Nombre).ToList();
            var r1 = Ed.GetString(new PromptStringOptions("\nRueda [" + string.Join("/", nombres) + "] <" + cfg.RuedaPrincipal + ">: ") { AllowSpaces = true });
            if (r1.Status != PromptStatus.OK) return;
            string nombre = string.IsNullOrWhiteSpace(r1.StringResult) ? cfg.RuedaPrincipal : r1.StringResult.Trim();
            var rueda = cfg.Buscar(nombre);
            if (rueda == null)
            {
                var k = Ed.GetKeywords(new PromptKeywordOptions("\nLa rueda \"" + nombre + "\" no existe. ¿Crearla? [Si/No] <Si>: ", "Si No") { AllowNone = true });
                if (k.Status == PromptStatus.Cancel || k.StringResult == "No") return;
                rueda = new Rueda { Nombre = nombre };
                cfg.Ruedas.Add(rueda);
            }
            var r2 = Ed.GetString(new PromptStringOptions("\nEtiqueta: ") { AllowSpaces = true });
            if (r2.Status != PromptStatus.OK || string.IsNullOrWhiteSpace(r2.StringResult)) return;
            var r3 = Ed.GetString(new PromptStringOptions("\nComando (_LINE, _ZOOM;_E;, (c:RUTINA), o >Rueda para una subrueda): ") { AllowSpaces = true });
            if (r3.Status != PromptStatus.OK || string.IsNullOrWhiteSpace(r3.StringResult)) return;
            var r4 = Ed.GetInteger(new PromptIntegerOptions("\nAnillo (1 interior, 2 exterior) <1>: ") { AllowNone = true, LowerLimit = 1, UpperLimit = 2, DefaultValue = 1, UseDefaultValue = true });
            if (r4.Status == PromptStatus.Cancel) return;

            string cmd = r3.StringResult.Trim();
            var s = new Sector { Etiqueta = r2.StringResult.Trim(), Anillo = r4.Status == PromptStatus.OK ? r4.Value : 1 };
            if (cmd.StartsWith(">")) { s.Rueda = cmd.Substring(1).Trim(); s.Icono = "mas"; }
            else { s.Comando = cmd; s.Icono = Adivinar.Icono(cmd); }
            rueda.Sectores.Add(s);
            cfg.Guardar();
            Ed.WriteMessage("\nRuedaCAD: \"" + s.Etiqueta + "\" agregado a la rueda \"" + rueda.Nombre + "\" (" + rueda.Sectores.Count + " sectores).");
        }

        /// <summary>Convierte la configuración de la versión LISP (RuedaComandos.cfg).</summary>
        [CommandMethod("WHEELIMPORT")]
        public void RuedaImportar()
        {
            string def = "";
            try { def = Path.Combine(Convert.ToString(AcCore.GetSystemVariable("ROAMABLEROOTPREFIX")), "Support", "RuedaComandos.cfg"); } catch { }
            string ruta = def;
            if (!File.Exists(ruta))
            {
                var ofd = new Autodesk.AutoCAD.Windows.OpenFileDialog("Archivo RuedaComandos.cfg de la versión LISP", def, "cfg",
                    "WheelImport", Autodesk.AutoCAD.Windows.OpenFileDialog.OpenFileDialogFlags.AllowAnyExtension);
                if (ofd.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                ruta = ofd.Filename;
            }
            try
            {
                var nueva = ImportarLisp.Convertir(ruta, Plugin.Cfg, out int nr, out int ns);
                var k = Ed.GetKeywords(new PromptKeywordOptions(
                    "\nSe leyeron " + nr + " ruedas y " + ns + " sectores de " + ruta +
                    ".\nReemplazan a las ruedas actuales (se guarda una copia .bak). ¿Continuar? [Si/No] <Si>: ", "Si No") { AllowNone = true });
                if (k.Status == PromptStatus.Cancel || k.StringResult == "No") return;
                nueva.Guardar();
                Plugin.Recargar(false);
                Ed.WriteMessage("\nRuedaCAD: configuración importada. Revísela con WHEELCFG.");
            }
            catch (System.Exception ex) { Ed.WriteMessage("\nRuedaCAD: no se pudo importar: " + ex.Message); }
        }

        /// <summary>Muestra por qué la tecla abriría (o no) la rueda en este momento.</summary>
        [CommandMethod("WHEELDIAG", CommandFlags.Transparent)]
        public void RuedaDiag()
        {
            var e = Ed;
            e.WriteMessage("\n--- RuedaCAD " + Plugin.Version + " ---");
            e.WriteMessage("\n  AutoCAD:        " + Autodesk.AutoCAD.ApplicationServices.Application.Version);
            e.WriteMessage("\n  Configuración:  " + Config.Archivo);
            e.WriteMessage("\n  Ruedas:         " + string.Join(", ", Plugin.Cfg.Ruedas.Select(r => r.Nombre + " (" + r.Sectores.Count + ")")));
            e.WriteMessage("\n  Tecla:          " + Plugin.Cfg.Tecla + (Plugin.Cfg.Activa ? " (activa)" : " (DESACTIVADA)"));
            foreach (var d in Plugin.Disparadores)
                e.WriteMessage("\n    " + d.Texto + " -> " + (d.Rueda ?? "según contexto"));
            e.WriteMessage("\n  Contextos:      " + Plugin.Cfg.Contextos.Count);
            var carpetas = Plugin.CarpetasBusqueda();
            int n = Rutinas.Escanear(carpetas);
            e.WriteMessage("\n  Rutinas LISP:   " + n + " comandos (defun c:...) encontrados en " + carpetas.Count + " carpetas:");
            foreach (var c in carpetas) e.WriteMessage("\n    " + c.TrimStart('+') + (c.StartsWith("+") ? "  (con subcarpetas)" : ""));
            foreach (var s in Plugin.Cfg.Ruedas.SelectMany(r => r.Sectores))
            {
                string nom = Rutinas.NombreComando(s.Comando);
                if (nom != null && !Plugin.Definido(nom) && Rutinas.Buscar(nom, carpetas) == null && string.IsNullOrWhiteSpace(s.Lisp))
                    e.WriteMessage("\n  ! " + nom + " (sector \"" + s.Etiqueta + "\") no está cargado y no se encontró su .lsp");
            }
            e.WriteMessage("\n  Último error:   " + (Plugin.UltimoError ?? "ninguno"));
            e.WriteMessage("\n  Último rechazo: " + (Plugin.UltimoRechazo ?? "ninguno (la tecla no se ha bloqueado)"));
            e.WriteMessage("\n  Nota: este comando corre dentro de un comando, así que CMDACTIVE no es 0 aquí;" +
                           "\n  con AutoCAD en reposo la tecla abre la rueda si nada de lo de arriba lo impide.");
        }

        [CommandMethod("WHEELHELP")]
        public void RuedaAyuda()
        {
            Ed.WriteMessage(
                "\nRuedaCAD " + Plugin.Version + " - comandos:" +
                "\n  " + Plugin.Cfg.Tecla + " (en reposo)  abre la rueda. Toque corto: elegir con clic. Mantener: apuntar y SOLTAR." +
                "\n  WHEEL          abre la rueda según el contexto (selección, espacio papel...)" +
                "\n  WHEELOPEN      abre una rueda por su nombre      (wheel \"Edicion\") desde LISP" +
                "\n  WHEELCFG       editor visual: ruedas, sectores, iconos, teclas, apariencia y rutinas" +
                "\n  WHEELJSON      abre el archivo de configuración en el Bloc de notas (se recarga al guardar)" +
                "\n  WHEELADD       agrega un sector desde la línea de comandos" +
                "\n  WHEELIMPORT    importa la configuración de la versión LISP (RuedaComandos.cfg)" +
                "\n  WHEELKEY       activa o desactiva la tecla" +
                "\n  WHEELRELOAD    vuelve a leer la configuración" +
                "\n  WHEELFOLDER    abre la carpeta de la configuración (iconos .png propios)" +
                "\n  WHEELDIAG      diagnóstico" +
                "\n  En la rueda: clic o 1-9 / letra = elegir · clic derecho o Retroceso = atrás · Esc = cancelar · rueda del ratón = recorrer");
        }
    }
}
