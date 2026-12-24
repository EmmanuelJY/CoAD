# FiltroSel v1.1: filtro de selección dinámico (plugin .NET)

Versión mejorada de FILTER y QSELECT para AutoCAD 2026/2027 y Civil 3D 2026. Se filtra con casillas, por pestañas de propiedad, y cada lista tiene su barra de búsqueda. Los conteos se actualizan en vivo.

## Comandos
| Comando | Qué hace |
|---|---|
| `FSEL` | Si ya hay objetos seleccionados, filtra esos. Si no, pide la selección (ENTER sin designar = todo el espacio actual). Abre el cuadro y, al pulsar **Seleccionar**, deja seleccionados los objetos que cumplen. |
| `FSELR` | Repite el último filtro aplicado con `FSEL` sobre una selección nueva, sin abrir el cuadro. |
| `FSELW` | Abre la **ventana independiente**: queda abierta mientras se dibuja, con el mismo filtro de casillas sobre todos los objetos del espacio actual. |
| `FSELON` | Enciende o apaga el **filtrado activo** (abre la ventana si hace falta). |
| `FSELA` | Deja en la selección actual solo lo que cumple el filtro de la ventana. |
| `FSELT` | Selecciona todo lo que cumple el filtro de la ventana en el espacio actual. |
| `-FSEL` | Fija el filtro de una propiedad desde la línea de comandos, para macros: `-FSEL` → `capa` → `EJE*`. `*` quita el filtro de esa propiedad. |
| `FSELAYUDA` | Lista los comandos. |

El resultado queda como selección activa con pinzamientos, listo para cualquier comando (BORRAR, PROPIEDADES, CAMBIAR CAPA, etc.).

## Ventana independiente y filtrado activo
1. `FSELW` abre la ventana. Se puede mover a otro monitor y no bloquea AutoCAD.
2. Marca las propiedades y los valores que deben pasar.
3. Pulsa **Filtrado activo**. En verde (`SÍ`), cada selección en el dibujo conserva solo los objetos que cumplen, tanto sin comando (pinzamientos) como cuando un comando pide designar objetos. El botón se puede cambiar en medio de un comando.
4. La ventana informa de la última selección: `7 cumplen, 4 descartados`.

| Caso | Qué hace |
|---|---|
| Cerrar la ventana | Apaga el filtrado, para que no quede un filtro actuando sin verse. El filtro se recuerda al reabrirla en la misma sesión. |
| Cambiar de dibujo o de presentación | Relee los valores y conserva el filtro. |
| El dibujo cambia | Se relee sola tras cada comando si la lectura tarda menos de 0,4 s. En dibujos grandes avisa y se relee con **Actualizar**. |
| Valor que no existía al crear el filtro (capa nueva) | No pasa hasta que se marca. |
| `TODO`, `Previo` y `Último` dentro de un comando, `ssget "_X"` y rutinas que leen todo el dibujo | No se filtran, para no quitar objetos a un proceso que los necesita todos. |
| Rutinas que seleccionan por ventana mediante código | Sí se filtran: no se distinguen de una selección a mano. Apaga el filtrado antes de ejecutarlas. |
| Comandos que piden un solo objeto (EMPALME, DESFASE) | No se filtran: no usan un conjunto de selección. |

## El cuadro
**Apartado superior: propiedades.** Cada fila es una propiedad. La casilla indica si la propiedad **se usa en el filtro**. Al hacer clic en una fila se abre su pestaña abajo. Las columnas muestran cuántos valores están marcados y cuántos objetos tienen un valor marcado. Las propiedades que están filtrando aparecen en negrita.

**Apartado inferior: una pestaña por propiedad** con la lista de sus valores:
- **Valor**: la casilla indica si el objeto con ese valor pasa el filtro.
- **Total**: objetos de la selección con ese valor.
- **Coinciden**: objetos con ese valor que cumplen las **demás** propiedades activas. Así se ve en vivo qué queda al combinar filtros. Los valores en gris no tienen objetos que coincidan.
- Al cambiar una casilla, la propiedad se activa sola. Para desactivarla sin perder las marcas, usa **Usar esta propiedad** o la casilla de arriba.
- Botones: **Marcar todo**, **Desmarcar todo** e **Invertir**, que actúan sobre los valores visibles (respetan la búsqueda). **Solo con coincidencias** marca solo los valores que tienen objetos en el resultado.
- Al hacer clic en el encabezado de una columna se ordena por ella, por ejemplo por Total para ver las capas con más objetos.

Las pestañas que están filtrando muestran `● Capa (3/40)`.

Propiedades disponibles: Tipo de objeto, Capa, Color, Tipo de línea, Grosor de línea, y además, si algún objeto de la selección las tiene: Transparencia, Escala de tipo de línea, Nombre de bloque (nombre efectivo de los bloques dinámicos), Estilo (de texto, de cota, de directriz múltiple, de tabla, de línea múltiple y de objetos de Civil 3D), Contenido de texto, Patrón de sombreado, Cerrado (Sí/No) y Nombre (Civil 3D). Los objetos a los que no aplica una propiedad tienen el valor `(no aplica)`, que se marca o desmarca como cualquier otro.

## Selección múltiple de casillas
- Si seleccionas varias filas (Mayús/Ctrl + clic, o **Ctrl+A**) y marcas la casilla de una de ellas, el cambio se aplica a **todas las seleccionadas**.
- **Espacio** alterna la casilla de todas las filas seleccionadas.
- Clic derecho: *Marcar seleccionados*, *Desmarcar seleccionados*, *Marcar solo los seleccionados*.

## Barras de búsqueda
Hay una barra en el apartado superior y otra en cada pestaña.
- Al escribir, la lista se reduce a lo que coincide.
- **Enter** marca solo las coincidencias y desmarca el resto. En el apartado superior, activa solo las propiedades que coinciden.
- **Mayús+Enter** añade las coincidencias a lo ya marcado. **Ctrl+Enter** las quita.
- **Esc** limpia la búsqueda. Con la barra vacía, cierra el cuadro.

Sintaxis (no distingue mayúsculas ni tildes):

| Escribes | Coincide con |
|---|---|
| `eje` | valores que contienen "eje" |
| `C-*` / `?-EJE` | comodines `*` (cualquier texto) y `?` (un carácter) |
| `muro, losa` | cualquiera de los términos |
| `!0` | todo lo que no contiene "0" |
| `muro*, !*temp*` | empieza por "muro" y no contiene "temp" |
| `=0` | exactamente "0" |

Ejemplo: en la pestaña **Capa** escribe `geo*, !*txt*` y pulsa Enter. Quedan marcadas las capas que empiezan por "geo" y no contienen "txt".

## Pie del cuadro
- **Resultado: X de N objetos**, en vivo.
- **Invertir resultado** selecciona los que **no** cumplen.
- **Último filtro** recupera el filtro de la vez anterior en esta sesión de AutoCAD.
- **Restablecer** desactiva todo y vuelve a marcar todos los valores.

## Instalación
1. `Compilar.ps1` (necesita el SDK de .NET 8 y el de .NET 10 para la versión 2027):
   ```
   $env:PATH="$env:LOCALAPPDATA\Microsoft\dotnet;$env:PATH"
   powershell -ExecutionPolicy Bypass -File Compilar.ps1
   ```
2. `Instalar.bat` (sirve también para actualizar con AutoCAD abierto: la versión nueva se usa al reiniciarlo) copia `FiltroSel.bundle` a `%APPDATA%\Autodesk\ApplicationPlugins`. AutoCAD 2027 y Civil 3D 2026 lo cargan solos al iniciar. Si sale el aviso "Unsigned Executable File", elige **Always Load**.
3. Para probar sin instalar: `NETLOAD` → `build\bin\2026\FiltroSel.dll` (Civil 3D 2026) o `build\bin\2027\FiltroSel.dll`.

## Archivos
- `src/FiltroSel/Comandos.cs`: comandos y obtención de la selección.
- `src/FiltroSel/Activo.cs`: ventana independiente, eventos de selección y filtrado activo.
- `src/FiltroSel/Datos.cs`: lectura de propiedades, cálculo del filtro y conteos, y sintaxis de búsqueda.
- `src/FiltroSel/Dialogo.cs`: interfaz (WinForms), común al cuadro y a la ventana.

## Pruebas
- 2026-12-24, AutoCAD 2027, dibujo de prueba: selección por captura dentro y fuera de `SELECT`, selección con pinzamientos, `BORRAR` y un solo `U`, botones, cambio de presentación y de dibujo, cierre de la ventana y 40 000 objetos (5 842 designados en 0,13 s).
- **Sin probar**: selección con el ratón, AutoCAD y Civil 3D 2026 (solo se compiló) y objetos de Civil 3D con la ventana.

## Limitaciones
- La interfaz no sigue el tema oscuro de AutoCAD.

## Historial
- 1.1.0 (2026-12-24): ventana independiente con filtrado activo; `FSELR` ya no ignora una propiedad del filtro que falta en la selección; el instalador actualiza con AutoCAD abierto.
- 1.0.0: cuadro de filtrado `FSEL` y `FSELR`.

## Notas
- Las propiedades de Civil 3D (estilo y nombre) se leen por reflexión, así que el plugin funciona también en AutoCAD sin Civil 3D.
- El cálculo es lineal en objetos × propiedades: con decenas de miles de objetos los conteos se actualizan al instante.
- Posibles ampliaciones: rangos numéricos (longitud, área, elevación), atributos de bloque y guardar filtros con nombre.
