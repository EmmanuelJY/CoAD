# EstadosCAD 1.0: clasificador de elementos por estados (plugin .NET)

Paleta acoplable (como la de Propiedades) para clasificar objetos del dibujo en **grupos principales** y, dentro de cada uno, en **subgrupos de estado**: **To Do**, **Process** y **Complete**. La clasificación se guarda **dentro del DWG**, así que al volver a abrir el archivo todo sigue agrupado.

![Vista previa](vista-previa.png)

*La vista previa se generó con el mismo diseño de la paleta, pero fuera de AutoCAD y con datos de ejemplo.*

## Requisitos

- Windows de 64 bits.
- **AutoCAD 2025, 2026 o 2027**, o un vertical basado en AutoCAD (**Civil 3D**, Map 3D…). AutoCAD LT no sirve, porque no carga plugins .NET.

## Instalación

1. Haz doble clic en **`Instalar.bat`**. No pide permisos de administrador: copia `EstadosCAD.bundle` a `%APPDATA%\Autodesk\ApplicationPlugins\`, que es una carpeta de confianza, así que no sale el aviso de seguridad y el plugin se carga solo en cada inicio.
2. Abre AutoCAD o Civil 3D. En la línea de comandos debe aparecer
   `EstadosCAD 1.0.0 cargado. ESTADOS abre la paleta · ESTAYUDA lista los comandos`.
3. Escribe **`ESTADOS`**. La paleta se puede **acoplar a la izquierda o a la derecha**, ocultar automáticamente (botón de auto-ocultar) o dejar flotante. AutoCAD recuerda su posición.

**Instalación manual:** `NETLOAD` y elige `EstadosCAD.bundle\Contents\<versión>\EstadosCAD.dll`.

## Cómo se trabaja

1. **Crea o importa los grupos principales.** Con **＋ Nuevo** creas uno (queda activo). Con **Importar…** cargas muchos a la vez desde un `.txt`/`.csv`, y con **Pegar lista** desde el **portapapeles** (por ejemplo, una columna copiada de Excel). **Exportar…** guarda el informe CSV.
2. **Elige el grupo activo** con un clic en la lista. Todo lo que hagas después se aplica a ese grupo.
3. **Cambia estados.** Selecciona objetos y pulsa **To Do**, **Process** o **Complete**. Si no hay nada seleccionado, el plugin pide designar. **↻ Ciclar** pasa cada objeto al estado siguiente.
4. **Cierra el grupo** cuando esté terminado. Un grupo cerrado queda marcado con ✔, ya no admite cambios de estado y se oculta de la lista (activa **Ver cerrados** para verlo). Al cerrarlo, se activa el siguiente grupo abierto. **Reabrir** lo vuelve a editar.

### Los dos modos

Cada grupo principal tiene su propio modo, que se cambia en la sección **MODO**:

| Modo | Estados | Ciclar |
|---|---|---|
| 3 estados | To Do · Process · Complete | To Do → Process → Complete → To Do |
| 2 estados | To Do · Completed | To Do ⇄ Completed |

Al pasar de 3 a 2 estados, lo que estaba en Process vuelve a To Do (la paleta pregunta antes).

### Ocultar, aislar y seleccionar

- La casilla de cada estado lo **muestra u oculta**. Ocultar un estado oculta sus objetos y la marca se guarda en el dibujo; los objetos que cambian a un estado oculto también se ocultan.
- **Aislar** (por estado o **Aislar grupo**) oculta todo lo que no pertenece a ese grupo o estado en el espacio actual. **Fin aislar** devuelve exactamente lo que ocultó. **Mostrar todo** termina el aislamiento y revela todos los estados ocultos de todos los grupos.
- **Sel** selecciona los objetos de un estado; **Seleccionar grupo**, todos los del grupo. La selección queda activa para usarla con otros comandos (Propiedades, Mover, etc.).
- En la lista **Elementos**, un **doble clic** selecciona el objeto y encuadra la vista en él.
- **Colorear por estado** dibuja los objetos del grupo activo en rojo (To Do), naranja (Process) y verde (Complete) **sin modificar los objetos**: al desactivarlo recuperan sus colores reales y no queda nada en el DWG.

### Otros detalles de la paleta

- La barra de cada grupo muestra el avance: completados / total. Process cuenta como medio completado en el porcentaje.
- Al pie se ve un resumen de la **selección actual** respecto al grupo activo (cuántos objetos hay en cada estado y cuántos sin estado).
- **Consultar** indica en qué grupos y con qué estado está cada objeto seleccionado.
- Un objeto puede pertenecer a **varios grupos principales**, con un estado en cada uno; dentro de un mismo grupo solo tiene un estado.
- Pasa el ratón sobre un grupo para ver su descripción y las fechas de creación y cierre. Doble clic para renombrarlo o editar la descripción.

## Comandos

Todos los botones de la paleta llaman a estos comandos, así que también se pueden usar en la línea de comandos, en macros o en la RuedaCAD.

| Comando | Qué hace |
|---|---|
| `ESTADOS` | Abre la paleta |
| `ESTTODO` / `ESTPROCESO` / `ESTCOMPLETO` | Asigna el estado a la selección actual (o pide designar) en el grupo activo |
| `ESTCICLAR` | Pasa cada objeto al estado siguiente según el modo del grupo |
| `ESTQUITAR` | Quita los objetos del grupo activo |
| `ESTGRUPO` | Gestión de grupos desde la línea de comandos: Nuevo, Activar, Renombrar, Cerrar, Reabrir, Modo, Eliminar, Listar |
| `ESTSEL` | Selecciona los objetos de un estado o de todo el grupo |
| `ESTOCULTAR` / `ESTMOSTRAR` | Oculta o muestra un estado |
| `ESTAISLAR` | Aísla el grupo activo o uno de sus estados |
| `ESTFINAISLAR` | Termina el aislamiento |
| `ESTMOSTRARTODO` | Termina el aislamiento y revela todos los estados ocultos |
| `ESTCOLORES` | Activa o desactiva el coloreado por estado |
| `ESTINFO` | Indica los grupos y estados de los objetos designados |
| `ESTIMPORTAR` | Importa una lista de grupos principales (con `FILEDIA` = 0 pide la ruta en la línea de comandos) |
| `ESTEXPORTAR` | Exporta un informe CSV: grupo, estado, handle, tipo, capa y espacio de cada objeto |
| `ESTLIMPIAR` | Quita de los grupos las referencias a objetos que ya no existen |
| `ESTAYUDA` | Lista los comandos |

Los cambios de estado, ocultar y aislar son comandos normales: **se deshacen con `U` / Ctrl+Z**.

## Formato de la lista de grupos (importar)

Una fila por grupo. Columnas separadas por `;` o tabulador (o por `,` si todas las filas la tienen). Solo el nombre es obligatorio:

```
Nombre;Descripcion;Modo;Estado
Tramo 1 - Pilas P1-P4;Cimentación y fustes;3;Abierto
Tramo 2 - Estribo E2;;2;Abierto
Replanteo inicial;Ya revisado;3;Cerrado
```

- **Modo**: `3` (To Do / Process / Complete) o `2` (To Do / Completed). Por defecto, 3.
- **Estado**: `Abierto` o `Cerrado` (también `Terminado`, `1`, `Sí`).
- Se ignoran las filas vacías, las que empiezan con `#`, la fila de cabecera y los nombres que ya existen en el dibujo.
- Se leen archivos en UTF-8 o ANSI (el CSV que guarda Excel en Windows), así que las tildes y la ñ se conservan.
- Una lista de una sola columna (un nombre por línea) también vale, y se puede pegar desde el portapapeles.

## Cómo se guardan los datos en el DWG

Todo vive en el diccionario de objetos con nombre, en la entrada **`EST_ESTADOS`**:

```
EST_ESTADOS
  CONFIG      grupo activo
  AISLADOS    objetos que ocultó el último aislamiento (para poder restaurarlos)
  G0001 …     un diccionario por grupo principal
    INFO      nombre, descripción, cerrado, modo, estados ocultos, fechas
    E0 E1 E2  objetos en To Do / Process / Complete
```

Los objetos se guardan como **punteros suaves (código DXF 330)**: AutoCAD los convierte en handles al guardar y los vuelve a enlazar al abrir. Los objetos no reciben xdata ni cambian de capa o color; solo cambia su visibilidad cuando ocultas o aíslas.

- Si **borras** un objeto, deja de contar en su grupo. Si deshaces el borrado, vuelve a contar.
- Si **copias** un objeto, la copia **no** hereda el estado (es un objeto nuevo, sin clasificar).
- Sin el plugin instalado, el DWG se abre con normalidad: los datos quedan guardados y reaparecen al volver a instalarlo.
- Para ver los datos sin el plugin: `(dictsearch (namedobjdict) "EST_ESTADOS")`.

## Qué está probado y qué no

- Compila sin errores ni avisos para AutoCAD 2025 y 2026 (.NET 8) y 2027 (.NET 10).
- 104 pruebas automáticas fuera de AutoCAD: lectura de listas (cabecera, duplicados, comillas, tabuladores, comas, UTF-8 y ANSI) y carga del diseño de la paleta en modo claro y oscuro, con todos sus controles.
- Las pruebas dentro de AutoCAD están en la sección siguiente.

## Pruebas en AutoCAD

Probado el 9/12/2026 en **Civil 3D 2026** (versión 1.0.0), en un dibujo de prueba en blanco:

- El plugin se carga solo desde `%APPDATA%\Autodesk\ApplicationPlugins` y registra todos los comandos.
- La paleta se abre con `ESTADOS`, toma el tema oscuro de AutoCAD y **se acopla al borde derecho** junto a Propiedades.
- Crear grupos, activar, renombrar, cerrar y reabrir; con un grupo cerrado, los cambios de estado se rechazan con un mensaje.
- To Do / Process / Complete, Ciclar (incluido un objeto sin estado, que pasa a To Do), Quitar y el cambio a 2 estados (Process pasa a To Do).
- Ocultar y mostrar un estado, aislar un estado, aislar el grupo, Fin aislar y Mostrar todo: cada objeto quedó visible u oculto según lo esperado.
- Sel selecciona los objetos del estado y la selección queda activa.
- Colorear por estado pinta los objetos al instante y se actualiza al cambiarlos de estado desde la paleta; los contadores y la barra de avance se refrescan solos.
- Guardado: el DWG guardado y abierto de nuevo (con ObjectDBX) conserva los grupos y los objetos de cada estado.

Segunda prueba (versión final, mismo día): importar una lista CSV con tildes y exportar el informe CSV funcionan; con `FILEDIA` = 0 ambos comandos piden la ruta en la línea de comandos (útil en scripts).

No probado todavía: AutoCAD 2025 y 2027 (compilan, pero no se abrieron), Pegar lista desde el portapapeles, el doble clic en Elementos y el coloreado sobre objetos de Civil 3D (alineaciones, superficies…), que pueden imponer sus propios colores.

## Desinstalar

Ejecuta `Desinstalar.bat`. Los datos guardados en tus DWG no se tocan.

## Compilar desde el código fuente

Requiere el SDK de .NET 10, que también compila para .NET 8. El SDK de AutoCAD se descarga de NuGet.

```
powershell -ExecutionPolicy Bypass -File Compilar.ps1       # compila 2025, 2026 y 2027, arma el bundle y pasa las pruebas
dotnet build src/EstadosCAD -c Release -p:AcadVersion=2026  # una sola versión
```

| Archivo | Contenido |
|---|---|
| `Plugin.cs` | Arranque, eventos del dibujo, paleta acoplable (PaletteSet) y coloreado por estado (DrawableOverrule) |
| `Comandos.cs` | Todos los comandos `EST*` |
| `Modelo.cs` | Estados, grupos y lectura y escritura en el diccionario `EST_ESTADOS` |
| `Paleta.cs` | Lógica de la paleta |
| `PaletaXaml.cs` | Diseño de la paleta (XAML) |
| `ListaGrupos.cs` | Lectura de listas de grupos para importar |
| `Entrada.cs` | Cuadro de diálogo para nombres |
