# FiltroSel: filtro de selección dinámico (plugin .NET)

Versión mejorada de FILTER y QSELECT para AutoCAD 2026/2027 y Civil 3D 2026. Se filtra con casillas, por pestañas de propiedad, y cada lista tiene su barra de búsqueda. Los conteos se actualizan en vivo.

## Comandos
| Comando | Qué hace |
|---|---|
| `FSEL` | Si ya hay objetos seleccionados, filtra esos. Si no, pide la selección (ENTER sin designar = todo el espacio actual). Abre el cuadro y, al pulsar **Seleccionar**, deja seleccionados los objetos que cumplen. |
| `FSELR` | Repite el último filtro aplicado con `FSEL` sobre una selección nueva, sin abrir el cuadro. |

El resultado queda como selección activa con pinzamientos, listo para cualquier comando (BORRAR, PROPIEDADES, CAMBIAR CAPA, etc.).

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
2. `Instalar.bat` copia `FiltroSel.bundle` a `%APPDATA%\Autodesk\ApplicationPlugins`. AutoCAD 2027 y Civil 3D 2026 lo cargan solos al iniciar. Si sale el aviso "Unsigned Executable File", elige **Always Load**.
3. Para probar sin instalar: `NETLOAD` → `build\bin\2026\FiltroSel.dll` (Civil 3D 2026) o `build\bin\2027\FiltroSel.dll`.

## Archivos
- `src/FiltroSel/Comandos.cs`: comandos `FSEL` y `FSELR` y obtención de la selección.
- `src/FiltroSel/Datos.cs`: lectura de propiedades, cálculo del filtro y conteos, y sintaxis de búsqueda.
- `src/FiltroSel/Dialogo.cs`: interfaz (WinForms).

## Notas
- Las propiedades de Civil 3D (estilo y nombre) se leen por reflexión, así que el plugin funciona también en AutoCAD sin Civil 3D.
- El cálculo es lineal en objetos × propiedades: con decenas de miles de objetos los conteos se actualizan al instante.
- Posibles ampliaciones: rangos numéricos (longitud, área, elevación), atributos de bloque y guardar filtros con nombre.
