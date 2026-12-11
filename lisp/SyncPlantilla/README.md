# SyncPlantilla.lsp v6: capas, estilos y recuadro idéntico a la plantilla

## Qué hace

Vincula cada DWG de metrado con su DWG plantilla.

- **`SPL`** copia a este dibujo las capas y estilos de la plantilla, buscando por nombre. Si el dibujo tiene un **recuadro de sincronización**, además deja su contenido **idéntico** al del recuadro de la plantilla.
- **Aviso automático**: el dibujo te avisa cuando la plantilla tiene cambios en capas, estilos u objetos del recuadro, y te dice qué cambió.

| Elemento | Qué se sincroniza |
|---|---|
| Tipos de línea | Se crean los que faltan |
| Capas | Color, tipo de línea, grosor, transparencia, si se imprime, descripción y estilo de trazado |
| Estilos de texto | Fuente, altura, factor de anchura, oblicuidad y reflejado |
| Estilos de cota | La definición completa |
| Estilos de multileader | Las propiedades del estilo |
| Estilos de tabla | Márgenes, título y encabezado, y por fila: texto, altura, alineación, color y fondo |
| **Objetos del recuadro** | Copia **fiel**: lo que se agrega, cambia o **borra** en la plantilla se refleja en el destino |

## Recuadro de sincronización (`_LAYSINC`): copia fiel

- Es una **polilínea cerrada** en la capa **`_LAYSINC`**, en el espacio modelo. Debe haber **una sola** en la plantilla y una sola en el destino. Si hay más de una, `SPL` sincroniza capas y estilos, no toca los objetos y lo indica en el log.
- `SPLCAJA` la dibuja por ti. Pide dos esquinas, crea la capa `_LAYSINC` (magenta, no se imprime) y se niega si ya existe un recuadro.

**Cómo se mantiene fiel**

1. Cada objeto pegado lleva una marca invisible con el nombre de su plantilla.
2. En cada `SPL` se hace una **comprobación rápida**. No se toca nada si no cambió ninguna de estas cosas:
   - la fecha de la plantilla;
   - la posición o el tamaño de los dos recuadros;
   - la cantidad de objetos traídos;
   - la cantidad total de objetos del espacio modelo.

   En ese caso el log dice `SIN CAMBIOS`. Esta comprobación no recorre los objetos, así que es inmediata.
3. Si algo cambió, se **reemplaza todo**:
   - se borra **todo lo que está dentro del recuadro del destino**, aunque se haya pegado o dibujado a mano, y también lo traído antes que se haya movido fuera;
   - se copia la versión actual completa del recuadro de la plantilla, en un solo paso.

   Así, el recuadro del destino queda **idéntico** al de la plantilla, incluidos los borrados.
4. Los objetos se colocan **alineados por la esquina inferior izquierda** del recuadro del destino. Si mueves ese recuadro, el siguiente `SPL` los recoloca.
5. **No dibujes cosas propias dentro del recuadro del destino**: el siguiente `SPL` las borra. Para conservar objetos propios ahí, cambia `*SP:CAJA-ESTRICTA*` a `nil`. Así solo se reemplaza lo que trajo `SPL`, y lo pegado o dibujado a mano dentro del recuadro se queda.
6. Si borras o agregas algo a mano, cambia la cantidad de objetos y el siguiente `SPL` lo corrige. Si solo **editas** un objeto, la comprobación rápida no lo detecta: usa `SPLRECARGA` para forzar la copia completa.

### Confirmación del primer pegado

La primera vez, `SPL` pregunta antes de pegar:

```
El recuadro _LAYSINC de la plantilla tiene 12 objetos. Pegar una copia en el recuadro de este dibujo? [Si/No] <Si>:
```

- **Si**: se pega, y a partir de ahí se mantiene fiel sin volver a preguntar. Si el recuadro del destino ya tenía objetos, la pregunta avisa cuántos se van a reemplazar.
- **No**: solo se sincronizan capas y estilos, y no avisa de cambios en los objetos.
- La respuesta queda guardada en el dibujo. `SPLOBJETOS` la cambia (Si, No o Preguntar).
- Si el dibujo ya tenía objetos pegados con una versión anterior, no pregunta.
- `SPLLOTE` no pregunta. Los dibujos sin respuesta quedan como "PENDIENTE" en el log.

## Modos de sincronización (`SPLMODO`): solo capas y estilos

| Modo | Mismo nombre | Lo que falta |
|---|---|---|
| **Actualizar** (por defecto) | Se actualizan sus propiedades | Se agrega |
| **Agregar** | No se toca | Se agrega |
| **Existentes** | Se actualizan sus propiedades | No se agrega |

Ningún modo borra capas ni estilos del destino. El recuadro no usa modos: siempre es fiel a la plantilla. El antiguo modo Espejo desaparece, porque ahora el recuadro siempre se comporta así; si un dibujo lo tenía guardado, se toma como Actualizar.

## Comandos

| Comando | Qué hace |
|---|---|
| `SPL` | Sincroniza con la plantilla vinculada. La primera vez te pide la plantilla |
| `SPLRECARGA` | Igual que `SPL`, pero vuelve a copiar el recuadro completo aunque no haya cambios |
| `SPLMODO` | Modo para capas y estilos: Actualizar, Agregar o Existentes |
| `SPLCAJA` | Dibuja el recuadro de sincronización en la capa `_LAYSINC` |
| `SPLOBJETOS` | Cambia la decisión de pegar el contenido del recuadro: Si, No o Preguntar |
| `SPLSOLTAR` | Libera objetos traídos: dejan de sincronizarse y quedan como propios del dibujo |
| `SPLREV` | Revisa ahora si la plantilla tiene cambios |
| `SPLAVISO` | Activa o desactiva los avisos en esta sesión |
| `SPLRUTA` | Cambia la plantilla vinculada y sincroniza |
| `SPLINFO` | Muestra la plantilla, el modo, el recuadro, la última sincronización y los avisos |
| `SPLLOTE` | Sincroniza todos los DWG de una carpeta |
| `SPLDESVINCULAR` | Quita el vínculo de este dibujo |

Cada `SPL` muestra un resumen, por ejemplo `OBJETOS | recuadro | ACTUALIZADO: contenido reemplazado (12 anteriores borrados, 11 copiados de la plantilla)`, y lo agrega a `<dibujo>_SyncPlantilla.log`. Todo se deshace con un solo `U`.

## El aviso de cambios

- Al abrir el dibujo, y después como máximo una vez por minuto al terminar un comando, se revisa solo la fecha de la plantilla.
- Solo si esa fecha cambió se lee la plantilla, una vez por versión, y se compara.
- El aviso lista las capas y estilos cambiados, nuevos o eliminados, y `OBJETOS DEL RECUADRO: n cambios`. Los cambios de objetos solo se avisan si el dibujo tiene recuadro y aceptaste pegar su contenido.

Para que avise al abrir, agrega esto a tu `acaddoc.lsp`:

```lisp
(load "SyncPlantilla.lsp")
(defun-q SP-INICIO () (SP:ACTIVAR-AVISOS))
(setq S::STARTUP (append S::STARTUP SP-INICIO))
```

## Configuración (al inicio del .lsp)

- `*SP:MODO-DEF*`: modo de capas y estilos para los dibujos sin modo propio.
- `*SP:CATEGORIAS*`: categorías y filtro de nombres. En `("OBJETOS" . "*")`, el filtro es por la **capa** de los objetos (ejemplo: `"MET-*"`).
- `*SP:CAPA-CAJA*`: capa del recuadro (`_LAYSINC`).
- `*SP:CAJA-CRITERIO*`: `"DENTRO"` (el objeto debe estar completamente dentro) o `"CRUCE"` (basta con que toque el recuadro). En el destino se usa el mismo criterio para decidir qué se borra.
- `*SP:CAJA-ESTRICTA*`: con `T` (por defecto), el recuadro del destino queda idéntico al de la plantilla. Con `nil`, solo se reemplazan los objetos traídos por `SPL`.
- `*SP:ESTADOS-CAPA*`, `*SP:INTERVALO*`, `*SP:RECORDATORIO*` y `*SP:ALERTA*`: igual que antes.

## Límites

- **Los objetos traídos se recrean** cada vez que la plantilla cambia, así que cambian de identidad interna. Si tienes cotas o sombreados propios asociados a un objeto traído, pierden esa asociación. Entre los objetos traídos sí se conservan, porque se copian juntos.
- **Bloques dentro del recuadro**: si el bloque ya existe en el destino, se usa la definición del destino. Un cambio en la *definición* del bloque en la plantilla no se transfiere; los cambios de posición, escala o atributos sí.
- **Ediciones a mano** de objetos traídos: se pierden cuando la plantilla cambie. Para conservarlas, usa `SPLSOLTAR` sobre esos objetos.
- **Capas bloqueadas**: se desbloquean durante la copia y se vuelven a bloquear.
- **Tipos de línea existentes** no se redefinen.
- **Estilos de cota**: si la plantilla está abierta en AutoCAD al ejecutar `SPL`, pueden salir como ERROR. Ciérrala y repite.

## Cómo probarlo (todavía no se probó en AutoCAD)

1. Carga el archivo con `APPLOAD`. Debe aparecer `SyncPlantilla v6 ... cargado`. Si sale "File load canceled", agrega la carpeta a Ubicaciones de confianza con `\...` al final.
2. En `PLANTILLA_PRUEBA.dwg`, ejecuta `SPLCAJA` y dibuja dentro del recuadro una línea, un texto, una cota y un bloque con atributo. Guarda y cierra.
3. En `DESTINO.dwg`, ejecuta `SPLCAJA` y luego `SPL`, y elige la plantilla. Debe preguntarte si quieres pegar los 4 objetos. Responde **Si**. El log debe decir `0 anteriores borrados, 4 copiados`.
4. Ejecuta `SPL` otra vez sin cambiar nada. Debe decir `SIN CAMBIOS: 4 objetos al dia`, y responder de inmediato.
5. Dibuja tú un círculo dentro del recuadro del destino y guarda.
6. En la plantilla, mueve la línea, cambia el texto, agrega un rectángulo y **borra la cota**. Guarda y cierra.
7. En DESTINO, ejecuta `SPLREV`: debe avisar de cambios en los objetos del recuadro.
8. Ejecuta `SPL`. Comprueba que:
   - la línea y el texto se actualizan;
   - aparece el rectángulo;
   - **la cota desaparece**;
   - **el círculo también desaparece**, porque el recuadro queda idéntico a la plantilla. Con `*SP:CAJA-ESTRICTA*` = `nil`, el círculo se quedaría.
9. Borra a mano un objeto traído y ejecuta `SPL`: debe volver a aparecer.
10. Edita a mano un objeto traído y ejecuta `SPL`: debe decir SIN CAMBIOS. Luego ejecuta `SPLRECARGA`: el objeto debe volver a como está en la plantilla.
11. Mueve el recuadro del destino y ejecuta `SPL`: los objetos deben moverse con él.
12. Copia el recuadro para que haya dos y ejecuta `SPL`: el log debe decir que hay más de un recuadro, y los objetos no deben tocarse.
13. Ejecuta `U` después de un `SPL`: todo debe volver al estado anterior.

Si alguna línea sale como ERROR o algo no cuadra, pásame el mensaje y lo corrijo.
