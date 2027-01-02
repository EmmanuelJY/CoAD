# PanelSpotify v1.1: escuchar Spotify Premium dentro de AutoCAD y Civil 3D (plugin .NET)

Añade una pestaña **Spotify** a la cinta y un panel acoplable. La música suena dentro de AutoCAD con el reproductor oficial de Spotify, sin abrir su aplicación, y sigue sonando aunque el panel esté oculto.

![Minirreproductor de la cinta en tema oscuro y claro](vista-previa.png)

## Requisitos
- Cuenta **Spotify Premium** y una app gratuita propia en el [panel de desarrolladores](https://developer.spotify.com/dashboard). Uso personal: el modo gratuito de Spotify admite hasta cinco usuarios autorizados por app.
- AutoCAD o Civil 3D 2026 o 2027 en Windows, con Microsoft Edge WebView2 Runtime (incluido en Windows 11).
- Para compilar: SDK de .NET 10 (compila también la versión 2026 en .NET 8).

## Instalación
**Con el instalador (recomendado):** abre `PanelSpotify-Setup.exe` y pulsa **Instalar**. Es un solo archivo, no pide permisos de administrador y sirve también para actualizar o desinstalar. Reinicia AutoCAD después; si sale el aviso de archivo sin firmar, elige **Cargar siempre**.

- Sin ventana: `PanelSpotify-Setup.exe /S` instala y `PanelSpotify-Setup.exe /S /uninstall` quita.
- El `.exe` no está firmado: si se descarga de internet, Windows puede avisar (**Más información** → **Ejecutar de todas formas**).

**Desde el código:**
1. `Compilar.ps1` arma `PanelSpotify.bundle`, pasa las pruebas y genera `PanelSpotify-Setup.exe` (no se guarda en el repositorio; se publica como *Release*).
2. `Instalar.bat` y `Desinstalar.bat` copian o quitan el bundle sin usar el instalador.

## Conectar la cuenta (una sola vez)
1. En el panel de desarrolladores pulsa **Create app**.
2. En **Redirect URIs** pon exactamente `http://127.0.0.1:8765/callback`.
3. Marca **Web API** y **Web Playback SDK** y guarda.
4. Escribe `SPOTIFY`, pega el **Client ID** en el panel y pulsa **Conectar con Spotify**. El Client Secret no se usa.

## Uso
- **Cinta:** portada, canción, artista, dispositivo y barra de avance, con Guardar, Volumen, Anterior, Reproducir, Siguiente y Repetir. Un clic en la portada muestra u oculta el panel.
- **Panel:** biblioteca (listas, álbumes, Tus me gusta, recientes), búsqueda y cola. Acoplado abajo con poca altura muestra solo el reproductor.

## Comandos
| Comando | Qué hace |
|---|---|
| `SPOTIFY` | Abre el panel. |
| `SPOTIFYPLAY` | Reproduce o pausa. |
| `SPOTIFYSIG` | Canción siguiente. |
| `SPOTIFYANT` | Canción anterior. |
| `SPOTIFYSALIR` | Cierra la sesión. |
| `SPOTIFYAYUDA` | Lista los comandos. |

Con un apóstrofo delante (`'SPOTIFYPLAY`) funcionan dentro de otro comando.

## Casos especiales (decisiones tomadas)
| Caso | Qué hace |
|---|---|
| Escribir en el panel | El teclado se queda en el campo; tras cualquier otro clic vuelve al dibujo. |
| Actualizar con AutoCAD abierto | El instalador aparta la DLL en uso (`.viejo`) y la versión nueva se carga al reiniciar. Para desinstalar sí hay que cerrar AutoCAD. |
| AutoCAD y Civil 3D abiertos a la vez | Comparten la sesión; un archivo de bloqueo evita que la renueven dos veces. |
| Puerto 8765 ocupado al conectar | Usa otro puerto libre (Spotify lo admite con PKCE). |
| Lista ajena que Spotify no deja leer | Se avisa y se puede reproducir completa. |
| Estilo de la cinta | Colores e iconos de AutoCAD, no de Spotify, a pedido del usuario. |
| Nombre y comandos | Se conservan `PanelSpotify` y `SPOTIFY…` (prefijo de 7 letras) porque ya estaban instalados y en uso. |
| `Nullable` | Activado, a diferencia de la directiva 7.2: el código ya estaba escrito con esas comprobaciones. |

## Datos
- **En el DWG:** nada.
- **En el equipo:** `%LOCALAPPDATA%\PanelSpotify` guarda el Client ID, la sesión cifrada para el usuario de Windows (DPAPI) y los datos de WebView2.

## Pruebas
- 2026-12-29, AutoCAD 2027 (v1.0): carga, panel acoplado, listas, reproducción, búsqueda, cola, avance, botones de la cinta y `SPOTIFYSIG`, con una cuenta Premium y un dibujo nuevo.
- `tests/Pruebas`: inicio de sesión contra un servidor simulado, y clics y dibujo del minirreproductor.
- 2026-12-29, AutoCAD 2027 (v1.1): minirreproductor en la cinta con música real: portada que abre y oculta el panel, avance, volumen, pausa, repetir y siguiente.
- 2026-12-29, instalador: instalar, actualizar, paquete dañado y desinstalar, fuera de Windows (Mono). La versión 2026 se compiló en .NET 8 con los paquetes oficiales de AutoCAD.
- **Sin probar**: Civil 3D 2026 y el instalador en Windows con AutoCAD abierto.

## Limitaciones
- No funciona sin Premium ni sin internet.
- Spotify limita la búsqueda a 10 resultados por página.

## Archivos
| Archivo | Contenido |
|---|---|
| `src/PanelSpotify/Plugin.cs` | Arranque y mensaje de carga. |
| `src/PanelSpotify/Commands.cs` | Comandos. |
| `src/PanelSpotify/Panel.cs` | Panel acoplable. |
| `src/PanelSpotify/Ribbon.cs` | Pestaña de la cinta. |
| `src/PanelSpotify/MiniPlayer.cs` | Minirreproductor de la cinta. |
| `src/PanelSpotify/PlayerControl.cs` | WebView2 y mensajes con la interfaz. |
| `src/PanelSpotify/SpotifyAuth.cs` | Inicio de sesión y renovación. |
| `installer/` | Instalador `PanelSpotify-Setup.exe` (.NET Framework 4.8, incluido en Windows). |
| `src/PanelSpotify/web/` | Interfaz del panel (HTML, CSS, JS). |

## Historial
- 1.1.0 (2026-12-29): minirreproductor en la cinta con estilo de AutoCAD; `SPOTIFYAYUDA`; instalador `PanelSpotify-Setup.exe`.
- 1.0.0 (2026-12-25): panel, inicio de sesión y comandos.
