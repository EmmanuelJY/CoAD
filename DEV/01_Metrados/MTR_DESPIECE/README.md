# MTR_DESPIECE

Despiece de volumen (concreto) y encofrado de estribos de puentes sobre la plantilla **MTR-PUENTES**. Sombrea cada elemento del estribo (zapata, pantalla, cajuela, parapeto, aleros…) con un color fijo en todas sus vistas y arma las tablas de metrado.

Las reglas de sombreado, colores y verificación están en [DIRECTIVAS_SOMBREADO_ESTRIBOS.md](DIRECTIVAS_SOMBREADO_ESTRIBOS.md).

## Archivos

| Archivo | Para qué sirve |
|---|---|
| `mtr.lsp` | Funciones base: inserta la plantilla MTR-PUENTES y copia vistas a los recuadros. |
| `ml.lsp` | Sombreado, caras y tablas de metrado. |
| `specs/spec_*.lsp` | Especificación de cada estribo o puente (posiciones, vistas, elementos). |
| `info.lsp`, `verify3.lsp`, `vischeck2.lsp` | Inspección y verificación (comparación original/copia por handle). |
| `run_b.ps1`, `plan.ps1`, `prep.ps1`, `mcp.ps1`, `qafmt.ps1` | Scripts que ejecutan el proceso a través del servidor [AutoCAD-MCP](../../08_IA/AutoCAD-MCP). |
| `som_estribos_particion.py` | Piezas del estribo (vértices, color y área) de los puentes 07, 09, 10 y 11, según la sección 11 de la directiva de sombreado. |
| `som_estribos_aplicar.py` | Reemplaza en una copia del DWG los hatch, las etiquetas y la tabla de despiece, con `accoreconsole`. |
| `enc_estribos_caras.py` | Caras encofradas de 515.A, 515.B y 515.C de esos puentes, partidas en el NAME, según la sección 9. Se importaba como `enc.py`. |
| `enc_estribos_aplicar.py` | Reemplaza en una copia los hatch, las líneas de cara, las etiquetas y las tablas de encofrado. Se ejecutaba como `encap.py`. |
| `enc_estribos_verificar.py` | Compara el DWG anterior y el nuevo por handle y relee áreas y longitudes. |
| `capas7.lsp` | Comando `CAPAS7`: pasa a color 7 (blanco/negro) las capas en negro fijo. `OBJ7`: pasa a por capa los objetos con negro propio (directiva general 1.4.3). |
| `preparacion_preliminar/` | Preparación preliminar del metrado: orden, formato de recuadro, códigos de plano y sustentos en los `_MTR`. Tiene su propio README. |
| `denc.py`, `renc.py` | Extraen y leen los objetos del recuadro ENCOFRADO. |
| `rcon.py`, `geo2.py`, `acr.py`, `acc.ps1`, `dcon.py` | Módulos de apoyo de las dos rutinas anteriores: lectura del recuadro, geometría y ejecución de `accoreconsole`. |

Las rutinas `som_*` y `enc_*` son específicas de esos cuatro puentes y conservan rutas de la carpeta temporal donde se ejecutaron. Para otro puente hay que ajustar las rutas, los vértices de partida y los handles de las etiquetas. Al importar, `som_estribos_particion.py` se llamaba `som.py`.

Las reglas de medición están en [la directiva de 503.C y 503.H](../../../Documentation/metrados/DIRECTIVAS_REVISION_METRADOS_503C_503H_CONCRETO_ESTRIBOS_SOLADO.md) y en [la de 515.A, 515.B y 515.C](../../../Documentation/metrados/DIRECTIVAS_REVISION_METRADOS_515A_515B_515C_ENCOFRADO_ESTRIBOS.md).

## Notas

- Trabaja siempre sobre copias `*_MTR.dwg`; nunca sobre el original.
- `mtr.lsp` apunta a la ruta de la plantilla MTR-PUENTES.dwg en el disco; ajústala si la plantilla está en otro lugar.
