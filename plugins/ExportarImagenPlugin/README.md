# ExportarImagen (plugin .NET)

Versión en plugin .NET de la exportación de imágenes de [ExportarSVG](../../herramientas/ExportarSVG): exporta la selección o un marco del dibujo a imagen, con configuración guardada y envío a Excel.

## Comandos

| Comando | Qué hace |
|---|---|
| `EXPIMG` | Exporta la selección a imagen. |
| `EXPIMGMARCO` | Exporta el área de un marco. |
| `EXPIMGCFG` / `-EXPIMGCFG` | Configuración (diálogo / línea de comandos). |
| `EXPIMGEXCEL` | Exporta e inserta la imagen en Excel. |
| `EXPIMGDIAG` | Diagnóstico. |
| `EXPIMGPRUEBA` | Prueba interna. |

## Compilar e instalar

1. `Compilar.ps1` compila para AutoCAD 2026 y 2027 (requiere el SDK de .NET) y arma `ExportarImagen.bundle`.
2. `Instalar.bat` copia el bundle a `%APPDATA%\Autodesk\ApplicationPlugins`.
