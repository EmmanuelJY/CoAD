# PrepMetradoAlc v1.0: prepara un DWG de secciones de alcantarillas para metrar corte y relleno

## Qué hace

Crea las capas de las 12 áreas de la directiva [501.E y 502.A](../../../Documentation/metrados/DIRECTIVAS_REVISION_METRADOS_501E_502A_CORTE_RELLENO_ALCANTARILLAS.md), con el estilo de texto, el bloque de rótulo y los estados de capas. Luego dibuja en cada sección el fondo y el techo de excavación, los límites de zona y las observaciones, a partir de un archivo de datos. No mide áreas y no cambia lo que ya existe.

## Uso

1. `APPLOAD` → `PrepMetradoAlc.lsp`.
2. `PMA` y elige el archivo de datos. Sin datos, usa `PMACAPAS`.
3. La rutina dice cuántas secciones coinciden con los datos y pide confirmación. Las que cambiaron se omiten.

## Comandos

| Comando | Qué hace |
|---|---|
| `PMA` | `PMACAPAS` y después `PMADIBUJA` |
| `PMACAPAS` | Capas, estilo, bloque y estados de capas |
| `PMADIBUJA` | Líneas base y observaciones desde el archivo de datos |
| `PMABORRA` | Borra solo los objetos creados por la rutina |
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

Las capas nuevas no se imprimen. Si una capa ya existe, se respeta como está.

## Archivo de datos

Texto con `;`, una fila por elemento. Ejemplo en `plantilla_datos.txt`.

| Fila | Campos |
|---|---|
| `C` | alcantarilla; punto del título; primer vértice de `DATOS`; primer vértice y número de vértices del terreno; lo mismo de la subrasante |
| `P` | alcantarilla; capa; etiqueta; vértices `x,y` separados por espacio |
| `T` | alcantarilla; capa; punto; texto |

## Casos especiales (decisiones tomadas)

| Caso | Qué hace |
|---|---|
| Sección distinta a los datos (tolerancia 0.002 m) | La omite y la informa |
| Ya hay objetos de la rutina | No dibuja de nuevo: primero `PMABORRA` |
| Fondo del centro | 0.10 m bajo la base; en muros en voladizo se corta en su excavación y en suelo reforzado se omite el tramo |

## Datos en el DWG

XDATA `PMA` en cada objeto: número de alcantarilla y etiqueta (`FONDO`, `TECHO`, `LIMITE`, `OBS`…).

## Pruebas

- 2026-12-22, Civil 3D 2026: funciones probadas en una copia (AUDIT sin errores) y en un dibujo de 328 secciones: 30 capas y 3074 objetos, sin cambios en lo existente.
- **Sin probar:** los comandos interactivos, `PMABORRA` y que un solo `U` deshaga todo.

## Limitaciones

- La rutina no genera el archivo de datos: hay que calcularlo fuera de AutoCAD.
- Usa los nombres de capa y bloque definidos en `CONFIGURACION`.

## Historial

- 1.0 (2026-12-22): primera versión.
