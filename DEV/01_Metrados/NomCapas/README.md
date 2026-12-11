# NomCapas

Rutina LISP que aplica la [norma de nomenclatura de capas](../../../Documentation/NomenclaturaCapas/NORMA_NOMENCLATURA_CAPAS.md) para metrados viales: crea capas según la norma, valida las existentes, migra nombres antiguos y arma un metrado por capa.

## Comandos

| Comando | Qué hace |
|---|---|
| `NCAPA` | Arma el nombre paso a paso, crea la capa con sus propiedades y la deja actual. |
| `NCVAL` | Valida un nombre o todas las capas del dibujo sin cambiar nada y escribe `<dibujo>_capas_revision.csv`. |
| `NCMIGRAR` | Renombra las capas según la tabla de equivalencias, con confirmación (se deshace con `U`). |
| `NCMETRAR` | Suma por capa y por partida y escribe `<dibujo>_metrado_capas.csv`. |
| `NCCODIGO` | Registra un grupo, tema o subtema nuevo con su partida. |
| `NCLISTA` | Muestra el catálogo con las partidas. |

## Archivos

- `NomCapas.lsp`: la rutina.
- `NomCapas_catalogo.csv`: grupos, temas, subtemas y capas de la norma.
- `NomCapas_equivalencias.csv`: capas actuales → capas nuevas.

Los dos CSV **deben estar en la misma carpeta que el `.lsp`** (o en una ruta de búsqueda de AutoCAD).

## Uso

`APPLOAD` → `NomCapas.lsp`, y luego el comando que necesites.
