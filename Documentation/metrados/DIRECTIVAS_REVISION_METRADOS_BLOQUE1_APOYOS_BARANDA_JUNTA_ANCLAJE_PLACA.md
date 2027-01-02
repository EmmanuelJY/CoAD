# Directivas para revisar y actualizar metrados — Bloque 1 (Apoyos, Control Sísmico, Grouting, Baranda, Junta, Anclajes, Placa, Tubo PVC y Prueba de carga)

Partidas cubiertas:
- **1004.A / 1004.B / 1004.C / 1004.D / 1004.E DISPOSITIVOS DE APOYO TIPO I–V** (`u`)
- **1007.A DISPOSITIVOS DE CONTROL SÍSMICO** (`u`)
- **1017.A GROUTING f'c= 280KG/CM2** (`m³`)
- **1008.A BARANDA METÁLICA** (`m`)
- **1005.A JUNTA DE DILATACIÓN** (`m`)
- **1020.A BARRA DE ANCLAJE D=5/8"** (`u`) y **1020.B BARRA DE ANCLAJE D=1"** (`u`)
- **1021.A PERNO DE ANCLAJE D=1 3/8"** (`u`)
- **540.C TUBO DE PVC-SAP, D=6" NO PERFORADA** (`m`)
- **803.C PLACA INFORMATIVA** (`u`)
- **1024.x PRUEBA DE CARGA** (`glb`)

Se rige por `DIRECTIVAS_GENERALES_METRADOS.md` y `DIRECTIVA_ORGANIZACION_ARCHIVOS_METRADO.md`: alcance confinado por rango de partida en Excel y por recuadro `MTR-FILA-*` en `_SUSTENTOS`, catálogo cerrado de estilos `MTR-PUENTES.dwg` / `_LAYSINC`, respaldos verificados por hash SHA-256 en `90_ARCHIVE\YYYY-MM-DD_<motivo>\`, registro en `CHANGELOG.xlsx` y `CONTROL_METRADOS.xlsx`, edición vía Excel COM (PowerShell UTF-8 con BOM), modalidad **Complementos VM / MLINK `0.8.4`** (`urn:coad:vinculosmetrado:1` + `.vmx.json`, `PorCriterio = false`, `Espacio = ""`, notas sin `handles`, `GruposRevision` `Esquema 2/3`), parámetro obligatorio **`Respetar aprobados`** (`Sí` por defecto seguro) y paleta de 5 colores. Documento vivo.

## 1. Tipo de proceso, modalidad y paleta de colores

El modo (`REV` revisión o `ACT` actualización), la modalidad (`Tradicional` o `Complementos VM / MLINK 0.8.4`) y `Respetar aprobados` (`Sí` / `No`) se definen antes de iniciar según la tabla de control del proyecto:
- **Sin color:** confirmado sin cambios.
- **Azul claro `RGB(221,235,247)`:** actualizado con dato directo del plano (cota, nota, conteo o alineamiento de código oficial `EG-DATA`).
- **Verde tenue `RGB(226,239,218)`:** fila nueva insertada desde el plano (o sombreado de partida confirmada al 100 %).
- **Naranja tenue `RGB(252,228,214)`:** calculado con lo disponible, estimado por referencia o conflicto documental resuelto por criterio.
- **Amarillo `RGB(255,235,156)`:** sin verificar (el plano no cubre el conteo o detalle completo).
- **Rojo tenue `RGB(255,199,206)`:** alerta / contradicción fuerte o fila sobrante.

## 2. Reglas por partida

### 2.1 1004.A–E Dispositivos de apoyo Tipo I–V (`u`)
- **Dónde se busca:** recuadro `1004.x DISPOSITIVOS DE APOYO` en `_SUSTENTOS` y láminas `DISTRIBUCION DE VIGAS`, `ENCOFRADO DE LOSA` y `APOYO ESTRIBO IZQUIERDO / DERECHO`.
- **Nomenclatura oficial (`EG-DATA.xlsx` — tabla `PARTIDAS`):** alinear siempre el `ID` de columna `A` en `RES. PTE xx` (para que `COD`, `PARTIDA` y cabeceras en `M. PTE xx` se resuelvan automáticamente por `INDEX/MATCH` y `=+A<fila>`):

| ID (`EG-DATA`) | Código | Descripción oficial | Dimensiones del apoyo (`mm`) | Aplicación típica (1000 Puentes Tramo I) |
|---|---|---|---|---|
| `P1004-01` | `1004.A` | `DISPOSITIVOS DE APOYO TIPO I` | `500×500×186` (+ PL 20×850×600 + pernos) | Vigas metálicas 55–58 m (P01, P04) |
| `P1004-02` | `1004.B` | `DISPOSITIVOS DE APOYO TIPO II` | `450×450×114` (+ PL 20×850×600 + pernos) | Vigas metálicas 41–45 m (P03, P08) |
| `P1004-03` | `1004.C` | `DISPOSITIVOS DE APOYO TIPO III` | `700×650×138` (+ PL 20×700×950 + plancha 25×400×600) | Vigas cajón metálicas 38 m (P11: **4 por estribo = 8 u**) |
| `P1004-04` | `1004.D` | `DISPOSITIVOS DE APOYO TIPO IV` | `400×400×96` sobre grout | Vigas postensadas y vigas T CA (P02, P05, P06, P07, P09, P10) |
| `P1004-05` | `1004.E` | `DISPOSITIVOS DE APOYO TIPO V` | Franja continua `300×14 800×25` (G.60) | Puente losa 10 m (P12: 1 franja por estribo = 2 u) |

- **Cómo se verifica la cantidad:** `N° de apoyos por estribo × 2 estribos` según los ejes de viga / bloques `PLACA DE APOYOS` / `Punto de apoyo` en planta (atención especial en puentes cajón como P11: 2 vigas cajón × 2 apoyos por viga = **4 por estribo = 8 u**, no heredar `5+5=10` de plantillas de 5 vigas).
- **Integridad de fórmulas:** comprobar que la subcabecera de la columna parcial en `M. PTE xx` use fórmula `=+A<fila_título>` (nunca texto fijo como `"1004.A"` que quede obsoleto al cambiar el `ID` en `RES`).

### 2.2 1007.A Dispositivos de control sísmico (`u`, `P1007-01`)
- **Dónde se busca:** recuadro `1004.x` / `DISPOSITIVOS DE APOYO` en `_SUSTENTOS`, láminas `APOYO ESTRIBO IZQUIERDO / DERECHO` (`DISTRIBUCION DE APOYOS`, bloques `dispositivo_control_sismico_planta`, detalles de tubo `T 150x150x12 ASTM 572 Gr50` o `Amortiguador sísmico 150x200x50` en topes laterales) y plantas de estribos (`03`/`05`).
- **Cómo se verifica:** contar explícitamente por estribo los bloques `dispositivo_control_sismico_planta` (p. ej. P07 = `2+2=4 u`, P10 = `5+5=10 u`, P06 = `2+2=4 u`) o los topes laterales con amortiguador (P11 = `2+2=4 u`).
- **Conflictos y faltantes:** si la lámina impresa muestra `2/estribo` pero existe un esquema no impreso con otra cantidad (caso P05), conservar el valor de lámina impresa en **naranja tenue** y registrar nota `Supuesto`; si el plano trae el detalle `T 150x150x12` pero omite la planta de distribución (casos P02, P09), mantener `2+2=4 u` en **amarillo** (sin verificar) con vínculo de referencia al detalle. Verificar siempre que `RES` use `A = P1007-01` con `INDEX/MATCH` (corregir códigos rotos como `##`).

### 2.3 1017.A Grouting f'c=280 kg/cm² (`m³`, `P1017-01`)
- **Dónde se busca:** láminas `APOYO ESTRIBO IZQUIERDO / DERECHO` (`12`/`13`) y recuadro `1004.x / 1017.A` en `_SUSTENTOS` (planta y corte de huella de grout bajo placas de apoyo).
- **Cómo se verifica:** `Largo_grout (m) × Ancho_grout (m) × Espesor_grout (m) × Cantidad_apoyos_por_estribo` en cada estribo. Para vigas metálicas con placa `PL 20×850×600` (P01, P08), la huella acotada es `0.95 m × 0.70 m × 0.05 m` (`950 × 700 × 50 mm`).
- **Verificación crítica de fórmula:** auditar que la columna parcial calcule el **producto** (`=D*E*F*G`), **nunca `=AVERAGE(D:E)*F*G`** (error dimensional heredado en plantillas que promedia largo y ancho en lugar de multiplicarlos, devolviendo `m²` en vez de `m³`).

### 2.4 1008.A Baranda metálica (`m`, `P1008-01`)
- **Dónde se busca:** recuadro `1008.A` en `_SUSTENTOS` y láminas `ENCOFRADO DE LOSA` / `ARMADURA DE LOSA` y `DETALLES DE BARANDA`.
- **Cómo se verifica:** `Largo total del tablero × 2 lados` (o suma de borde interior + borde exterior en puentes curvos). Se descartan cotas radiales.

### 2.5 1005.A Junta de dilatación (`m`, `P1005-01`)
- **Dónde se busca:** recuadro `1005.A` en `_SUSTENTOS` y láminas `ENCOFRADO DE LOSA` y `LOSA DE APROXIMACION`.
- **Cómo se verifica:** `Ancho del tablero (o ancho esviado en el eje de junta) × 2 extremos`. En puentes esviados manda la cota inclinada a lo largo de la junta.

### 2.6 1020.A / 1020.B Barra de anclaje (`u`) y 1021.A Perno de anclaje D=1 3/8" (`u`)
- **1020.A (`D=5/8"`, `P1020-01`) / 1020.B (`D=1"`, `P1020-02`):** se lee la nota en `LOSA DE APROXIMACION` (típ. `Barra de anclaje 5/8" @0.30m`) y el ancho de apoyo `W_LA` (esviado si aplica). Cantidad por lado: `ROUNDDOWN((W_LA - 2*recub) / @, 0) + 1` (o `ROUND(W_LA / @, 0) - 1` en plantilla K). En P01–P12 corresponde `1020.A` (`P1020-01`, `D=5/8"`, incluido P12 corregido desde `1020.B` según `ES-T1-12-09`).
- **1021.A (`D=1 3/8"`, `P1021-01`):** en lámina `DETALLE DE APOYOS` (`ES-T1-12-10` en P12), verificar diámetro (`Ø1 3/8" × 700 mm`) y cantidad (`2 pernos por aparato de apoyo × 2 estribos = 4 u`). Corregir subcabeceras fijas (`1020.A` → `=+A<fila_título>`).

### 2.7 540.C Tubo de PVC-SAP D=6" no perforada (`m`, `P0540-02`)
- **Dónde se busca:** recuadro `PAVIMENTO Y VEREDA` / `SUMIDERO Y TUBO` en `_SUSTENTOS` y láminas de drenaje/losa (nota p. ej. `Sumidero Tuberia PVC-SAP 5 Ø6"`).
- **Cómo se verifica:** `N° de tuberías × Longitud transversal/tramo acotado × N° de extremos` (p. ej. P12: `5 × 14.78 m × 2 = 147.80 m`). Corregir subcabeceras heredadas (`540.A3` → `=+A<fila_título>`).

### 2.8 803.C Placa informativa (`u`, `P0803-04`) y 1024.x Prueba de carga (`glb`)
- **803.C:** confirmar el detalle `PLACA INFORMATIVA` (`0.85 × 0.70 m` / `700 mm`) en `_SUSTENTOS` y láminas de estribo (`03`/`05`). Por defecto `2 u` (1 por acceso). Verificar obligatoriamente que `RES!E` esté **enlazado por fórmula** a `M. PTE xx` (no escrito como constante `2`) y que `M. PTE xx` no contenga `#REF!` externos en la cabecera auxiliar.
- **1024.A–L:** siempre `1 glb` por puente; en `1000 Puentes Tramo I` cada puente lleva su código secuencial propio en `EG-DATA.xlsx` y en la tabla `EG` local (`P1024-01` `1024.A` Roca hasta `P1024-12` `1024.L` Cielo Punco I), marcándose la decisión en `M. PTE` y en MLINK `0.8.4` (`Nota.Tipo = "Supuesto"`, `Estado = "Observada"`, sin aprobar) hasta conformidad final.

## Historial
- **2027-01-02 (v2.0):** Actualización integral a modalidad **MLINK `0.8.4`**, `_SUSTENTOS`, catálogo `MTR-PUENTES.dwg`, `Respetar aprobados`, `90_ARCHIVE`/`CHANGELOG.xlsx`; incorporación de tabla oficial `1004.A–E` Tipo I–V (`EG-DATA.xlsx`), y reglas específicas para `1007.A`, `1017.A` (alerta anti-`AVERAGE`), `1020.B`, `1021.A` y `540.C`.
- **2026-12-12 (v1.0):** Versión inicial cubriendo las 6 partidas del Bloque 1 bajo la paleta de 5 colores.
