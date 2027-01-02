# LispManager v1.0: administrador de rutinas LISP dentro de AutoCAD / Civil 3D

## Qué hace

Lee las carpetas de rutinas que le indiques y muestra en un panel acoplable cada `.lsp` con sus comandos. Marca los **LISP nuevos**, los **actualizados** y los **comandos nuevos**, y guarda un historial de cambios. Desde el panel se cargan y ejecutan las rutinas sin usar `APPLOAD`.

## Requisitos

- AutoCAD o Civil 3D 2025, 2026 o 2027.
- Para compilar: SDK de .NET 10.

## Instalación

1. `Compilar.ps1` (solo si no existe `LispManager.bundle`).
2. Doble clic en `Instalar.bat`. Si se ejecuta desde el repositorio, agrega la carpeta `DEV` a las carpetas de rutinas.
3. Abrir AutoCAD. Aparece el panel **Rutinas LISP** en la pestaña **CoAD** de la cinta.

## Uso

1. `LSM` (o el botón **Administrador LISP**) abre el panel. Se puede acoplar a la izquierda o derecha y ocultar automáticamente, como una Tool Palette.
2. Si no hay carpetas, botón **Carpetas → Agregar carpeta**. Se leen las subcarpetas.
3. Doble clic o Enter en un comando: carga la rutina y lo ejecuta.
4. Clic derecho: solo cargar, favorito, cargar al abrir dibujos, editar, abrir carpeta o README, copiar comando.
5. Filtros: **Todos**, **Novedades**, **Favoritos**, **Historial**.
6. **Marcar visto** quita las etiquetas NUEVO y ACTUALIZADO.

Búsqueda: texto contenido, `*` y `?`, varios términos con `,`, `!` excluye, `=` exacto; sin distinguir mayúsculas ni tildes.

## Comandos

| Comando | Qué hace |
|---|---|
| `LSM` | Abre el administrador |
| `LSMSCAN` | Vuelve a leer las carpetas |
| `LSMNEWS` | Lista las novedades en la línea de comandos |
| `LSMSEEN` | Marca las novedades como vistas |
| `LSMCFG` | Agregar o quitar carpetas y días de novedad |
| `LSMHELP` | Lista de comandos |

## Configuración

`%APPDATA%\LispManager\config.json`

| Opción | Por defecto | Notas |
|---|---|---|
| `Folders` | vacío | Carpetas de rutinas. |
| `Excluded` | `_versiones`, `*.bundle`, `specs`, `pruebas`, `tests`, `.git` | Nombres de subcarpeta que no se leen. |
| `NewDays` | 15 | Días que una novedad se muestra como nueva. |
| `StartupNotice` | `true` | Aviso de novedades al abrir AutoCAD. |

## Casos especiales (decisiones tomadas)

| Caso | Qué hace |
|---|---|
| Primera lectura de una carpeta | Es la línea base: nada se marca como nuevo. |
| Archivo movido sin cambios | No es novedad. |
| Solo cambian los saltos de línea | No es novedad. |
| Carpeta o unidad desconectada | Se conserva lo registrado. |
| Mismo comando en dos archivos | Se marca `repetido`; se carga el archivo elegido. |
| Dos equipos | Cada uno lleva sus propias novedades. |
| `SECURELOAD` | Si la carpeta no es de confianza, AutoCAD pide permiso al cargar. LispManager no cambia `TRUSTEDPATHS`. |

## Datos en el DWG

Ninguno. Estado e historial en `%APPDATA%\LispManager\state.json`.

## Pruebas

- 2026-12-30: compilado para 2026 y 2027 sin errores; 15 pruebas de lectura, novedades y búsqueda (.NET 10, fuera de AutoCAD).
- **Sin probar dentro de AutoCAD**: cinta, panel, temas, teclado, ejecución de rutinas y vigilancia de carpetas.

## Limitaciones

- Solo detecta comandos definidos con `defun c:`. Los `.fas` y `.vlx` se listan sin comandos.
- No lista plugins .NET.

## Archivos

| Archivo | Contenido |
|---|---|
| `src/LispManager/Scanner.cs` | Lectura de rutinas, cabecera y `herramientas.json`. |
| `src/LispManager/Data.cs` | Configuración, novedades, historial y búsqueda. |
| `src/LispManager/Plugin.cs` | Arranque, vigilancia de carpetas, carga y ejecución. |
| `src/LispManager/Panel.cs` | Panel acoplable. |
| `src/LispManager/Ribbon.cs` | Panel de la cinta. |
| `src/LispManager/Commands.cs` | Comandos. |

## Historial

- 1.0.0 (2026-12-30): primera versión.
