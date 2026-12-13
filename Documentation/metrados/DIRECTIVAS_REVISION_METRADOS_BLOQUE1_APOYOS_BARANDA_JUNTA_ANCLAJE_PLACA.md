# Directivas para revisar y actualizar metrados — Bloque 1 (Apoyos, Baranda, Junta, Anclajes, Placa y Prueba de carga)

Partidas cubiertas:
- **1004.A / 1004.B DISPOSITIVOS DE APOYO** (`u`)
- **1008.A BARANDA METÁLICA** (`m`)
- **1005.A JUNTA DE DILATACIÓN** (`m`)
- **1020.A BARRA DE ANCLAJE D=5/8"** (`u`)
- **803.C PLACA INFORMATIVA** (`u`)
- **1024.x PRUEBA DE CARGA** (`glb`)

Se rige por `DIRECTIVAS_GENERALES_METRADOS.md` (alcance estricto por rango de partida, respaldos por hash, edición vía Excel COM UTF-8 con BOM, extracción con `accoreconsole` sobre copias y paleta de 5 colores en modo actualización). Documento vivo.

## 1. Tipo de proceso y paleta de colores

El modo (`REV` revisión o `ACT` actualización) se define por puente según la tabla de control del proyecto:
- **Sin color:** confirmado sin cambios.
- **Azul claro `RGB(221,235,247)`:** actualizado con dato directo del plano (cota, nota o conteo).
- **Verde tenue `RGB(226,239,218)`:** fila nueva insertada desde el plano.
- **Naranja tenue `RGB(252,228,214)`:** calculado con lo disponible, estimado por referencia o conflicto resuelto por criterio.
- **Amarillo `RGB(255,235,156)`:** sin verificar (el plano no lo cubre).
- **Rojo tenue `RGB(255,199,206)`:** alerta / contradicción fuerte o fila sobrante.

## 2. Reglas por partida

### 2.1 1004.A / 1004.B Dispositivos de apoyo (`u`)
- **Dónde se busca:** láminas `DISTRIBUCION DE VIGAS`, `ENCOFRADO DE LOSA` y `APOYO ESTRIBO IZQUIERDO / DERECHO`.
- **Cómo se verifica:** `N° de vigas × 2 estribos` (o conteo directo de bloques/neoprenos en ambos estribos). Se verifica también el tipo (`TIPO I` / `TIPO II`) y dimensiones del elastómero.
- **Criterio de cambio:** en modo `ACT`, la cantidad del plano reemplaza al Excel (azul claro); si el tipo de apoyo difiere del código de la partida, se avisa sin cambiar el código en `RES` sin visto bueno.

### 2.2 1008.A Baranda metálica (`m`)
- **Dónde se busca:** láminas `ENCOFRADO DE LOSA` / `ARMADURA DE LOSA` y `DETALLES DE BARANDA`.
- **Cómo se verifica:** `Largo total del tablero × 2 lados`. El largo del tablero sale de la suma `CAPA SUPERIOR + CAPA INFERIOR` en la planta de losa, de la cota longitudinal total del tablero, o de `Luz entre ejes + 2 × voladizo/extremo` (típicamente `+0.80 m` en puentes rectos). Se descartan cotas radiales en puentes curvos.

### 2.3 1005.A Junta de dilatación (`m`)
- **Dónde se busca:** láminas `ENCOFRADO DE LOSA` y `LOSA DE APROXIMACION`.
- **Cómo se verifica:** `Ancho del tablero (o ancho esviado en el eje de junta) × 2 extremos` (estribo izquierdo y derecho). En puentes esviados manda la cota inclinada a lo largo de la junta (no el ancho perpendicular).

### 2.4 1020.A Barra de anclaje D=5/8" (`u`)
- **Dónde se busca:** lámina `LOSA DE APROXIMACION` (detalle de perno/barra de anclaje).
- **Cómo se verifica:** se lee la nota del plano (habitualmente `Barra de anclaje 5/8" @0.30m`) y el ancho de la losa de aproximación `W_LA` (esviado si aplica). Cantidad por lado: `ROUNDDOWN((W_LA - 2*recub) / @, 0) + 1`, multiplicado por 2 estribos (o suma de ambos lados).

### 2.5 803.C Placa informativa (`u`) y 1024.x Prueba de carga (`glb`)
- **803.C:** se confirma el detalle `PLACA INFORMATIVA` en las láminas de estribo (`03`/`05`). Por defecto `2 u` (una por estribo o según especificación del plano).
- **1024.x:** siempre `1 glb` por puente; se verifica que el código y nombre correspondan al puente y que no tenga errores de fórmula.

## Historial
- 2026-12-12: versión inicial cubriendo las 6 partidas del Bloque 1 bajo la paleta de 5 colores.
