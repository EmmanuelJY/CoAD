// Pestaña "Metrados" en la cinta de Excel: panel de VMT, análisis, conexión con AutoCAD, medición, escritura y opciones.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using ExcelDna.Integration.CustomUI;
using VinculosMetrado;

namespace VinculosMetradoExcel
{
    [ComVisible(true)]
    public sealed class Cinta : ExcelRibbon
    {
        IRibbonUI ui;

        public override string GetCustomUI(string id) => @"
<customUI xmlns='http://schemas.microsoft.com/office/2009/07/customui' onLoad='AlCargar'>
  <ribbon>
    <tabs>
      <tab id='vmxTab' label='MLINK · Metrados'>
        <group id='vmxLibro' label='Libro'>
          <toggleButton id='panel' label='Panel MLINK' size='large' getImage='Imagen' getPressed='Presionado' onAction='Alternar' screentip='Panel MLINK' supertip='La celda activa con sus objetos en AutoCAD (Multi-DWG), la fórmula con asistencia, sus notas, las celdas por revisar y el índice de partidas.'/>
          <button id='revision' label='Revisión' size='large' getImage='Imagen' onAction='Accion' screentip='Revisión de celdas' supertip='Revisa celda por celda, por grupos (una partida o varias): estados Pendiente, Por verificar, Observada, Corregida, Aprobada y No aplica, con su color en Excel y notas por celda.'/>
          <button id='analizar' label='Analizar hoja' getImage='Imagen' onAction='Accion' screentip='Analizar hoja' supertip='Detecta las partidas y las columnas de medida de la hoja activa.'/>
          <button id='definirPartida' label='Rangos de partida' getImage='Imagen' onAction='Accion' screentip='Rangos de partida' supertip='Las partidas detectadas en la hoja: revisa y corrige sus filas y columnas de medida, o define una partida propia desde tu selección.'/>
          <button id='perfiles' label='Perfiles de planilla' getImage='Imagen' onAction='Accion' supertip='Elige o crea perfiles reutilizables de reconocimiento para distintos estilos de planilla.'/>
        </group>
        <group id='vmxCad' label='AutoCAD'>
          <button id='ir' label='Ir a objetos' size='large' getImage='Imagen' onAction='Accion' supertip='Selecciona y encuadra en AutoCAD los objetos fuente de la celda activa (avisa si están ocultos y soporta Multi-DWG).'/>
          <button id='celdasCad' label='Celdas de la selección' size='large' getImage='Imagen' onAction='Accion' supertip='Toma lo seleccionado en AutoCAD y salta a la celda que lo usa.'/>
          <button id='procesar' label='Procesar objetos' size='large' getImage='Imagen' onAction='Accion' screentip='Procesar objetos vinculados' supertip='Ventana aparte con los objetos de la celda: los lleva a una unidad común, los concatena con + u otro signo, ajusta el formato y los inserta en el editor de fórmula. Espacio activa o desactiva, Enter inserta.'/>
          <button id='conectar' label='Conectar' getImage='Imagen' onAction='Accion' supertip='Busca AutoCAD o Civil 3D con el conector MLINK y se conecta.'/>
          <button id='proponer' label='Proponer partida' getImage='Imagen' getVisible='Visible' onAction='Accion' supertip='Propone reglas por criterio para las celdas sin regla de la partida actual.'/>
          <menu id='mMedir' label='Medir y escribir' getImage='Imagen' itemSize='normal' supertip='Medir en el dibujo, escribir lo confirmado y el informe CSV.'>
            <button id='medir' label='Medir partida' getImage='Imagen' onAction='Accion' supertip='Mide en el dibujo las celdas con regla de la partida actual (Multi-DWG).'/>
            <button id='medirTodo' label='Medir hoja' getImage='Imagen' onAction='Accion' supertip='Mide todas las celdas con regla de la hoja.'/>
            <menuSeparator id='ms1'/>
            <button id='escribir' label='Escribir confirmadas' getImage='Imagen' onAction='Accion' supertip='Escribe en las celdas el valor medido de las reglas confirmadas de la partida (con respaldo del archivo).'/>
            <button id='informe' label='Informe CSV' getImage='Imagen' onAction='Accion' supertip='Guarda junto al libro un CSV con cada celda, su regla, el valor medido y el estado.'/>
          </menu>
        </group>
        <group id='vmxCelda' label='Celda'>
          <toggleButton id='guiaVisual' label='Guía fila/col' size='large' getImage='Imagen' getPressed='Presionado' onAction='Alternar' screentip='Guía visual de celda activa' supertip='Resalta la fila, la columna y los encabezados de la celda activa sin modificar el archivo.'/>
          <button id='copiarMeta' label='Copiar metadatos' getImage='Imagen' onAction='Accion' supertip='Copia las notas y vínculos MLINK de la celda activa para pegarlos en otra(s) celda(s).'/>
          <button id='pegarMeta' label='Pegar metadatos' getImage='Imagen' onAction='Accion' supertip='Pega las notas y vínculos MLINK copiados en la(s) celda(s) seleccionadas.'/>
        </group>
        <group id='vmxSecciones' label='Secciones'>
          <button id='secVer' label='Ver sección' size='large' getImage='Imagen' onAction='Accion' screentip='Ver sección en AutoCAD' supertip='Encuadra en su dibujo la sección de la fila activa. Si el DWG del corredor no está abierto, ofrece abrirlo.'/>
          <button id='secSiguiente' label='Siguiente por revisar' size='large' getImage='Imagen' onAction='Accion' supertip='Va a la siguiente fila en REVISAR o ERROR que no has decidido y la encuadra en AutoCAD. Respeta el filtro de la hoja.'/>
          <button id='secCambios' label='Cambios y avance' size='large' getImage='Imagen' onAction='Accion' supertip='Compara la hoja con lo que marcaste en los dibujos abiertos, lo pasa al Excel con respaldo y muestra el avance por corredor.'/>
        </group>
        <group id='vmxOpciones' label='Opciones'>
          <button id='config' label='Configuración' size='large' getImage='Imagen' onAction='Accion' screentip='Configuración' supertip='Todas las opciones del complemento: tema, qué pasa al elegir una celda, AutoCAD y Excel como ventana activa, revisión, análisis y guardado.'/>
          <toggleButton id='resaltar' label='Resaltar en AutoCAD' getImage='Imagen' getPressed='Presionado' onAction='Alternar' supertip='Resalta en AutoCAD los objetos de la celda elegida (el dibujo no se modifica).'/>
          <toggleButton id='irSel' label='Encuadrar al elegir' getImage='Imagen' getPressed='Presionado' onAction='Alternar' supertip='Encuadra en AutoCAD los objetos cada vez que eliges una celda.'/>
          <toggleButton id='oscuro' label='Modo nocturno' getImage='Imagen' getPressed='Presionado' onAction='Alternar' supertip='Panel y ventanas en modo nocturno.'/>
          <button id='version' label='Versión' getImage='Imagen' onAction='Accion' screentip='Versión instalada' supertip='Versión y compilación del complemento, archivo cargado y versión del conector de AutoCAD conectado (con botón Copiar).'/>
          <button id='ayuda' label='Ayuda' getImage='Imagen' onAction='Accion'/>
        </group>
      </tab>
    </tabs>
  </ribbon>
</customUI>";

        public void AlCargar(IRibbonUI r) { ui = r; Vmx.Cinta = this; }

        /// <summary>«Proponer partida» solo se ve con los criterios de regla activos (Configuración).</summary>
        public bool Visible(IRibbonControl c) => c.Id != "proponer" || Vmx.Pref.CriteriosRegla;

        public void Invalidar() { try { ui?.Invalidate(); } catch { } }

        public bool Presionado(IRibbonControl c)
        {
            switch (c.Id)
            {
                case "panel": return Vmx.PanelVisible;
                case "guiaVisual": return ServicioResaltador.Activo;
                case "oscuro": return Tema.Oscuro;
                case "resaltar": return Vmx.Pref.ResaltarEnCad;
                case "irSel": return Vmx.Pref.IrAlSeleccionar;
                case "selIr": return Vmx.Pref.SeleccionarAlIr;
                case "auto": return Vmx.Pref.AnalizarAlAbrir;
            }
            return false;
        }

        public void Alternar(IRibbonControl c, bool presionado)
        {
            switch (c.Id)
            {
                case "panel": Vmx.MostrarPanel(presionado); break;
                case "guiaVisual": ServicioResaltador.EstablecerActivo(presionado, true); break;
                case "oscuro": Vmx.Pref.Tema = presionado ? "Oscuro" : "Claro"; Vmx.Pref.Guardar(); Tema.Aplicar(Vmx.Pref.Tema); break;
                case "resaltar": Vmx.Pref.ResaltarEnCad = presionado; Vmx.Pref.Guardar(); break;
                case "irSel": Vmx.Pref.IrAlSeleccionar = presionado; Vmx.Pref.Guardar(); break;
                case "selIr": Vmx.Pref.SeleccionarAlIr = presionado; Vmx.Pref.AplicarACad(); Vmx.Pref.Guardar(); break;
                case "auto": Vmx.Pref.AnalizarAlAbrir = presionado; Vmx.Pref.Guardar(); break;
            }
            Invalidar();
        }

        public void Accion(IRibbonControl c) => Complemento.Accion(c.Id);

        // ------------------------------------------------------------ iconos dibujados en código (como los de la cinta de AutoCAD)

        public Bitmap Imagen(IRibbonControl c)
        {
            switch (c.Id)
            {
                case "panel": return Icono("ML", Color.FromArgb(0x0F, 0x6C, 0xBD));
                case "analizar": return Icono("▦", Color.FromArgb(0x1F, 0x8A, 0x4C));
                case "definirPartida": return Icono("⊞", Color.FromArgb(0x0F, 0x6C, 0xBD));
                case "perfiles": return Icono("☰", Color.FromArgb(0x6B, 0x4F, 0xBB));
                case "copiarMeta": return Icono("❐", Color.FromArgb(0x0F, 0x6C, 0xBD));
                case "pegarMeta": return Icono("📋", Color.FromArgb(0x1F, 0x8A, 0x4C));
                case "conectar": return Icono("⇄", Color.FromArgb(0x6B, 0x4F, 0xBB));
                case "proponer": return Icono("✦", Color.FromArgb(0x0F, 0x6C, 0xBD));
                case "medir": return Icono("◢", Color.FromArgb(0x1F, 0x8A, 0x4C));
                case "medirTodo": return Icono("Σ", Color.FromArgb(0x1F, 0x8A, 0x4C));
                case "escribir": return Icono("✎", Color.FromArgb(0xC2, 0x7C, 0x0E));
                case "informe": return Icono("≡", Color.FromArgb(0x55, 0x60, 0x6E));
                case "ir": return Icono("◎", Color.FromArgb(0x0F, 0x6C, 0xBD));
                case "celdasCad": return Icono("↩", Color.FromArgb(0x1F, 0x8A, 0x4C));
                case "procesar": return Icono("∑+", Color.FromArgb(0x6B, 0x4F, 0xBB));
                case "revision": return Icono("☑", Color.FromArgb(0x1F, 0x8A, 0x4C));
                case "guiaVisual": return Icono("╋", Color.FromArgb(0x7C, 0x3A, 0xED));
                case "secVer": return Icono("▣", Color.FromArgb(0x0F, 0x6C, 0xBD));
                case "secSiguiente": return Icono("▼", Color.FromArgb(0xC2, 0x7C, 0x0E));
                case "secCambios": return Icono("⇅", Color.FromArgb(0x1F, 0x8A, 0x4C));
                case "oscuro": return Icono("☾", Color.FromArgb(0x33, 0x3A, 0x44));
                case "resaltar": return Icono("◐", Color.FromArgb(0xC2, 0x7C, 0x0E));
                case "irSel": return Icono("⌖", Color.FromArgb(0x55, 0x60, 0x6E));
                case "selIr": return Icono("▣", Color.FromArgb(0x1E, 0x6F, 0xD9));
                case "auto": return Icono("↻", Color.FromArgb(0x1F, 0x8A, 0x4C));
                case "config": return Icono("⚙", Color.FromArgb(0x55, 0x60, 0x6E));
                case "mMedir": return Icono("◢", Color.FromArgb(0x1F, 0x8A, 0x4C));
                case "ayuda": return Icono("?", Color.FromArgb(0x0F, 0x6C, 0xBD));
                case "version": return Icono("i", Color.FromArgb(0x0F, 0x6C, 0xBD));
                default: return Icono("?", Color.FromArgb(0x55, 0x60, 0x6E));
            }
        }

        static Bitmap Icono(string texto, Color color)
        {
            const int t = 32;
            var bmp = new Bitmap(t, t);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                using (var path = Redondeado(new Rectangle(1, 1, t - 3, t - 3), 7))
                using (var b = new SolidBrush(color)) g.FillPath(b, path);
                using (var f = new Font("Segoe UI Symbol", texto.Length > 1 ? 10.5f : 15f, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    var sz = g.MeasureString(texto, f);
                    g.DrawString(texto, f, Brushes.White, (t - sz.Width) / 2, (t - sz.Height) / 2);
                }
            }
            return bmp;
        }

        static GraphicsPath Redondeado(Rectangle r, int radio)
        {
            int d = radio * 2;
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}
