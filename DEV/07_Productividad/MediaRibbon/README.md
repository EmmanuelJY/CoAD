# MediaRibbon v1.0: controlar YouTube Music desde la cinta de AutoCAD y Civil 3D (plugin .NET)

Añade una pestaña **Música** con un minirreproductor que controla lo que suena en Windows: YouTube Music en el navegador o como app web, y cualquier otro programa que aparezca en los controles multimedia de Windows. La música sigue sonando en su programa; el plugin solo la muestra y la controla.

![Minirreproductor sin música, sonando, con controles limitados y en tema claro](vista-previa.png)

## Requisitos
- Windows 10 (1809) o posterior con .NET Framework 4.8.
- AutoCAD o Civil 3D 2026 o 2027.
- Un navegador o programa que use los controles multimedia de Windows. No hace falta conectar ninguna cuenta: Premium solo cambia lo que ofrezca YouTube Music (por ejemplo, sin anuncios).
- Para compilar: SDK de .NET 10.

## Instalación
**Con el instalador (recomendado):** abre `MediaRibbon-Setup.exe` y pulsa **Instalar**. Es un solo archivo, no pide permisos de administrador y sirve también para actualizar o desinstalar. Reinicia AutoCAD después; si sale el aviso de archivo sin firmar, elige **Cargar siempre**.

- Sin ventana: `MediaRibbon-Setup.exe /S` instala y `MediaRibbon-Setup.exe /S /uninstall` quita.
- El `.exe` no está firmado: si se descarga de internet, Windows puede avisar (**Más información** → **Ejecutar de todas formas**).

**Desde el código:**
1. `Compilar.ps1` arma `MediaRibbon.bundle`, pasa las pruebas y genera `MediaRibbon-Setup.exe` (no se guarda en el repositorio; se publica como *Release*).
2. `Instalar.bat` y `Desinstalar.bat` copian o quitan el bundle sin usar el instalador.

## Uso
1. Abre la pestaña **Música** y pulsa **YouTube Music**: se abre en tu navegador.
2. Pon una canción. En la cinta aparecen portada, título, artista, programa y avance.
3. Usa Anterior, Reproducir, Siguiente, Aleatorio y Repetir, o haz clic en la barra para avanzar.
4. Si hay varios programas con música, **Fuente** elige cuál se controla: automático, cada uno de ellos y otra vez automático.

Los botones que el programa no permite controlar salen en gris.

## Comandos
| Comando | Qué hace |
|---|---|
| `MEDIA` | Abre la pestaña Música. |
| `MEDIAOPEN` | Abre YouTube Music en el navegador. |
| `MEDIAPLAY` | Reproduce o pausa. |
| `MEDIANEXT` | Canción siguiente. |
| `MEDIAPREV` | Canción anterior. |
| `MEDIASRC` | Cambia el programa que se controla. |
| `MEDIADIAG` | Muestra el estado del puente y los programas detectados. |
| `MEDIAHELP` | Lista los comandos. |

Con un apóstrofo delante (`'MEDIAPLAY`) funcionan dentro de otro comando.

## Configuración
No tiene. El programa elegido con **Fuente** se olvida al cerrar AutoCAD.

## Casos especiales (decisiones tomadas)
| Caso | Qué hace |
|---|---|
| Varios programas abiertos | En automático sigue al que suena; si todos están en pausa, al que Windows considera actual. |
| Se cierra el programa elegido | Vuelve al automático. |
| `MEDIAPREV` a mitad de canción | YouTube Music vuelve al inicio de la canción; un segundo clic pasa a la anterior. |
| Portada apaisada (videos) | Se recorta al centro. |
| Directos y emisoras | No muestran barra de avance. |
| Actualizar con AutoCAD abierto | El instalador aparta los archivos en uso (`.viejo`) y la versión nueva se carga al reiniciar. Para desinstalar sí hay que cerrar AutoCAD. |
| Falla el puente con Windows | Se reinicia hasta tres veces. Es un proceso aparte, así que no afecta a AutoCAD. |
| Por qué un proceso aparte | AutoCAD no incluye las bibliotecas para usar los controles multimedia de Windows. |

## Datos
- **En el DWG:** nada.
- **En el equipo:** nada. El puente no usa internet ni lee la cuenta del navegador.

## Pruebas
- 2026-12-30, AutoCAD 2027, YouTube Music en Brave, con un dibujo nuevo: carga, portada, título, artista, tiempo, pausar, reanudar, avanzar, siguiente, volver al inicio, botón YouTube Music, `MEDIA`, `MEDIAPLAY` (también dentro de `LINE`), `MEDIANEXT`, `MEDIAPREV`, `MEDIADIAG`, `MEDIAHELP` y cambio automático al cerrar la pestaña.
- `tests/Pruebas`: elección del programa, posición, nombres, mensajes, clics y dibujo del minirreproductor.
- 2026-12-30, instalador: instalar, actualizar, paquete dañado y desinstalar, con ventana y sin ella, fuera de Windows (Mono).
- **Sin probar**: el instalador en Windows; AutoCAD y Civil 3D 2026; **Fuente** con dos programas a la vez; Aleatorio y Repetir con un programa que los admita; YouTube Music como app web; otros navegadores; el tema claro dentro de AutoCAD.

## Limitaciones
- En Brave, Aleatorio y Repetir salen en gris porque el navegador no los ofrece a Windows.
- Varias pestañas del mismo navegador cuentan como un solo programa; el navegador decide cuál se controla.
- No busca canciones ni muestra listas, y no cambia el volumen: eso se hace en YouTube Music.

## Archivos
| Archivo | Contenido |
|---|---|
| `src/MediaRibbon/Plugin.cs` | Arranque, tema y mensaje de carga. |
| `src/MediaRibbon/Commands.cs` | Comandos. |
| `src/MediaRibbon/Ribbon.cs` | Pestaña de la cinta. |
| `src/MediaRibbon/MiniPlayer.cs` | Minirreproductor. |
| `src/MediaRibbon/NowPlaying.cs` | Estado que muestra la cinta. |
| `src/MediaRibbon/Bridge.cs` | Arranque y comunicación con el puente. |
| `src/MediaRibbon/BridgeMessage.cs` | Lectura de los mensajes del puente. |
| `src/MediaBridge/` | `MediaBridge.exe`: lee y controla los controles multimedia de Windows. |
| `installer/` | Instalador `MediaRibbon-Setup.exe` (.NET Framework 4.8, incluido en Windows). |

## Historial
- 1.0.0 (2026-12-30): primera versión, con instalador `MediaRibbon-Setup.exe`.
