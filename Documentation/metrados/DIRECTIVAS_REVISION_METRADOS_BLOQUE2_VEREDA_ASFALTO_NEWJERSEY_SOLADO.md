# Directivas para revisar y actualizar metrados — Bloque 2 (Veredas, Asfalto, Muros New Jersey y Solados)

Partidas cubiertas:
- **1070.A ACABADOS DE VEREDA** (`m²`)
- **417.A RIEGO DE LIGA** (`m²`)
- **423.A CONCRETO ASFÁLTICO EN CALIENTE (MAC)** (`m³`)
- **503.D CONCRETO CLASE D (f'c=210 kg/cm²) — MUROS NEW JERSEY** (`m³`)
- **515.A ENCOFRADO Y DESENCOFRADO — MUROS NEW JERSEY** (`m²`)
- **503.H CONCRETO CLASE H (f'c=100 kg/cm²) — SOLADOS** (`m³`)

Se rige por `DIRECTIVAS_GENERALES_METRADOS.md` (alcance estricto por rango de partida, respaldos por hash, edición vía Excel COM UTF-8 con BOM, extracción con `accoreconsole` sobre copias y paleta de 5 colores en modo actualización). Documento vivo.

## 1. Tipo de proceso y paleta de colores

El modo (`REV` revisión o `ACT` actualización) se define por puente según la tabla de control del proyecto, usando la paleta de 5 colores (sin color confirmado, azul claro directo, verde tenue fila insertada, naranja tenue calculado/supuesto, amarillo sin verificar, rojo tenue alerta/sobrante).

## 2. Reglas por partida

### 2.1 1070.A Acabados de vereda (`m²`)
- **Dónde se busca:** lámina `ENCOFRADO DE LOSA` (sección transversal y planta).
- **Cómo se verifica:** `Ancho de vereda × Largo total del tablero × 2 lados` (descontando ancho de barrera/sardinel solo si el detalle lo especifica).
- **Detección de plantilla:** si el largo en el Excel no coincide con el largo del tablero del puente (p. ej. `26.80 m` copiado de otro puente), se reemplaza por el largo real del plano en modo `ACT` (azul claro).

### 2.2 417.A Riego de liga (`m²`) y 423.A Concreto asfáltico MAC (`m³`)
- **Dónde se busca:** lámina `ENCOFRADO DE LOSA` (sección transversal: carriles + bermas + espesor de carpeta asfáltica) y planta de tablero (largo).
- **Cómo se verifica:**
  - `417.A`: `Ancho de calzada (carriles + bermas) × Largo del tablero`.
  - `423.A`: `Área de calzada × espesor de carpeta` (habitualmente `e = 0.05 m`, confirmado en sección transversal).
- **Consistencia:** ambas partidas deben compartir exactamente la misma área base de calzada. Si el Excel usa un largo de plantilla de otro puente, se actualiza al largo del plano.

### 2.3 503.D Concreto y 515.A Encofrado en Muros New Jersey (`m³` / `m²`)
- **Dónde se busca:** lámina `DETALLES DE BARANDA / MURO NEW JERSEY` (sección transversal típica: área y perímetro encofrado) y lámina `ENCOFRADO DE LOSA` (largo total del tablero).
- **Cómo se verifica:**
  - `503.D`: `Área de sección New Jersey × Largo del tablero × 2 lados`.
  - `515.A`: `Perímetro encofrado de sección New Jersey × Largo del tablero × 2 lados`.
- **Criterio:** si la sección transversal es la estándar del proyecto y solo difiere el largo del tablero respecto al plano, se actualiza el largo en azul claro (dejando el área/perímetro estándar sin tocar si ya coincide con el detalle).

### 2.4 503.H Solado f'c=100 kg/cm² (`m³`)
- **Dónde se busca:**
  - **Subestructuras (`1002`):** láminas `ENCOFRADO ESTRIBO IZQUIERDO / DERECHO` (`03`/`05`) — área de zapata (con sobreancho de solado si aplica) × espesor `0.10 m`.
  - **Losas de aproximación (`1003.03`):** lámina `LOSA DE APROXIMACION` — `Ancho × Largo × 0.10 m × 2 estribos` (nota `Solado e= 10.0 cm`).
- **Criterio:** se verifica el espesor (`0.10 m`) y las dimensiones en planta de cada zapata y losa de aproximación.

## Historial
- 2026-12-12: versión inicial cubriendo las 6 partidas del Bloque 2 bajo la paleta de 5 colores.
