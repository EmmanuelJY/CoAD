# VinculosMetradoExcel v0.1: el metrado vinculado con AutoCAD desde el propio Excel

## Qué hace

Complemento de Excel que trabaja en los dos sentidos con AutoCAD o Civil 3D. Al elegir una celda del metrado, un panel lateral muestra:

- su partida y el avance;
- los objetos del dibujo de donde sale el dato (doble clic y AutoCAD los selecciona);
- la regla por criterio;
- la fórmula, con explicación de cada referencia;
- una nota propia.

Desde AutoCAD, la cinta salta a la celda que usa lo seleccionado o agrega objetos a la celda activa. Las reglas, el avance y las notas quedan **dentro del libro**.

Es un proyecto aparte de [VinculosMetrado](../VinculosMetrado/README.md), con el que comparte el núcleo (lector de partidas, reglas, medición) y el conector de AutoCAD. La aplicación VMT sigue sirviendo para trabajar fuera de Excel.

## Requisitos

- Excel de 64 bits (Microsoft 365, 2019 o 2021) y el runtime de escritorio de .NET 8 (x64).
- Para medir y navegar: AutoCAD o Civil 3D 2025, 2026 o 2027 con el conector de VinculosMetrado instalado (su `Instalar.bat`).

## Instalación

1. Ejecuta `Compilar.ps1`. Deja `dist\VinculosMetradoExcel.xll`.
2. Con Excel cerrado, doble clic en `Instalar.bat`. Copia el `.xll` a `%APPDATA%\Microsoft\AddIns` y lo registra para el usuario, sin permisos de administrador.
3. Abre Excel: aparece la pestaña **Metrados**.

Para probar sin instalar: Excel → Archivo → Abrir → `build\bin\publish\VinculosMetradoExcel64-packed.xll` → Habilitar.

## Uso

1. Abre el metrado y pulsa **Analizar hoja**. Si junto al Excel existe un `<libro>.vmt.json` de la aplicación VMT, sus reglas se importan al libro.
2. Abre AutoCAD con el dibujo y pulsa **Conectar AutoCAD**. Se conecta solo si ya estaba abierto.
3. Elige una celda. El panel se actualiza y, si la celda tiene regla, la mide en el dibujo.
4. En **Objetos vinculados**:
   - doble clic en un objeto: se selecciona y encuadra en AutoCAD;
   - **Designar en AutoCAD…**: eliges los objetos fuente a mano y sus marcas (handles) se guardan en la celda;
   - Supr: quita los objetos elegidos a mano.
5. **Proponer partida** y **Medir partida** trabajan con la partida donde está el cursor.
6. **Escribir confirmadas** cambia el Excel, previa confirmación. Antes de la primera escritura copia el archivo a `_RESPALDO_antes_vinculos_AAAAMMDD` y verifica la copia con su hash.

### Panel lateral (secciones desplegables)

| Sección | Contenido |
|---|---|
| Cabecera | Celda, partida, elemento, columna y unidad; valor del Excel y valor medido; estado (OK, Difiere, Propuesta, Sin objetos). Si la fórmula tiene varios números, se elige cuál vincular. |
| Partida y avance | Datos de la partida, cuántos tienen regla, cuántos están confirmados y cuántos coinciden con el dibujo. Estado de avance (Pendiente, En proceso, Completa, Revisada) y lista de todas las partidas de la hoja (doble clic para ir). |
| Objetos vinculados | Handle, objeto, capa, medida y origen (criterio o a mano). Doble clic: ir en AutoCAD. Menú: copiar handles, quitar. |
| Criterio de la regla | Capas, clases DXF (DIMENSION, MULTILEADER, INSERT…), filtro por propiedad, bloques, texto cercano, medida, factor y propiedad. Guardar propuesta / Confirmar / Quitar. |
| Fórmula con asistencia | Editor de la fórmula en el idioma de Excel. Sugiere funciones mientras escribes (Tab o Enter) y muestra su sintaxis. Cada referencia muestra su valor, qué dato es (columna y unidad), si está vinculada y avisos: celda vacía, texto, error, otra partida, difiere del dibujo, `#REF!`. Botones rápidos: SUMA, PROMEDIO, REDONDEAR, × n y = medido. |
| Nota de VMT | Texto libre por celda, guardado en el libro. No se ve en la hoja. |

## Cinta de Excel (pestaña Metrados)

| Botón | Qué hace |
|---|---|
| Panel VMT | Muestra u oculta el panel. |
| Analizar hoja | Detecta partidas y columnas de medida. |
| Conectar AutoCAD | Busca AutoCAD / Civil 3D con el conector (puertos 7797, 7796 y 7795). |
| Proponer partida | Propone reglas por criterio para las celdas sin regla. |
| Medir partida / Medir hoja | Mide en el dibujo las celdas con regla. |
| Escribir confirmadas | Escribe los valores medidos de las reglas confirmadas, con respaldo. |
| Informe CSV | Celda, regla, valor medido y estado, junto al libro. |
| Ir a objetos | Selecciona en AutoCAD los objetos de la celda activa. |
| Celdas de la selección | Toma lo seleccionado en AutoCAD y salta a la celda que lo usa. |
| Modo nocturno, Resaltar en AutoCAD, Encuadrar al elegir | Opciones. Se guardan en `%APPDATA%\VinculosMetrado\excel.json`. |

## Comandos

| Comando | Dónde | Qué hace |
|---|---|---|
| `VMTCELDAS` | AutoCAD (cinta CoAD) | Envía lo seleccionado. Excel salta a la celda que lo usa. |
| `VMTAGREGAR` | AutoCAD (cinta CoAD) | Agrega lo seleccionado a la celda activa de Excel como objetos elegidos a mano. |
| `VMX.PANEL`, `VMX.ANALIZAR`, `VMX.IR`, `VMX.MEDIR`, `VMX.TEMA` | Excel (Alt+F8) | Macros que se pueden asignar a un atajo de teclado. |
| `VMX.CAPTURA` | Excel (Alt+F8) | Guarda una imagen del panel completo en `%TEMP%\VMX_panel.png`, para soporte. |
| `=VMT.MEDIDO(celda)` | Hoja | Valor medido en el dibujo. Da `#N/D` si la celda no se midió. |
| `=VMT.ESTADO(celda)` | Hoja | OK, Difiere, Propuesta, Sin objetos o Sin regla. |
| `=VMT.NOTA(celda)` | Hoja | Nota de VMT de la celda. |
| `=VMT.AVANCE(celda)` | Hoja | Avance de la partida a la que pertenece la celda. |

Los comandos de AutoCAD avisan a la aplicación VMT (puerto 7790) y al complemento (puerto 7791). Basta con que uno de los dos esté abierto.

## Casos especiales (decisiones tomadas)

| Caso | Qué hace |
|---|---|
| Libro sin datos de VMT y con `<libro>.vmt.json` al lado | Importa las reglas al libro. El `.vmt.json` no se modifica. |
| Hoja activa sin partidas | Analiza la última hoja analizada o la primera `M. …`. En otras hojas solo se usan la fórmula y la nota. |
| Filas insertadas después de crear reglas | Las reglas se reubican por su huella. Las que no encuentran celda se listan como aviso. |
| Número dentro de una fórmula (`=PROMEDIO(7.36;6.94)`) | Se vincula el número elegido, y al escribir se cambia solo ese número. |
| Objeto elegido a mano y además criterio | Se suman. Los elegidos a mano siempre cuentan. |
| Excel ocupado (editando una celda) | Las escrituras esperan a que Excel quede libre. |
| Puerto 7791 ocupado | El complemento funciona, pero los pedidos desde AutoCAD no llegan. La Ayuda lo avisa. |

## Datos en el libro

Las reglas, el avance y las notas se guardan como una parte XML personalizada del libro, con el espacio de nombres `urn:coad:vinculosmetrado:1`. Contiene un JSON con `Proyecto` (las mismas reglas que el `.vmt.json` de VMT), `Avance` y `Notas`.

- No se ve en las hojas ni altera fórmulas ni formato.
- Viaja con el `.xlsx` o el `.xlsm`.
- El libro se abre con normalidad sin el complemento.
- Para verla sin el complemento: renombra una copia a `.zip` y abre `customXml/itemN.xml`.

## Pruebas

Probado el 2026-12-16 en **Excel de Microsoft 365 (64 bits)**, con una copia de un metrado real en la carpeta temporal y AutoCAD 2027 abierto, conectado en solo lectura:

- La cinta **Metrados** carga y el panel abre.
- El análisis detecta las partidas e importa las 2 reglas del `.vmt.json`.
- El panel funciona en modo claro y nocturno.
- La fórmula `=+PROMEDIO(F53:F54)*H54` se explica con 2 referencias y sin avisos.
- `VMT.ESTADO` y `VMT.AVANCE` responden, y `VMT.MEDIDO` da `#N/D` sin medición.
- Al guardar, el libro contiene la parte XML con las reglas.
- Un `VMTAGREGAR` simulado en el puerto 7791 agrega 2 handles a F57, y un `VMTCELDAS` simulado salta a F57.

No probado todavía:

- los clics del usuario en el panel;
- el envío real desde la cinta de AutoCAD;
- la escritura en el Excel;
- Civil 3D.

## Limitaciones

- Solo Excel de 64 bits.
- Un AutoCAD conectado a la vez.
- El análisis lee una copia del libro (`SaveCopyAs`): en libros muy grandes tarda unos segundos.
- La sugerencia de funciones cubre las funciones habituales del metrado, no todo el catálogo de Excel.

## Archivos

| Archivo | Contenido |
|---|---|
| `src/Complemento.cs` | Arranque, eventos de Excel, acciones de la cinta y pedidos de AutoCAD. |
| `src/Cinta.cs` | Pestaña Metrados e iconos. |
| `src/PanelVmt.cs` | Panel lateral WPF dentro del panel de tareas de Excel. |
| `src/LibroVmt.cs` | Estado por libro: análisis, reglas, avance, notas, medición y escritura con respaldo. |
| `src/Almacen.cs` | Lectura y escritura de los datos de VMT dentro del libro. |
| `src/Formulas.cs` | Asistente de fórmulas: referencias, explicación, avisos y sugerencias. |
| `src/Funciones.cs` | Funciones de hoja `VMT.*` y macros `VMX.*`. |
| `src/Escucha.cs` | Recibe los pedidos de la cinta de AutoCAD (`http://localhost:7791/mcp`). |
| `src/Vmx.cs` | Preferencias, paneles por ventana y ayudas de hilo. |
| `Compilar.ps1`, `Instalar.bat`, `Desinstalar.bat` | Compilación e instalación por usuario. |

El núcleo se enlaza desde `../VinculosMetrado/src/Nucleo`, junto con `ClienteCad.cs` y `Tema.cs` de la aplicación VMT, sin copiar código.

## Historial

| Versión | Fecha | Cambio |
|---|---|---|
| 0.1.0 | 2026-12-16 | Primera versión: cinta, panel lateral, datos en el libro, asistente de fórmulas, funciones de hoja y enlace bilateral con AutoCAD. |
