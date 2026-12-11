# Alcantarillas

Juego de rutinas para dibujar y metrar secciones de alcantarillas: terreno natural (`AIR.A3-TN`), emboquillado (`A03_EMBO`), cabezal (`A01_CABE`), subrasante y rellenos.

## Comandos

| Comando | Archivo | Qué hace |
|---|---|---|
| `RELLALC3` | `RellenoAlcantarilla3.2.lsp` | Relleno de la alcantarilla; el punto T del bloque va al contacto de la subrasante con el cabezal. |
| `HTN` | `HatchTramos.lsp` | Sombreados entre el TN y el borde inferior, partidos en tramos por líneas de corte. |
| `EXTTN` | `ExtenderTN.lsp` | Extiende la polilínea de TN hasta los extremos del emboquillado más cercano. |
| `COMPEMBO` | `Completar_Extension_Emboquillado (3).lsp` | Completa el emboquillado hasta el TN en una sección. |
| `GUIAV` | `LineaGuia.lsp` | Línea guía vertical de 12 unidades (capa `00-MTR`) en el punto de giro de cada polilínea. |
| `GUIALADOS` | `GuiaLados.lsp` | Líneas guía en los lados izquierdo y derecho de cada polilínea. |
| `TRAZAD` | `Trazo_Adicionales M.lsp` | Dos trazos exteriores desde los vértices inferiores (selección múltiple). |
| `TRAZAFRONTERA` | `Trazo_Fronteras_corregido (2).lsp` | Recorre la red de líneas y traza la frontera inferior. |
| `UNIRPOL` | `UnirPolTol.lsp` | Une polilíneas cuyos extremos están a menos de una tolerancia. |
| `LIMPAPLAN` | `Limpiar_Aplanar_Polilineas (1).lsp` | Limpia vértices casi colineales y aplana polilíneas (pendiente < 5 %). |

El borde inferior (`BORDEINF`) está en [05_Geometria/Polilineas](../../05_Geometria/Polilineas).

## Versiones anteriores

[_versiones/Alcantarillas](../../_versiones/Alcantarillas): `RELLALC` y `RELLALC2` (RellenoAlcantarilla 1 y 2), `RellenoAlcantarilla3.lsp` y `Trazo_Adicionales U.lsp` (un solo objeto).

## Uso

`APPLOAD` → cargar el `.lsp` → escribir el comando.
