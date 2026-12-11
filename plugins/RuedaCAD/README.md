# RuedaCAD 2.2: rueda de comandos para AutoCAD (plugin .NET)

Es una rueda radial como la de los videojuegos. Pulsas **Tab** con AutoCAD en reposo y la rueda aparece en el centro de la pantalla. Deslizas el ratón hacia una opción y, al **soltar Tab** o hacer **clic**, se ejecuta el comando o la rutina LISP.

Reemplaza a `RuedaComandos.lsp` + `RuedaTab.ahk`: ya no hace falta AutoHotkey, porque el plugin escucha la tecla desde dentro de AutoCAD.

![Vista previa](vista-previa.png)

*La vista previa es aproximada: se generó con la misma geometría, pero fuera de AutoCAD.*

## Requisitos

- Windows de 64 bits.
- **AutoCAD 2024, 2025, 2026 o 2027**, o un vertical basado en AutoCAD (Civil 3D, Map 3D...). AutoCAD LT **no** sirve, porque no carga plugins .NET.

## Instalación

1. Descomprime `RuedaCAD.zip` en cualquier carpeta.
2. **Cierra AutoCAD.**
3. **Retira la versión LISP + AutoHotkey** si aún la tienes, para que Tab no la abra también:
   - Cierra `RuedaTab.ahk`: clic derecho en la **H verde** de la bandeja → **Exit**. Borra también su acceso directo de `shell:startup`.
   - En AutoCAD, `APPLOAD` → **Conjunto de inicio** → **Contenido...** → quita `RuedaComandos.lsp`.
4. Haz doble clic en **`Instalar.bat`** y acepta el permiso de administrador. El instalador copia `RuedaCAD.bundle` a `C:\Program Files\Autodesk\ApplicationPlugins\`. Esa es la carpeta de confianza de AutoCAD: no salta el aviso de seguridad y el plugin se carga solo en cada inicio.
5. Abre AutoCAD. En la línea de comandos debe aparecer:
   `RuedaCAD 2.2.0 cargado. Tecla: Tab | WHEEL abrir · WHEELCFG configurar · WHEELHELP comandos`
6. **Para recuperar tus ruedas de la versión LISP:** escribe `WHEELIMPORT`. El comando lee `Support\RuedaComandos.cfg`; si no lo encuentra, te pide el archivo.

**Instalación manual, sin el script:** escribe `NETLOAD` y elige `RuedaCAD.bundle\Contents\<tu versión>\RuedaCAD.dll`. Si Windows bloquea la DLL, haz clic derecho → Propiedades → **Desbloquear**.

## Uso

| Acción | Resultado |
|---|---|
| **Mantener Tab**, apuntar y **soltar** | Ejecuta el sector señalado. Si sueltas en el centro, cancela |
| **Toque corto de Tab** | La rueda queda abierta: elige con clic o con otro Tab |
| Mover el ratón | Resalta el sector según el **ángulo**. Cerca del centro (zona muerta) no se elige nada |
| Alejarse más del primer anillo | Pasa al **segundo anillo** |
| Sacar el cursor por fuera sobre un sector con puntos (subrueda) | Abre esa subrueda y el cursor vuelve al centro |
| `1`…`9`, `0`, o la **letra** que se ve en el sector | Lo ejecuta directamente |
| Rueda del ratón / flechas | Recorre los sectores; Enter o Espacio lo ejecuta |
| **Clic derecho** o Retroceso | Vuelve a la rueda anterior (o cierra) |
| Esc o clic en el centro | Cancela |

- **Con un comando en curso**, Tab mantiene su función normal: recorrer los puntos de referencia o los campos de la entrada dinámica.
- Si ya **escribiste letras** en la línea de comandos, Tab también sigue autocompletando como siempre.
- **Si tienes objetos seleccionados**, se mantienen seleccionados: comandos como Desplazar o Copiar los usan directamente.
- **La rueda cambia según el contexto:**
  - con textos seleccionados se abre **Textos**;
  - con otros objetos seleccionados, **Edición**;
  - en espacio papel, **Presentación**;
  - en el resto de los casos, **Principal**.

## Comandos

| Comando | Qué hace |
|---|---|
| `WHEEL` | Abre la rueda según el contexto. Sirve para asignarla a un botón o alias |
| `WHEELOPEN` / `(wheel "Edicion")` | Abre una rueda concreta, por nombre o desde LISP |
| `WHEELCFG` | **Editor visual**: ruedas, sectores, iconos, teclas, apariencia, contextos y carpetas de rutinas |
| `WHEELJSON` | Abre el archivo de configuración en el Bloc de notas. Al guardar, la rueda se actualiza sola |
| `WHEELADD` | Agrega un sector desde la línea de comandos |
| `WHEELIMPORT` | Importa el `RuedaComandos.cfg` de la versión LISP |
| `WHEELKEY` | Activa o desactiva la tecla durante la sesión |
| `WHEELRELOAD` | Vuelve a leer la configuración |
| `WHEELFOLDER` | Abre la carpeta de la configuración, donde puedes guardar tus iconos `.png` |
| `WHEELDIAG` | Diagnóstico: tecla, ruedas, rutinas LISP encontradas y **por qué Tab no abrió la rueda la última vez** |
| `WHEELHELP` | Lista los comandos |

## Editor visual (`WHEELCFG`)

- **Ruedas y sectores:** crear, duplicar, renombrar (actualiza las subruedas y contextos que la usan), ordenar y eliminar ruedas. Los sectores se editan en una tabla; los iconos se asignan con un clic en la galería y las rutinas con "Elegir .lsp…". **Probar esta rueda** la abre sin ejecutar nada.
- **Teclas y comportamiento**, **Apariencia** (con selector de color) y **Contextos**.
- **Rutinas LISP:** carpetas donde están tus `.lsp`. "Buscar rutinas ahora" muestra qué sector encuentra su archivo y cuál no.
- Nada se guarda hasta pulsar **Guardar**.

## Rutinas LISP que no están cargadas

Si eliges un sector con una rutina como `CPL` y no está cargada en ese dibujo, RuedaCAD busca el `.lsp` que contiene `(defun c:CPL ...)` y lo carga antes de ejecutarla. Busca en:
1. el campo **Lisp** del sector, si lo rellenaste;
2. las **carpetas de rutinas** del editor;
3. las carpetas de los archivos del **Conjunto de inicio** (APPLOAD), la **ruta de soporte** y las **ubicaciones de confianza**.

Si no la encuentra, lo dice en la línea de comandos en lugar de mostrar "Unknown command".

## Archivo de configuración (`WHEELJSON`)

El archivo es `%APPDATA%\RuedaCAD\RuedaCAD.json`. Se crea la primera vez con comentarios que explican cada opción. Se admiten comentarios `//` y comas sobrantes. Si cometes un error al escribir, AutoCAD indica la línea y la columna, y sigue usando la última configuración válida. Antes de cada guardado desde los comandos se crea una copia `.bak`.

### Sectores

```json
{ "Etiqueta": "Línea", "Comando": "_LINE", "Icono": "linea", "Tecla": "L" }
{ "Etiqueta": "Zoom Ext", "Comando": "'_ZOOM;_E;", "Anillo": 2, "Descripcion": "Zoom a la extensión" }
{ "Etiqueta": "Hatch tramos", "Comando": "HTN", "Color": "#E5A50A" }
{ "Etiqueta": "Más", "Rueda": "Edicion" }
```

| Campo | Para qué |
|---|---|
| `Comando` | `_LINE`, una macro con `;` como Enter (`_ZOOM;_E;`), LISP `(c:CPL)` o el nombre de tu rutina (`HTN`) |
| `Rueda` | En lugar de `Comando`: abre otra rueda como subrueda. También vale `">Edicion"` en `Comando`, como en la versión LISP |
| `Anillo` | `1` es el anillo interior (por defecto) y `2` el exterior. Cada anillo reparte sus sectores en 360° |
| `Icono` | Un nombre interno (ver abajo), `"path:M4,20 L20,4"` (dibujo propio en un cuadro de 24×24), un `.png`/`.ico` (ruta completa o archivo en la carpeta de la configuración) o de 1 a 3 letras. Si lo dejas vacío, se elige según el comando |
| `Tecla` | Letra o número para elegirlo con el teclado. Se muestra en el sector |
| `Descripcion` | Texto que aparece en el centro al señalarlo |
| `Color` | Color de acento propio del sector |

**Iconos internos:**
- Dibujo: `linea polilinea circulo arco rectangulo texto sombreado cota punto bloque`.
- Edición: `mover copiar girar escala simetria desfase recortar alargar empalme unir estirar explotar matriz borrar igualar`.
- Vista y consulta: `zoom capa propiedades medir area seleccion color`.
- Presentaciones: `presentacion modelo papel imprimir bloqueo`.
- Archivo y otros: `guardar exportar deshacer rehacer regenerar lisp`.
- Navegación: `mas volver estrella engranaje`.

### Contextos

Definen qué rueda abre Tab en cada situación. Se usa la **primera regla que se cumpla**:

```json
"Contextos": [
  { "Si": "Seleccion", "Tipos": ["TEXT", "MTEXT"], "Rueda": "Textos" },
  { "Si": "Seleccion", "Tipos": ["AECC_*"], "Rueda": "Civil" },
  { "Si": "Seleccion", "Rueda": "Edicion" },
  { "Si": "EspacioPapel", "Rueda": "Presentacion" }
]
```

- **Condiciones de `Si`:** `Seleccion`, `SinSeleccion`, `EspacioPapel`, `EspacioModelo` y `VentanaGrafica` (dentro de una ventana de presentación). Se pueden combinar con `+`, por ejemplo `"Seleccion+EspacioPapel"`.
- **`Tipos`:** nombres DXF. Admite `*`, así que `AECC_*` abarca todos los objetos de Civil 3D. Para que la regla se cumpla, **todos** los objetos seleccionados deben ser de alguno de esos tipos.

### Teclas y comportamiento

| Opción | Por defecto | Para qué |
|---|---|---|
| `Tecla` | `Tab` | También admite `Shift+Tab`, `Ctrl+Space`, `F1`…`F12`, `º` y los botones laterales del ratón `Raton4` y `Raton5` |
| `TeclasExtra` | — | Otras teclas que abren directamente una rueda, por ejemplo `{ "Shift+Tab": "Mis rutinas" }` |
| `Posicion` | `Ventana` | Dónde aparece la rueda: `Ventana` (centro de AutoCAD), `Cursor` o `Monitor` |
| `CentrarCursor` / `RestaurarCursor` | `true` | Lleva el cursor al centro de la rueda al abrirla y lo devuelve a su sitio al cerrarla |
| `MantenerMs` | `220` | Tiempo a partir del cual cuenta como "mantener y soltar" |
| `ZonaMuerta` | `30` | Radio central, en píxeles, donde no se elige nada. Es la **sensibilidad** |
| `EjecutarAlSalir` | `false` | Modo gesto: ejecutar en cuanto el cursor sale de la rueda |
| `SubruedaAlSalir` | `true` | Salir por un sector de subrueda la abre |
| `CentroRepiteUltimo` | `false` | Un clic en el centro repite el último sector usado |

### Tamaño y aspecto por rueda

Cada rueda puede tener su propio tamaño y color, desde la pestaña **Ruedas y sectores** del editor o en el JSON:

```json
{ "Nombre": "Mis rutinas", "Escala": 0.9, "RadioInterior": 0, "RadioExterior": 0, "AnchoAnillo2": 0, "ColorAcento": "#E5A50A", "AutoAgrandar": false, ... }
```

- `Escala` multiplica el tamaño general; los radios en `0` usan los de Apariencia.
- `AutoAgrandar` (desactivado por defecto) agranda el anillo cuando hay más de 8 sectores. Si está desactivado, la rueda conserva su tamaño y reduce un poco el texto y los iconos.
- En los **Contextos**, `MinObjetos` y `MaxObjetos` permiten, por ejemplo, una rueda para un solo objeto y otra para varios.

En **Apariencia** se configuran el tema (`Auto` sigue el tema claro u oscuro de AutoCAD), la escala, los radios, la opacidad, el color de acento, la fuente y qué se muestra (iconos, números, comando). También:
- `Etiquetas`: `IconoYTexto`, `SoloIcono` (rueda más limpia) o `SoloTexto`;
- `TamanoIcono`, `Separacion` entre sectores, `EmpujeHover` (cuánto sale el sector señalado) y `Sombra`;
- `Colores`: colores propios para `Fondo`, `Sector`, `Borde`, `Texto`, `TextoSuave`, `Centro` y `Hover`.

## Rendimiento

- La ventana de la rueda se crea al cargar AutoCAD y queda lista, transparente y fuera de la pantalla. Al pulsar Tab solo se mueve, sin crearla ni mostrarla de nuevo, que era lo que causaba el parpadeo.
- Todas las ruedas se construyen por adelantado y se guardan en memoria; se reconstruyen solo si cambia la configuración o el tema de AutoCAD.
- La ventana tiene siempre el tamaño de la rueda más grande, así que entrar en una subrueda no la redimensiona.
- Las rutinas LISP se indexan en segundo plano al arrancar: la primera vez que se usa una rutina no hay que esperar a la búsqueda.

## Qué está probado y qué no

**Probado aquí, sin AutoCAD:**
- Compila sin errores ni avisos para AutoCAD 2024 (.NET Framework 4.8), 2025 y 2026 (.NET 8) y 2027 (.NET 10).
- 127 pruebas automáticas de la lógica:
  - lectura y escritura del JSON, con comentarios y errores con número de línea;
  - cálculo del sector por ángulo en sentido horario y antihorario;
  - conversión de macros;
  - lectura de teclas;
  - importación del `.cfg` de la versión LISP;
  - búsqueda de rutinas `(defun c:...)` en carpetas y subcarpetas.
- Los 47 iconos tienen una sintaxis de trazado válida.

**No probado en AutoCAD.** Revisa en especial estos puntos:
1. Que Tab abra la rueda en reposo y no estorbe dentro de los comandos (osnap, entrada dinámica).
2. "Mantener y soltar" frente a "toque y clic".
3. Que la selección previa llegue al comando elegido.
4. Que los contextos detecten la selección: se lee con `SelectImplied` fuera de un comando.
5. La posición y la nitidez en monitores con escala de Windows distinta de 100 % o con varios monitores.
6. Que el foco vuelva al dibujo después de cerrar la rueda.
7. El editor `WHEELCFG` (no se pudo abrir fuera de Windows) y la carga automática de rutinas.

**Si algo falla**, ejecuta `WHEELDIAG` justo después y copia lo que muestra. La línea "Último rechazo" indica por qué Tab no abrió la rueda.

## Desinstalar

Ejecuta `Desinstalar.bat`. Tu configuración se conserva en `%APPDATA%\RuedaCAD`.

## Compilar desde el código fuente

Requiere el SDK de .NET 10, que también compila para .NET Framework 4.8 y .NET 8. El SDK de AutoCAD se descarga solo de NuGet.

```
dotnet build src/RuedaCAD -c Release -p:AcadVersion=2026     # 2024 | 2025 | 2026 | 2027
dotnet run --project tests/Pruebas                           # pruebas sin AutoCAD
```

| Archivo | Contenido |
|---|---|
| `Plugin.cs` | Escucha la tecla (`PreTranslateMessage`), elige la rueda por contexto y ejecuta el comando |
| `RuedaVentana.cs` | La rueda: ventana WPF transparente con anillos, puntero, animación, ratón y teclado |
| `Config.cs` | Modelo, valores por defecto y lectura y escritura del JSON |
| `Iconos.cs` | Iconos vectoriales |
| `ImportarLisp.cs` | Importa el `.cfg` de la versión LISP |
| `Editor.cs` | Editor visual (`WHEELCFG`) |
| `Rutinas.cs` | Busca y carga las rutinas LISP que faltan |
