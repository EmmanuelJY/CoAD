# Preparación preliminar del metrado

Rutinas que aplican [la directiva de preparación preliminar](../../../../Documentation/metrados/DIRECTIVA_PREPARACION_PRELIMINAR_METRADO.md) a los DWG `_MTR`, con `accoreconsole` y siempre sobre copias.

## Orden de uso

| Paso | Archivo | Qué hace |
|---|---|---|
| 1 | `lam.py`, `mapa.py` | Leen código y título de cada lámina y las vistas que muestra. |
| 2 | `org.py`, `aplica.py` | Ordenan los dibujos por grupo y partida. Mueven por handle y copian solo lo que falta. |
| 3 | `som.py`, `somap.py`, `enc.py`, `encap.py`, `dat.py` | Sombreado, áreas y cuadros de 503.C, 503.H y 515.A, 515.B, 515.C. |
| 4 | `trz.py`, `exc.py` | Contorno de trazo, y polígonos de excavación y relleno. |
| 5 | `f0.py`, `rawx.py`, `nob.py` | Preparan la copia base y su inventario, con cajas medidas en el dibujo. |
| 6 | `fmt.py` | Aplica el formato: franja de encabezado, códigos de plano, cuadro de planos y colores por capa. `-n` genera sin ejecutar. |
| 7 | `exa.py`, `tbx.py`, `med.py`, `pk.py` | Miden con precisión los bloques lejanos y los textos, separan las vistas y las acomodan en el bloque más pequeño donde caben. |
| 8 | `blk.py`, `tplb.py` | Cambian los recuadros por bloques `MTR-REC-A*` con atributos, y agregan la lista de bloques a la plantilla. `blk.py -n` genera sin ejecutar. |
| 9 | `verb.py`, `vent.py`, `v16.py` | Comparan por handle antes y después; comprueban en AutoCAD que todo quede dentro de su bloque; y que ninguna pieza se separe de sus vecinas. |
| 10 | `verf.py`, `unif.py` | Comparan por handle contra el original y revisan que el encabezado y los sustentos estén completos. |
| 11 | `zb.py`, `zz.py`, `plot.py`, `pdf2png.ps1`, `mont.ps1` | Imágenes de la zona para revisar a la vista. |
| 12 | `pone.py`, `pon2.py` | Respaldan y reemplazan, si los archivos no cambiaron ni están abiertos. Sin `-y` solo comprueba. |

Los demás archivos son módulos de apoyo.

## Límites

- Están hechas para la serie de 12 puentes. `fmt.py` tiene en `MAP` las láminas de cada recuadro, y en `NOTA`, `TITU`, `AIREX` y `NOCOMP` los casos especiales. Para otro puente se completan esos datos.
- Esperan las copias en `org\Pxx\` junto a los scripts, y las rutas de respaldo están escritas en `pone.py` y `pon2.py`.
- `med.py` tiene en `CORR` y `PAD` las correcciones propias de estos planos: piezas que se devuelven a su vista y cotas con texto fuera de sus puntos. `blk.py` tiene en `DEF` el tamaño habitual de cada partida.
- `geo2.py` corrige un error de la versión anterior: un arco de longitud cero se tomaba como círculo completo.
