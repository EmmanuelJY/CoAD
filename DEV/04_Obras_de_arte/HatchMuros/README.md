# HatchMuros v1.6: sombreado de corte y relleno de muros en secciones transversales

## Qué hace

Trabaja sobre secciones transversales de Civil 3D ya convertidas en líneas. En cada sección reconoce el muro, el límite de corte, la etiqueta y las cotas; los pasa a capas de metrado; prolonga el corte hasta el fondo del pavimento; sombrea el corte y el relleno; colorea cada marco según el resultado, y escribe un CSV con las áreas.

## Requisitos

- AutoCAD 2026 o 2027, o Civil 3D 2026 o 2027. Las secciones deben ser `LINE`, `MTEXT`, `INSERT` y `LWPOLYLINE`, no objetos de Civil 3D.
- Escala 1:1 en horizontal y vertical.

## Instalación

`APPLOAD` → `HatchMuros.lsp`. Debe aparecer `HatchMuros v1.6 ... cargado`.

## Uso

1. Guarda una copia del DWG.
2. `HMUPREP`, `HMUCAPAS`, `HMUEXT`, `HMUHATCH`, `HMUMARCA` y `HMUREP`, en ese orden. Prueba primero con una sola progresiva.
   Cuando ya confíes en el resultado, `HMUTODO` hace los seis pasos seguidos.
3. Cada paso se deshace con un solo `U`.

## Comandos

| Comando | Qué hace |
|---|---|
| `HMU` | Menú con los seis pasos. |
| `HMUPREP` | Oculta las capas de rejilla, eje y textos de cota, y une las cuatro líneas de cada marco. |
| `HMUCAPAS` | Reconoce los elementos y los mueve a sus capas. Anota cada cambio en un CSV. |
| `HMUEXT` | Prolonga el talud del lado de la vía hasta el fondo del pavimento y traza la vertical común entre dos muros. |
| `HMUHATCH` | Crea los sombreados. Si se repite, reemplaza solo los suyos. |
| `HMUMARCA` | Colorea los marcos, anota el lado del muro y los avisos, y dibuja la leyenda. |
| `HMUREP` | Escribe tres CSV: el reporte completo, una fila por muro, y el metrado, solo con los muros que cuentan y sus totales de comprobación, y el resumen por muro (progresivas, secciones, tipos, alturas y suma de áreas de control, que no es volumen). Todos llevan corredor y número de muro, y se ordenan por muro y progresiva. No sobrescribe reportes anteriores. |
| `HMUTODO` | Los seis pasos seguidos sobre todas las secciones, con un solo análisis. |
| `HMUREV` | Devuelve capas (con el CSV de `HMUCAPAS`), taludes y marcos a su estado original, y borra lo creado por HMU. |
| `HMUAYUDA` | Lista los comandos. |

Todos, salvo `HMUPREP`, `HMUTODO` y `HMUREV`, piden una progresiva o el handle del marco; Intro procesa todas. Si una progresiva se repite en dos alineamientos, usa el handle.

## Capas

`<muro>` es `05-` más el tipo leído en la etiqueta (`05-MCA`, `05-MSR`).

| Capa | Contenido |
|---|---|
| `<muro>` | Trazo del muro: pantalla, zapata, solado y bloque bajo el solado |
| `<muro>-LEXC` | Límite de corte: fondo, taludes y vertical común |
| `<muro>-EXC` | Sombreado de corte |
| `<muro>-RELL` | Sombreado de relleno dentro de la excavación |
| `<muro>-RTN` | Relleno del muro sobre el terreno natural |
| `<muro>-MEJ` | Sombreado del mejoramiento de suelo bajo el solado |
| `90-REP-MURO` | Muro opuesto repetido: no se mide |
| `90-OBS-MURO` | Lado del muro, avisos y leyenda |
| `90-ETQ-MURO`, `90-COT-MURO` | Etiqueta con flecha; cotas de corona y cimentación |

`LEXC` y `RTN` todavía no están en el catálogo de `NomCapas`.

## Definición de las áreas

| Área | Contorno |
|---|---|
| Corte | Entre el límite de corte y el terreno natural. Del lado de la vía llega solo hasta el fondo del pavimento o de su mejoramiento |
| Relleno bajo el terreno | Lo anterior, menos el muro y el mejoramiento bajo el solado. Del lado de la vía no entra en el pavimento |
| Relleno sobre el terreno | Solo del lado de la vía: del terreno al fondo del pavimento o vereda, entre la cara del muro y el talud. En cada punto manda la línea más baja dibujada: el mejoramiento del pavimento limita solo donde existe, no se prolonga |

El talud de acabado al frente del muro es un rezago de la sección de la vía: no delimita ningún área.

El corte y el relleno en excavación ocupan la misma zona: se dibujan uno sobre otro a propósito. Los dos rellenos no se superponen.

## Cierre del corte del lado de la vía

| Cierre en el CSV | Cuándo |
|---|---|
| `TALUD` | El talud se prolonga con su misma pendiente hasta el fondo del pavimento |
| `VERTICAL` | Los taludes de dos muros se cortan bajo el pavimento: ambos terminan en la intersección y una sola vertical sube al fondo del pavimento |
| `BAJO TERRENO` | El fondo del pavimento queda bajo el terreno en el borde del corte: el talud se recorta en ese fondo. El relleno cubre también la parte donde el terreno baja del pavimento, hasta la cara del muro |
| `SIN PAVIMENTO` | El talud no encuentra pavimento: no se cierra |

## Colores de los marcos

| Color | Significado |
|---|---|
| Verde | Completa, sin avisos |
| Amarillo | Procesada con un supuesto o aviso por revisar |
| Rojo | Con muro, no se pudo procesar |
| Gris | Sin muro |

## Configuración

Al inicio del `.lsp`: capas de origen, capas que se ocultan, límites del tamaño del marco (ancho de 20 a 120 y alto de 4 a 100), colores que distinguen cada elemento y nombres de los bloques de nivel y flecha. Se ajustan si el estilo de las secciones cambia.

## Casos especiales (decisiones tomadas)

| Caso | Qué hace |
|---|---|
| Sección sin etiqueta de muro | Se lista en el reporte, sin áreas. Si tiene cotas de corona y cimentación, el marco va en rojo: hay muro, pero falta su tipo y altura. |
| Sección repetida (misma progresiva, muro y cotas en dos marcos) | Se mide una sola vez. El otro marco va como `REPETIDO`, en amarillo. |
| Mismo número de muro en dos filas de secciones | La segunda fila lleva `(2)` y ambas un aviso. No se renumera: compáralo con las notas de inicio y fin de la planta. |
| Dos líneas que podrían ser el terreno | El terreno se reconoce por su forma: llega al borde del marco y no comparte vértices con el trazo de la vía. Si queda una segunda línea, no se usa y se avisa. |
| Terreno a la altura del fondo de excavación o más abajo | No hay talud que suba hasta el terreno: marco rojo, sin áreas. |
| Talud de corte de menos de 0.20 m de alto | Se mide si su extremo llega al terreno (tolerancia 0.01 m), mide más de 0.01 m de alto y no hay otro talud en ese lado. Si no llega al terreno, no se acepta: marco rojo. Los límites son `*HMU:TALUD*` y `*HMU:TALUD-C*`. |
| Muro recortado por el borde de la sección | No se fuerza: se avisa y no se sombrea. |
| Muro opuesto sin etiqueta | Se busca su marco en la misma progresiva (tolerancia 1 m). Si existe, va como `REPETIDO` a `90-REP-MURO`; si ese marco no se pudo procesar, se mide aquí. |
| Muro opuesto que falta en un marco | Se usa el talud del marco par para saber si los cortes se cruzan. |
| Corredor y número de muro | Se leen de la etiqueta `...MUxx CORR-xx` más cercana en vertical a la fila de secciones. Un muro medido en el marco del lado contrario lleva su propio número. Sin etiqueta: `SIN EJE` y un aviso. El patrón se cambia en `*HMU:EJE*`. |
| Lado del muro | Vía a la izquierda del muro = lado derecho. Supone la sección vista hacia progresivas crecientes: **verifícalo en planta** en cada proyecto. |
| Bloque bajo el solado | Es mejoramiento de suelo. Tiene capa y área propias; su excavación va dentro del corte. No es relleno ni genera aviso. |
| Puntos de marca del corredor | Se quedan en su capa, porque su color depende de ella. |
| Capa bloqueada | No se mueve el objeto y se avisa. |
| H distinta de corona menos cimentación (más de 0.05) | Se avisa en el reporte. |

## Datos en el DWG

Xdata `COAD_HMU` en lo que crea la rutina, en los taludes extendidos (extremo original) y en los marcos (color y ancho originales). El DWG se abre con normalidad sin la herramienta. Los CSV quedan junto al DWG. Si el DWG termina en `_HMU`, el nombre del CSV no repite ese sufijo.

## Pruebas

Probado el 2026-12-21 en **AutoCAD 2027**, en un dibujo de trabajo con respaldo previo:

- 112 secciones: 88 de las 89 que tienen etiqueta de muro, reconocidas y sombreadas. La otra está recortada.
- Áreas y extremos de los 88 muros comprobados con un cálculo independiente; diferencia máxima 0.005 m².
- `HMUREV` devuelve la geometría y las capas originales, y se deshace con un solo `U`.

Probado el 2026-12-22 con `accoreconsole` de **AutoCAD 2027**, en otros 14 dibujos (2870 marcos, 2041 filas de muro con áreas):

- `HMUPREP`: une todos los marcos. En el dibujo de la primera prueba da los mismos 112 marcos y oculta las mismas capas que a mano.
- Un cálculo independiente repite las áreas de 2018 filas; la diferencia máxima es 0.01 m², salvo una de 0.018 m². Las otras 22 no las puede leer ese cálculo: 17 se revisaron en imagen y 5 son muros opuestos que ya se miden en su propio marco.
- El primer dibujo da las mismas áreas que con la v1.4.
- `HMUREV`, en uno de los 14: capas y geometría vuelven a su estado original; los marcos siguen unidos.

Probado el 2026-12-22 con la v1.6, también con `accoreconsole` de AutoCAD 2027, en los 15 dibujos anteriores (3050 filas de reporte):

- Se miden 9 secciones que la v1.5 dejaba en rojo por tener un talud de menos de 0.20 m. Un cálculo independiente da las mismas áreas.
- Las otras 3041 filas no cambian.

No probado todavía: las v1.5 y v1.6 en la ventana de AutoCAD, los mensajes interactivos de los comandos y Civil 3D 2026.

## Limitaciones

- Al repetir `HMUMARCA` en una sola sección, la leyenda no se vuelve a contar. Se actualiza al procesar todas.
- Reconoce por color, capa y geometría: otro estilo de sección exige ajustar la configuración.
- El corte sobre el fondo del pavimento se omite porque ya se mide en explanaciones. El reporte da el área omitida en su propia columna.

## Archivos

| Archivo | Contenido |
|---|---|
| `HatchMuros.lsp` | Rutina completa |

## Historial

| Versión | Fecha | Cambio |
|---|---|---|
| 1.6 | 2026-12-22 | Mide las secciones con un talud de corte de menos de 0.20 m, si llega al terreno. |
| 1.5 | 2026-12-22 | Marcos de cualquier tamaño y terreno reconocido por su forma, para usarla en otros dibujos. Secciones y rótulos repetidos. Aviso de muro con cotas y sin etiqueta. `HMUTODO`. Funciona sin ActiveX (`accoreconsole`). |
| 1.4 | 2026-12-22 | Corredor y número de muro en los reportes. CSV de resumen por muro. |
| 1.3 | 2026-12-22 | El corte sobre el fondo del pavimento se omite: es de explanaciones. CSV de metrado. |
| 1.2 | 2026-12-22 | Relleno hasta el pavimento cuando este queda bajo el terreno. El bloque bajo el solado es mejoramiento, con capa y área propias. Columna con el corte sobre el fondo del pavimento. |
| 1.1 | 2026-12-21 | Corte hasta el fondo del pavimento, vertical común, muro opuesto, lado, marcos por color. El talud del frente deja de medirse. |
| 1.0 | 2026-12-21 | Primera versión. |
