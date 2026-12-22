# PrepMetradoAlc v1.1: prepara y dibuja el metrado de corte y relleno en secciones de alcantarillas

## Qué hace

Crea las capas de las 12 áreas de la directiva [501.E y 502.A](../../../Documentation/metrados/DIRECTIVAS_REVISION_METRADOS_501E_502A_CORTE_RELLENO_ALCANTARILLAS.md), con el estilo de texto, el bloque de rótulo y los estados de capas. Luego dibuja en cada sección el fondo y el techo de excavación, los límites de zona y las observaciones, a partir de un archivo de datos. Con un segundo archivo dibuja las áreas cerradas de las 12 zonas, sus rótulos y un recuadro de estado por sección (`CONFORME`, `REVISAR`, `ERROR`). No cambia lo que ya existe.

## Uso

1. `APPLOAD` → `PrepMetradoAlc.lsp`.
2. `PMA` y elige el archivo de datos. Sin datos, usa `PMACAPAS`.
3. La rutina dice cuántas secciones coinciden con los datos y pide confirmación. Las que cambiaron se omiten.
4. `PMAMETRADO` y elige el archivo del metrado.
5. `PMACONTROL` vuelve a medir las áreas y lista las que no coinciden con su rótulo. Úsalo también después de editar un recinto a mano.

## Comandos

| Comando | Qué hace |
|---|---|
| `PMA` | `PMACAPAS` y después `PMADIBUJA` |
| `PMACAPAS` | Capas, estilo, bloque y estados de capas |
| `PMADIBUJA` | Líneas base y observaciones desde el archivo de datos |
| `PMAMETRADO` | Áreas, rótulos y recuadros de estado desde el archivo del metrado |
| `PMACONTROL` | Compara el área de cada recinto con su rótulo (0.02 m²) |
| `PMABORRAMET` | Borra solo las áreas, rótulos y recuadros |
| `PMABORRA` | Borra todos los objetos creados por la rutina |
| `PMAINFO` | Conteo de esos objetos por capa |
| `PMAAYUDA` | Lista de comandos |

## Capas

| Capa | Contenido |
|---|---|
| `05-ATMC-…` y `05-AMC-…` | Tubería metálica y marco de concreto |
| `…-ENC-01_ENC_ENT`, `…-ENC-07_ENC_SAL` | Encauzamientos (208.C) |
| `…-EXC-02_EMB_ENT` a `…-EXC-06_EMB_SAL` | Corte (501.E) |
| `…-RELL-08_EMB_ENT` a `…-RELL-12_EMB_SAL` | Relleno (502.A) |
| `00-BINF`, `00-BSUP`, `00-MTR` | Fondo, techo y límites de zona |
| `90-ETQ`, `90-CMET`, `95-OBS-ABIERTA` | Rótulos, cuadros y observaciones |
| `95-EMET-CONF`, `95-EMET-REV`, `95-EMET-ERR` | Recuadros de estado |

Las capas nuevas no se imprimen. Si una capa ya existe, se respeta como está.

## Archivo de datos

Texto con `;`, una fila por elemento. Ejemplo en `plantilla_datos.txt`.

| Fila | Campos |
|---|---|
| `C` | alcantarilla; punto del título; primer vértice de `DATOS`; primer vértice y número de vértices del terreno; lo mismo de la subrasante |
| `P` | alcantarilla; capa; etiqueta; vértices `x,y` separados por espacio |
| `T` | alcantarilla; capa; punto; texto; etiqueta (opcional) |
| `A` | alcantarilla; capa; etiqueta; vértices del recinto cerrado; ancho de línea |
| `B` | alcantarilla; etiqueta; punto; `A04=22.72`; partida; ancho de excavación |
| `E` | alcantarilla; capa; punto; altura; texto de una línea |

En el archivo del metrado las etiquetas empiezan con `MET-` (`MET-A04`, `MET-ESTADO`, `MET-OBS`) y también va la fila `C` de cada sección. Ejemplo en `plantilla_metrado.txt`.

## Casos especiales (decisiones tomadas)

| Caso | Qué hace |
|---|---|
| Sección distinta a los datos (tolerancia 0.002 m) | La omite y la informa |
| Ya hay objetos de la rutina | No dibuja de nuevo: primero `PMABORRA` |
| Fondo del centro | 0.10 m bajo la base; en muros en voladizo se corta en su excavación y en suelo reforzado se omite el tramo |

## Datos en el DWG

XDATA `PMA` en cada objeto: número de alcantarilla y etiqueta (`FONDO`, `TECHO`, `LIMITE`, `OBS`, `MET-A01`…).

## Pruebas

- 2026-12-22, Civil 3D 2026: funciones probadas en una copia (AUDIT sin errores) y en un dibujo de 328 secciones: 30 capas y 3074 objetos, sin cambios en lo existente.
- 2026-12-22, v1.1: en un dibujo vacío, AUDIT sin errores. En el de 328 secciones: 7600 objetos, un solo `U` los quita todos y las 2906 áreas medidas coinciden con sus rótulos (diferencia máxima 0.011 m²).
- **Sin probar:** los comandos interactivos (`PMA`, `PMAMETRADO`, `PMACONTROL`) y los que borran.

## Limitaciones

- La rutina no genera el archivo de datos: hay que calcularlo fuera de AutoCAD.
- Usa los nombres de capa y bloque definidos en `CONFIGURACION`.

## Historial

- 1.1 (2026-12-22): áreas cerradas, rótulos, recuadros de estado y control de áreas. Corrige `PMADIBUJA`, que en la 1.0 no dibujaba nada por un choque de nombres de variables dentro de `PMA:con-undo`.
- 1.0 (2026-12-22): primera versión.
