# Directivas del proyecto CoAD

Reglas para crear y modificar rutinas LISP, plugins .NET y otras herramientas de CoAD. Están deducidas del código y de los README existentes (EditarHatch, LeyendaGGCOD, SyncPlantilla, EstadosCAD, FiltroSel, RuedaCAD, ExportarImagen, AutoCAD-MCP) y de las indicaciones de Emmanuel Jurado.

- **Obligatorio** = se cumple siempre. **Preferido** = se cumple salvo que haya una razón, y la razón se anota en el README.
- Si una regla choca con lo que pide el usuario en la conversación, manda el usuario; luego se evalúa si la regla debe cambiar.

Versión de este documento: 1.2 (2026-12-30).

---

## 1. Ubicación y estructura

### 1.1 Carpetas raíz (obligatorio)

| Carpeta | Qué va |
|---|---|
| `DEV/<área>/<Herramienta>/` | Cada rutina, plugin o herramienta en su propia carpeta, dentro de su área: `01_Metrados`, `02_Geologia`, `03_Layouts`, `04_Obras_de_arte`, `05_Geometria`, `06_Exportar`, `07_Productividad`, `08_IA`. Las versiones históricas anteriores se conservan en el tag de Git `archivo-versiones-lisp` (no en el árbol de trabajo). |
| `Documentation/` | Documentos generales agrupados por tema: directivas de desarrollo (`DIRECTIVAS.md`), guía del repositorio (`GUIA_REPOSITORIO.md`), directivas de metrados (`metrados/`), normas (`normas/`), tablas de datos compartidas (`datos/`) y plantillas (`plantillas/`). |
| `SKILL/<nombre>/` | Skills reutilizables para agentes de IA, cada una con su `SKILL.md`. |
| `scripts/` | Scripts de mantenimiento y verificación del repositorio (`Actualizar-Indices.ps1`, `Verificar-Repo.ps1`). |

Las directivas propias de un proceso concreto (por ejemplo, `DIRECTIVAS_SOMBREADO_ESTRIBOS.md`) van **dentro de la carpeta de la herramienta**, no en `Documentation/`.

### 1.2 Contenido de la carpeta de una rutina LISP

```
DEV/<área>/NombreHerramienta/
  NombreHerramienta.lsp      archivo principal (mismo nombre que la carpeta)
  README.md                  obligatorio
  plantilla_*.csv / *.xlsx   tablas de ejemplo que la rutina lee, si las hay
  DIRECTIVAS_*.md            reglas del proceso, si las hay
  specs/ , pruebas/          opcional
```

### 1.3 Contenido de la carpeta de un plugin .NET

```
DEV/<área>/NombrePlugin/
  README.md
  Compilar.ps1               compila todas las versiones, arma el .bundle y pasa las pruebas
  Instalar.bat / .ps1        copia el bundle a %APPDATA%\Autodesk\ApplicationPlugins (sin admin)
  Desinstalar.bat / .ps1
  packaging/PackageContents.xml
  src/NombrePlugin/          Plugin.cs, Comandos.cs, ... + .csproj + Directory.Build.props
  tests/Pruebas/             pruebas que corren fuera de AutoCAD
  vista-previa.png           si tiene interfaz
```

No se versionan `bin/`, `obj/`, `build/`, `*.bundle/`, `*.zip` ni archivos de prueba generados (ver `.gitignore`). Los bundles compilados se publican como *Releases*.

### 1.4 Registro (obligatorio)

Toda herramienta nueva, o con cambio de versión, comandos o estado, se registra en:

1. `herramientas.json` (manifiesto, ver sección 9),
2. `INDEX.md` (tabla),
3. su `README.md`.

Una herramienta que no está en el manifiesto no existe para el siguiente que trabaje en el repositorio.

---

## 2. Nombres

| Elemento | Regla | Ejemplo |
|---|---|---|
| Carpeta y archivo principal | PascalCase en inglés para las nuevas, descriptivo; las existentes conservan su nombre | `SyncLayers` |
| Prefijo de la herramienta | 2 a 5 letras, único en el manifiesto | `EDH`, `LG`, `SP`, `EST` |
| Comando principal | Corto, fácil de teclear, en mayúsculas | `EDH`, `LEYGG`, `SPL`, `FSEL` |
| Comandos secundarios | Prefijo + sufijo en inglés para las nuevas; las existentes conservan sus comandos | `PFXCFG`, `PFXHELP` |
| Versión de línea de comandos | Guion delante, sin diálogos | `-EXPIMGCFG` |
| Funciones LISP internas | `PFX:nombre` | `EDH:cortar`, `LG:Get` |
| Variables globales LISP | `*PFX:NOMBRE*` | `*EDH:BORRAR-TRAZO*`, `*SP:VERSION*` |
| Diccionario o datos en el DWG | `PFX_NOMBRE` o el nombre del comando | `EST_ESTADOS`, `LEYGG` |
| Capas que crea una herramienta | Prefijo `_` o el del estándar de capas | `_LAYSINC`, `EXPIMG-MARCO` |
| Namespace C# | Igual al nombre del plugin | `namespace EstadosCAD` |

- Antes de elegir un comando, verificar que no exista en AutoCAD/Civil 3D ni en el manifiesto.
- No usar tildes ni ñ en nombres de comandos, funciones, archivos ni capas.

---

## 3. Cabecera estándar (obligatorio)

### 3.1 LISP

Cada `.lsp` principal empieza con esta cabecera (formato que ya usan EditarHatch y LeyendaGGCOD, con campos fijos para leerla rápido):

```lisp
;;; =====================================================================
;;; NombreHerramienta.lsp  -  Comando: CMD  (otros: CMD2, CMD3)
;;; ---------------------------------------------------------------------
;;; @herramienta NombreHerramienta
;;; @version     1.0 2026-12-11
;;; @prefijo     PFX
;;; @comandos    CMD, CMD2, CMD3
;;; @requiere    (nada) | ExportarSVG.lsp | Excel | AutoCAD-MCP
;;; @datos-dwg   (nada) | ldata "PFX" | NOD "PFX_DATOS"
;;; @probado     Civil 3D 2026 (2026-12-11) | sin probar
;;; ---------------------------------------------------------------------
;;; Que hace, en 3 a 10 lineas: entrada, resultado y supuestos.
;;; Todo el comando se deshace con un solo U.
;;; Uso: APPLOAD -> NombreHerramienta.lsp -> CMD
;;; =====================================================================
```

### 3.2 C#

Cada archivo `.cs` empieza con una línea que dice qué contiene. `Plugin.cs` lleva además:

```csharp
// NombrePlugin · @version 1.0.0 · @comandos CMD, CMDCFG, CMDAYUDA · @datos-dwg NOD "PFX_DATOS"
// Arranque del plugin: registro de comandos, eventos de documento y mensaje de carga.
```

La versión vive en **un solo lugar** por plugin (`Plugin.Version`), y `.csproj` y `PackageContents.xml` se actualizan a la par.

---

## 4. Comportamiento obligatorio de un comando

### 4.1 Deshacer y errores

- **Un solo `U` revierte todo el comando**: `vla-StartUndoMark` / `vla-EndUndoMark` en LISP; en C#, una transacción y comandos registrados normalmente.
- `*error*` local que:
  1. borra los objetos temporales,
  2. restaura las variables de sistema que cambió (`CMDECHO`, `OSMODE`, `CLAYER`, etc.),
  3. cierra la marca de deshacer,
  4. **no** muestra error si el usuario canceló (`*CANCEL*,*EXIT*,*QUIT*,*BREAK*,*CANCELAR*`), y si fue otro error lo muestra como `Error: <mensaje>`.
- En C#, ningún comando deja escapar una excepción: `try/catch` con mensaje claro en la línea de comandos. Un error en un plugin puede cerrar AutoCAD y perder el trabajo del usuario.

### 4.2 Seguridad de los datos

- El objeto original solo se borra o reemplaza si el resultado se creó bien. Si algo falla, el original queda intacto y se informa.
- En procesos masivos (muchos layouts, muchos archivos, sincronizaciones), **primero se muestra el plan** (qué se va a hacer, cuántos objetos, avisos) y se pide confirmación `[Si/No] <Si>`.
- Se omiten objetos en capas bloqueadas, o se desbloquean y se vuelven a bloquear; se informa en ambos casos.
- Los procesos sobre DWG de proyecto trabajan sobre copias (`*_MTR.dwg` y similares) cuando el proceso lo exige; nunca se guarda encima del original sin que el usuario lo pida.
- Lo que la herramienta guarda en el DWG se documenta en el README (sección *Datos en el DWG*), y el DWG debe abrirse con normalidad sin la herramienta instalada.

### 4.3 Mensajes

- Al cargar: `"<Nombre> <versión> cargado. <CMD> hace X · <CMDAYUDA> lista los comandos"`.
- Al terminar: una línea de resumen con números, por ejemplo `7 layouts, 31 bloques insertados, 2 avisos`.
- Avisos agrupados al final, no mezclados entre las preguntas.
- Procesos largos o por lote: escribir un log `<dibujo>_<Herramienta>.log` junto al DWG.
- Mensajes en español y sin tildes dentro de los `.lsp` (ver 7.1); en C# se permiten tildes.

### 4.4 Configuración

- Valores por defecto al inicio del `.lsp` (bloque `CONFIGURACION`) o en `Config.cs`, cada uno con un comentario.
- La configuración del usuario se guarda **en el dibujo** (`vlax-ldata` o diccionario del NOD) cuando depende del proyecto, o en `%APPDATA%\<Herramienta>` cuando es personal.
- El comando recuerda la última opción y la ofrece por defecto (`<Cortar>`).
- La configuración se puede cambiar desde la línea de comandos (opción `Configurar` o comando `<PFX>CFG` / `-<PFX>CFG`).

---

## 5. Estilo de interacción, accesibilidad y funcionalidad habitual

Lo que el usuario pide de forma recurrente. Se aplica por defecto sin esperar a que lo pida.

### 5.1 Línea de comandos

- Opciones con `initget` + `getkword` en español y con mayúscula inicial: `[Cortar/Unir/Separar] <Cortar>`. Enter acepta el valor por defecto.
- Si ya hay objetos seleccionados (selección implícita), se usan; si no, se pide designar. Enter sin designar = todo el espacio actual, cuando tiene sentido.
- Rangos y listas tolerantes: `1,3,5-8`; separadores `,` `;` espacio.
- Todo lo que hace un botón de una paleta o diálogo existe también como comando, para usarlo en macros, scripts y la RuedaCAD.
- Con `FILEDIA` = 0 los comandos con archivo piden la ruta en la línea de comandos (scripts y lotes).
- Comando de ayuda `<PFX>AYUDA` o `<PFX>HELP` y, en herramientas complejas, de diagnóstico `<PFX>DIAG` que explique por qué algo no funcionó.

### 5.2 Entrada de datos (tablas)

- Leer **.xlsx/.xlsm directamente del archivo, sin Excel instalado**; `.xls` por Excel COM; `.csv`/`.txt` con `;`, `,` o tabulación; y **portapapeles** (celdas copiadas de Excel).
- Reconocer columnas por el encabezado y, si no hay, por posición.
- Leer UTF-8 y ANSI (el CSV de Excel en Windows): las tildes y la ñ se conservan.
- Ignorar filas vacías y las que empiezan con `#`. Avisar de duplicados, faltantes y valores no válidos sin detener el proceso.
- Incluir una plantilla de ejemplo (`plantilla_*.csv`) en la carpeta de la herramienta.

### 5.3 Interfaces (paletas y diálogos .NET)

- **Paleta acoplable** (`PaletteSet`) cuando la herramienta se usa durante toda la sesión; diálogo modal cuando es de un solo uso.
- **Tema claro y oscuro**: seguir `COLORTHEME` de AutoCAD y actualizar al cambiarlo.
- Barra de búsqueda en cada lista, con la sintaxis común: texto contenido, comodines `*` y `?`, varios términos con `,`, negación con `!`, exacto con `=`; sin distinguir mayúsculas ni tildes.
- Teclado completo: Enter aplica, Esc limpia o cierra, Ctrl+A selecciona todo, Espacio alterna casillas, Mayús/Ctrl+clic para selección múltiple, clic derecho con acciones sobre lo seleccionado.
- Conteos y resultados **en vivo** (`Resultado: X de N objetos`).
- Información sobre herramientas (tooltip) en botones y elementos con datos ocultos (fechas, descripción).
- Estados con color y además con texto o icono (no solo color): To Do rojo, Process naranja, Complete verde.
- Doble clic en un elemento de la lista selecciona el objeto y encuadra la vista en él.
- Recordar posición y tamaño de la ventana.
- Colorear o resaltar objetos sin modificarlos (`DrawableOverrule`, resaltado temporal), de modo que al desactivar no quede nada en el DWG.

### 5.4 Resultados y salida

- Exportar a CSV o Excel cuando la herramienta produce datos (informes, metrados).
- Al exportar imágenes o tablas, un solo formato elegido se mantiene en todo el flujo.
- Las tareas lentas y que no tocan el dibujo (conversión, envío a Excel) pueden seguir en segundo plano para liberar AutoCAD.

---

## 6. Compatibilidad y versiones

| Producto | Versión | .NET | `AutoCAD.NET` (NuGet) |
|---|---|---|---|
| AutoCAD / Civil 3D 2026 | R25.1 | `net8.0-windows` | 25.1.0 |
| AutoCAD / Civil 3D 2027 | R26.0 | `net10.0-windows` | 26.0.0 |
| AutoCAD 2025 (opcional) | R25.0 | `net8.0-windows` | 25.0.1 |
| AutoCAD 2024 (solo si se pide) | R24.3 | `net48` | 24.3.0 |

- **Obligatorio**: 2026 y 2027. 2025 se compila si no cuesta nada extra (mismo .NET que 2026).
- Una sola base de código con `AcadVersion` como propiedad de MSBuild y `<Choose>` por versión (ver la plantilla).
- AutoCAD LT no carga LISP con VLA ni plugins .NET: no se considera.
- Objetos y propiedades de Civil 3D (alineaciones, superficies, estilos) por **reflexión** o con comprobación de que la API está cargada, para que la herramienta funcione en AutoCAD sin Civil 3D.
- LISP: usar `vl-load-com` y funciones `vla-*`/`vlax-*`; no depender de `acet-*` (Express Tools) salvo que se diga en `@requiere`.

---

## 7. Codificación

### 7.1 AutoLISP

- `(vl-load-com)` al inicio y la versión en `*PFX:VERSION*`.
- Variables locales declaradas en cada `defun` (`/ a b c`). Sin variables globales sueltas fuera del prefijo.
- Comentarios y mensajes **sin tildes ni ñ** dentro del `.lsp`, para no depender de la codificación del archivo ni de `LISPSYS`. Si hace falta escribir texto con tildes en el dibujo, usar códigos `\U+00F3` en MText.
- Envolver llamadas a ActiveX que pueden fallar con `vl-catch-all-apply`.
- Objetos temporales registrados en una lista (`PFX:tmp`) y borrados siempre al final y en `*error*`.
- Funciones pequeñas y con nombre que diga qué hacen; secciones separadas con `;;; ---------------- SECCION ----------------`.
- No usar `command` dentro de bucles grandes si existe la alternativa VLA (es lento y depende de las variables del usuario).
- Recordar: los símbolos no distinguen mayúsculas (`iT` = `it`) y en `wcmatch` `~` significa NO.

### 7.2 C# (.NET)

- `LangVersion latest`, `Nullable disable`, `ImplicitUsings disable`, `PlatformTarget x64`.
- `[assembly: ExtensionApplication]` y `[assembly: CommandClass]` en `Plugin.cs`; todos los comandos en `Comandos.cs`.
- Archivos separados por responsabilidad: `Plugin.cs` (arranque), `Comandos.cs`, `Modelo.cs`/`Datos.cs` (lógica sin interfaz, que se puede probar fuera de AutoCAD), `Config.cs`, `Dialogo.cs`/`Paleta.cs`, `Tema.cs`.
- Siempre `using (var tr = db.TransactionManager.StartTransaction())` y `tr.Commit()`; abrir para escritura solo lo que se modifica.
- Para modificar el dibujo desde una paleta o un evento: `DocumentLock` o, mejor, enviar el comando (`SendStringToExecute`), así queda en el historial de deshacer.
- Nada de acceso a la base de datos desde hilos secundarios.
- Interfaz en WinForms o WPF (XAML en código, como `PaletaXaml.cs`); textos en español.

### 7.3 PowerShell y otros

- `$ErrorActionPreference = 'Stop'`, mensajes en español, `try/catch` con mensaje en rojo y `Read-Host` al final en los instaladores.
- Los `.bat` solo llaman al `.ps1` con `-ExecutionPolicy Bypass`.
- Sin rutas absolutas del PC del usuario dentro del código; si hacen falta (plantillas de proyecto), van en la configuración y se documentan.

---

## 8. Documentación de cada herramienta (README obligatorio)

Usar [plantillas/README_HERRAMIENTA.md](plantillas/README_HERRAMIENTA.md). Secciones, en este orden (las que no apliquen se omiten):

1. **Título**: `# Nombre vX.Y: qué hace en una línea`
2. **Qué hace**: 2 a 5 líneas, con el resultado que ve el usuario.
3. **Requisitos** (solo plugins o si depende de algo).
4. **Instalación / carga**.
5. **Uso**: pasos numerados.
6. **Comandos**: tabla `Comando | Qué hace`.
7. **Configuración**: tabla `Opción | Por defecto | Notas`.
8. **Casos especiales (decisiones tomadas)**: tabla `Caso | Qué hace`. Aquí queda lo que se decidió con el usuario, para no volver a preguntarlo.
9. **Datos en el DWG**: dónde y cómo se guardan; cómo verlos sin la herramienta.
10. **Pruebas**: fecha, producto y versión, qué se probó, **qué no se probó**.
11. **Limitaciones**.
12. **Archivos**: tabla `Archivo | Contenido` (plugins y herramientas con varios archivos).
13. **Historial**: una línea por versión.

Estilo: frases cortas, en segunda persona o impersonal, tablas para listas de opciones, comandos en `código`, sin relleno. Las rutas de archivos de proyectos del usuario no se publican.

---

## 9. Manifiesto `herramientas.json`

Una entrada por herramienta. Campos:

| Campo | Tipo | Descripción |
|---|---|---|
| `id` | texto | Nombre de la herramienta (= carpeta). |
| `tipo` | `lisp` · `plugin-net` · `complemento-excel` · `script` · `coleccion` · `documento` | `complemento-excel`: complemento `.xll` (Excel-DNA) que trabaja con AutoCAD; en `comandos` van sus macros y funciones de hoja. |
| `ruta` | texto | Carpeta relativa a la raíz del repositorio. |
| `version` | texto | La misma que en la cabecera / `Plugin.Version`. |
| `estado` | `estable` · `beta` · `sin-probar` · `legado` | `estable` = probado en AutoCAD; `beta` = probado en parte; `sin-probar` = no se abrió en AutoCAD; `legado` = se conserva, no se mantiene. |
| `prefijo` | texto | Prefijo único (sección 2). |
| `comandos` | lista | Comandos que registra. |
| `proposito` | texto | Una frase. |
| `archivos` | lista | Archivos principales (no todos). |
| `requiere` | lista | Otras herramientas, Excel, Civil 3D, MCP… |
| `datos_dwg` | texto | Qué guarda en el dibujo, o `null`. |
| `acad` | lista | Versiones compatibles. |
| `probado` | texto | Última prueba: producto y fecha. |
| `docs` | lista | Documentos de directivas o normas relacionados. |

---

## 10. Pruebas

- **LISP con el servidor AutoCAD-MCP**: crear un documento nuevo (`vla-Add` en `Documents` + `vla-Activate`), armar los datos de prueba allí, ejecutar, verificar por coordenadas y conteos (no por capturas, que pueden quedar desactualizadas) y cerrar el documento de prueba. **Nunca** se crean objetos de prueba en el DWG del usuario.
- **Cargar el LISP** nuevo o modificado en el AutoCAD abierto del usuario siempre que sea posible, para que quede listo para usar (indicado por Emmanuel Jurado, 2026-12-30). Cargar solo define comandos; las pruebas siguen haciéndose en un dibujo nuevo. Si `SECURELOAD` bloquea la carga, avisar antes para que el usuario acepte el aviso de seguridad.
- Antes de usar una herramienta riesgosa o nueva por MCP, comprobar que **todos** los documentos abiertos estén guardados: un cierre inesperado de AutoCAD los pierde todos.
- **Plugins**: un proyecto `tests/Pruebas` con la lógica que no depende de AutoCAD (lectura de listas, búsqueda, filtros, diseño de la interfaz) que `Compilar.ps1` ejecuta siempre.
- Lo que no se pudo probar (diálogos interactivos, otra versión de AutoCAD) se escribe en el README.
- Cuando el usuario prueba y encuentra un error, se corrige y se anota el caso en *Casos especiales* o *Pruebas*.

---

## 11. Al terminar una herramienta o un cambio (lista de control)

- [ ] Cabecera con versión y fecha actualizadas.
- [ ] `README.md` completo, con *Pruebas* y *Casos especiales* al día.
- [ ] Entrada en `herramientas.json` e `INDEX.md`.
- [ ] Mensaje de carga y comando de ayuda con la lista de comandos.
- [ ] Un solo `U` deshace; Esc no deja temporales ni variables cambiadas.
- [ ] Probado en un dibujo nuevo (o anotado por qué no).
- [ ] Sin rutas personales, datos de clientes ni archivos de prueba en el commit.
- [ ] **Revisión de directivas**: ¿surgió una regla, preferencia o error que debería quedar aquí o en la skill `SKILL/coad-nueva-herramienta`? Si es así, proponerla al usuario y, si la aprueba, agregarla con la fecha.

---

## 12. Historial de este documento

| Versión | Fecha | Cambio |
|---|---|---|
| 1.0 | 2026-12-11 | Primera versión, deducida del repositorio. |
| 1.1 | 2026-12-29 | Terminología nueva en inglés (sección 2); los textos siguen en español. |
| 1.2 | 2026-12-30 | Cargar en AutoCAD cada LISP nuevo o modificado siempre que sea posible (sección 10). |
