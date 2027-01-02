# Directivas para revisar y actualizar metrados — Bloque 2 (Veredas, Asfalto, Muros New Jersey y Solados)

Partidas cubiertas:
- **1070.A ACABADOS DE VEREDA** (`m²`, `P1070-01`)
- **417.A RIEGO DE LIGA** (`m²`, `P0417-01`)
- **423.A CONCRETO ASFÁLTICO EN CALIENTE (MAC)** (`m³`, `P0423-01`)
- **503.D CONCRETO CLASE D (f'c=210 kg/cm²) — MUROS NEW JERSEY** (`m³`, `P0503-04`)
- **515.A / 515.B ENCOFRADO Y DESENCOFRADO — MUROS NEW JERSEY** (`m²`, `P0515-01` / `P0515-02`)
- **503.H CONCRETO CLASE H (f'c=100 kg/cm²) — SOLADOS** (`m³`, `P0503-07`)

Se rige por `DIRECTIVAS_GENERALES_METRADOS.md` y `DIRECTIVA_ORGANIZACION_ARCHIVOS_METRADO.md`: alcance confinado por rango de partida en Excel y por recuadro `MTR-FILA-*` en `_SUSTENTOS`, catálogo cerrado de estilos `MTR-PUENTES.dwg` / `_LAYSINC`, respaldos verificados por hash SHA-256 en `90_ARCHIVE\YYYY-MM-DD_<motivo>\`, registro en `CHANGELOG.xlsx` y `CONTROL_METRADOS.xlsx`, edición vía Excel COM (PowerShell UTF-8 con BOM), modalidad **Complementos VM / MLINK `0.8.4`** (`urn:coad:vinculosmetrado:1` + `.vmx.json`, `PorCriterio = false`, `Espacio = ""`, notas sin `handles`, `GruposRevision` `Esquema 2/3`), parámetro obligatorio **`Respetar aprobados`** (`Sí` por defecto seguro) y paleta de 5 colores. Documento vivo.

## 1. Tipo de proceso, modalidad y paleta de colores

El modo (`REV` revisión o `ACT` actualización), la modalidad (`Tradicional` o `Complementos VM / MLINK 0.8.4`) y `Respetar aprobados` (`Sí` / `No`) se definen según la tabla de control del proyecto, usando la paleta de 5 colores (sin color confirmado, azul claro directo, verde tenue fila insertada / partida confirmada al 100 %, naranja tenue calculado/supuesto, amarillo sin verificar, rojo tenue alerta/sobrante).

## 2. Reglas por partida

### 2.1 1070.A Acabados de vereda (`m²`, `P1070-01`)
- **Dónde se busca:** recuadro `417.A / 423.A / 1070.A PAVIMENTO Y VEREDA` en `_SUSTENTOS` y lámina `ENCOFRADO DE LOSA` (sección transversal y planta).
- **Orden de medición y vinculación MLINK:**
  1. **`HATCH` directo de vereda en planta (prioritario):** cuando el recuadro `PAVIMENTO Y VEREDA` contiene sombreados (`HATCH`) de cada vereda (aguas arriba / izquierda y aguas abajo / derecha), se toma directamente su propiedad `Area` (`m²`) y se vincula cada celda `AREA CAD` en MLINK (`PorCriterio = false`, `Espacio = ""`, `Propiedad = Area`, `Medida = Auto`). Permite confirmar en **verde tenue** puentes antes marcados como supuesto/pendiente (p. ej. P04, P05, P06, P09).
  2. **Producto `Largo × Ancho`:** cuando no hay `HATCH` de vereda, se usa el ancho acotado (`1.50 m` típico) multiplicado por la longitud real de cada borde del tablero. **En puentes curvos** (caso P11 Churitiari), medir por separado el arco exterior y el arco interior (`L_ext × W` + `L_int × W`); nunca duplicar el arco exterior para ambos lados.
- **Detección de plantilla y omisiones en `RES`:** si el largo en el Excel no coincide con el tablero del puente (p. ej. `26.80 m` copiado de otro puente), reemplazar por el plano en modo `ACT` (azul claro). Si un puente en modo `REV` dibuja veredas en `_SUSTENTOS` pero `1070.A` no figura en `RES` ni en `CONTROL_METRADOS`, **no insertar una partida nueva en el presupuesto sin autorización previa**; registrar el área medida en `CHANGELOG.xlsx` (`PENDING`) para decisión del jefe de proyecto. *(En el Tramo I, P01 `176.40 m²` y P08 `125.40 m²` fueron autorizados e incorporados el 2027-01-02 en `RES` fila `62` y `M. PTE`, cubriendo `12/12` puentes con vínculo MLINK `0.8.4` directo a los `HATCH` CAD.)*
- **Integridad de cabeceras:** asegurar que la celda de subcabecera en `M. PTE xx` sea fórmula `=+A<fila_título>` y no texto fijo.

### 2.2 417.A Riego de liga (`m²`) y 423.A Concreto asfáltico MAC (`m³`)
- **Dónde se busca:** recuadro `PAVIMENTO Y VEREDA` en `_SUSTENTOS` y lámina `ENCOFRADO DE LOSA` (sección transversal: carriles + bermas + espesor de carpeta asfáltica) y planta de tablero.
- **Cómo se verifica:**
  - `417.A`: `HATCH` de calzada en planta o `Ancho de calzada (carriles + bermas) × Largo del tablero`.
  - `423.A`: `Área de calzada × espesor de carpeta` (habitualmente `e = 0.05 m`, confirmado en sección transversal).
- **Consistencia:** ambas partidas deben compartir exactamente la misma área base de calzada. Si el Excel usa un largo de plantilla de otro puente, se actualiza al largo del plano.

### 2.3 503.D Concreto y 515.A / 515.B Encofrado en Muros New Jersey (`m³` / `m²`)
- **Dónde se busca:** recuadro `MURO NEW JERSEY` en `_SUSTENTOS`, lámina `DETALLES DE BARANDA / MURO NEW JERSEY` (sección transversal típica: área y perímetro encofrado) y planta de tablero (`ENCOFRADO DE LOSA`).
- **Cómo se verifica:**
  - `503.D`: `Área de sección New Jersey × Largo del tablero × 2 lados` (o suma de borde interior + exterior en puentes curvos).
  - `515.A` / `515.B`: `Perímetro encofrado de sección New Jersey × Largo del tablero × 2 lados`.
- **Integridad de fórmulas (crítico):** comprobar siempre que tanto la fila `TOTAL` como la celda total de cabecera enlazada a `RES` sean fórmulas `SUM` / referencia directa, **nunca valores fijos digitados a mano** (error detectado en P12 `K1402`/`K1411` con `29.4` fijo heredado de P01 frente a `5.4025 m³` reales). Revisar también que las subcabeceras usen `=+A<fila_título>`.

### 2.4 503.H Solado f'c=100 kg/cm² (`m³`, `P0503-07`)
- **Dónde se busca:**
  - **Subestructuras (`1002`):** recuadro `CONCRETO DE ESTRIBOS Y SOLADO` en `_SUSTENTOS` y láminas `ENCOFRADO ESTRIBO IZQUIERDO / DERECHO` (`03`/`05`) — área de zapata (con sobreancho de solado si aplica) × espesor `0.10 m`. Detalle en `DIRECTIVAS_REVISION_METRADOS_503C_503H_CONCRETO_ESTRIBOS_SOLADO.md`.
  - **Losas de aproximación (`1003.03`):** recuadro `LOSAS DE APROXIMACIÓN` en `_SUSTENTOS` y lámina `LOSA DE APROXIMACION` — `Ancho × Largo × 0.10 m × 2 estribos` (nota `Solado e= 10.0 cm`).
- **Integridad de subtotales:** auditar que los subtotales de Estribo Izquierdo y Estribo Derecho sumen **exclusivamente sus propias filas** y que el `TOTAL` no use `=SUM(...)/2` sobre rangos mal cerrados ni `=PRODUCT(...)` en cabeceras de subtotal (error corregido en P08 filas `679`/`682`/`685`).
- **Criterio:** se verifica el espesor (`0.10 m`) y las dimensiones en planta de cada zapata y losa de aproximación.

## Historial
- **2027-01-02 (v2.0):** Actualización integral a modalidad **MLINK `0.8.4`**, `_SUSTENTOS`, catálogo `MTR-PUENTES.dwg`, `Respetar aprobados`, `90_ARCHIVE`/`CHANGELOG.xlsx`; incorporación de vinculación directa de `HATCH` en `1070.A`, criterio de arcos interior/exterior en puentes curvos, alerta de totales fijos en `503.D` NJ y control de subtotales en `503.H`.
- **2026-12-12 (v1.0):** Versión inicial cubriendo las 6 partidas del Bloque 2 bajo la paleta de 5 colores.
