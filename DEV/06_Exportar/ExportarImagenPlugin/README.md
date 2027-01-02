# ExportarImagen (plugin .NET)

Versión en plugin .NET de la exportación de imágenes de [ExportarSVG](../ExportarSVG): exporta la selección o un marco del dibujo a imagen, con configuración guardada y envío a Excel.

## Comandos

| Comando | Qué hace |
|---|---|
| `EXPIMG` | Exporta la selección a imagen. |
| `EXPIMGMARCO` | Exporta el área de un marco. |
| `EXPIMGCFG` / `-EXPIMGCFG` | Configuración (diálogo / línea de comandos). |
| `EXPIMGEXCEL` | Vuelve a enviar a Excel la última imagen exportada en esta sesión, sin exportarla de nuevo. |
| `EXPIMGDIAG` | Diagnóstico. |
| `EXPIMGPRUEBA` | Prueba interna. |

## Versiones soportadas

| AutoCAD / Civil 3D | Serie | .NET | Carpeta en el bundle |
|---|---|---|---|
| 2024 | R24.3 | .NET Framework 4.8 | `Contents/2024` |
| 2025 | R25.0 | .NET 8 | `Contents/2025` |
| 2026 | R25.1 | .NET 8 | `Contents/2026` |
| 2027 | R26.0 | .NET 10 | `Contents/2027` |

Un solo `ExportarImagen.bundle` sirve para las cuatro: AutoCAD lee `PackageContents.xml` y carga solo la DLL de su serie.

## Compilar e instalar

1. `Compilar.ps1` compila 2024, 2025, 2026 y 2027 y arma `ExportarImagen.bundle`. Para algunas versiones: `Compilar.ps1 -Versiones 2024,2025`.
   - 2024 a 2026 compilan con el SDK de .NET 8; 2027 necesita el SDK de .NET 10.
   - 2024 (.NET Framework 4.8) toma los ensambladores de referencia de NuGet: no hace falta el Developer Pack de 4.8.
   - Las referencias de AutoCAD vienen del paquete NuGet `AutoCAD.NET` (24.3.0, 25.0.1, 25.1.0, 26.0.0); no hace falta AutoCAD instalado para compilar.
2. `Instalar.bat` copia el bundle a `%APPDATA%\Autodesk\ApplicationPlugins` y muestra qué versiones trae; avisa si falta alguna DLL.

## Si la imagen no llega a Excel

El archivo de imagen ya está guardado. Corrige lo que indica el aviso, elige la celda de destino y ejecuta `EXPIMGEXCEL`.

| Aviso | Qué hacer |
|---|---|
| Excel está ocupado | Pulsa Esc o Enter para salir de la celda, o cierra el cuadro abierto. El plugin reintenta unos 10 segundos antes de avisar. |
| No hay un libro editable activo | Abre el libro o pulsa «Habilitar edición» si está en Vista protegida. |
| La hoja activa no tiene celdas | Elige una hoja normal en lugar de una hoja de gráfico. |

## Historial

- **1.0.2 (2026-12-30):** corrige el envío de la 1.0.1, que fallaba en hojas sin imágenes o con imágenes ya insertadas.
- **1.0.1 (2026-12-30, no usar):** corrige «No se puede llamar a un método en una expresión con valor NULL» al enviar a Excel. PowerShell ocultaba el error de Excel ocupado y no se reintentaba. Un reintento ya no puede duplicar la imagen.
- **1.0.0:** primera versión.

## Estado de pruebas

- 1.0.2: envío probado con objetos simulados (hoja con 0, 1 y 3 imágenes, ocupado, sin libro, hoja de gráfico y otros errores). Con Excel real y PowerShell 5.1 (2026-12-30) pasó con celda libre, hoja con imágenes, celda en edición, sin libros y modo Macro; en esa prueba se sustituyó la línea que busca el Excel abierto. Falta el recorrido completo desde AutoCAD.
- 2024 y 2025: compilan sin errores ni advertencias (net48 y net8.0-windows, 2026-12-14). Falta probarlos dentro de AutoCAD / Civil 3D 2024 y 2025.
